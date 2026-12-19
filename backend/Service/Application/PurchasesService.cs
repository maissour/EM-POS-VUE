using System.Globalization;
using Domain.Models;
using Repository.Interface;
using Service.DTOs;
using Service.Interface;

namespace Service.Application;

/// <summary>
/// Purchases from suppliers: orders, deliveries (which put the goods into stock) and payments.
/// A purchase, its lines and the stock of its products are saved together: all or nothing.
/// </summary>
public sealed class PurchasesService(
    IPurchasesRepository purchases,
    ISupplierRepository suppliers,
    IProductRepository products,
    TimeProvider timeProvider) : IPurchasesService
{
    public async Task<IReadOnlyList<PurchaseDto>> GetAllAsync(CancellationToken ct = default) =>
        (await purchases.GetAllAsync(ct)).Select(ToDto).ToList();

    public async Task<ServiceResult<PurchaseDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var invoice = await purchases.GetByIdAsync(id, ct);
        return invoice is null ? NotFound() : Success(invoice);
    }

    public async Task<ServiceResult<PurchaseDto>> CreateAsync(CreatePurchaseRequest request, CancellationToken ct = default)
    {
        if (request.Lines.GroupBy(l => l.ProductId).Any(g => g.Count() > 1))
        {
            return Failure(ServiceErrorType.Validation, "A product is listed twice: put its whole quantity on one line.");
        }

        if (!request.Received && request.ExpectedAt is null)
        {
            return Failure(ServiceErrorType.Validation, "Give the day the order is expected.");
        }

        // The purchase number and the stock are read then written: one change at a time (see StockLock).
        using var _ = await StockLock.AcquireAsync(ct);

        var supplier = await suppliers.GetByIdAsync(request.SupplierId, ct);
        if (supplier is null)
        {
            return Failure(ServiceErrorType.NotFound, "Supplier not found.");
        }

        if (!supplier.IsActive)
        {
            return Failure(ServiceErrorType.Validation, $"{supplier.Name} is inactive: it cannot receive new purchases.");
        }

        var ids = request.Lines.Select(l => l.ProductId).ToList();
        var found = (await products.GetByIdsAsync(ids, ct)).ToDictionary(p => p.Id);
        var missing = ids.Where(id => !found.ContainsKey(id)).ToList();
        if (missing.Count > 0)
        {
            return Failure(ServiceErrorType.NotFound, $"Unknown product(s): {string.Join(", ", missing)}.");
        }

        var now = UtcNow();
        var invoice = new PurchasesInvoice
        {
            InvoiceNumber = await purchases.GetNextInvoiceNumberAsync(ct),
            BusinessPartnerId = supplier.Id,
            BusinessPartnerName = supplier.Name,
            BusinessPartnerPhone = supplier.Phone,
            BusinessPartnerAddress = supplier.Address,
            BusinessPartnerRegistrationNumber = supplier.RegistrationNumber,
            Reference = Optional(request.Reference),
            Status = PurchaseStatus.Ordered,
            IsDraft = true,
            ExpectedAt = request.Received ? null : request.ExpectedAt!.Value.ToUniversalTime(),
            CreatedAt = now,
        };

        foreach (var line in request.Lines)
        {
            var product = found[line.ProductId];
            var quantity = Math.Round(line.Quantity, 3);
            var cost = Money(line.PurchasePrice);
            invoice.BatchDetails.Add(new BatchDetail
            {
                ProductId = product.Id,
                ProductName = product.Description,
                ProductBarCode = product.BarCode,
                ProductRetailSellPrice = product.RetailSellPrice,
                ProductPurchasePrice = cost,
                ProductQuantity = quantity,
                ProductStockLevel = 0,
                CreatedAt = now,
            });
            invoice.TotalAmount += Money(quantity * cost);
        }

        var paid = Money(request.Paid);
        if (paid > invoice.TotalAmount)
        {
            return Failure(ServiceErrorType.Validation,
                $"The amount paid cannot be more than the total ({Format(invoice.TotalAmount)}).");
        }

        invoice.PaidAmount = paid;
        invoice.PaymentState = PaymentStateOf(invoice);

        if (request.Received)
        {
            PutIntoStock(invoice, supplier, found, now);
        }

        purchases.Add(invoice);
        await purchases.SaveChangesAsync(ct); // the purchase, its lines and the stock together
        return Success(invoice);
    }

    public async Task<ServiceResult<PurchaseDto>> ReceiveAsync(int id, CancellationToken ct = default)
    {
        using var _ = await StockLock.AcquireAsync(ct);

        var invoice = await purchases.GetByIdAsync(id, ct);
        if (invoice is null)
        {
            return NotFound();
        }

        if (invoice.Status != PurchaseStatus.Ordered)
        {
            return Failure(ServiceErrorType.Conflict, invoice.Status == PurchaseStatus.Received
                ? "This purchase was already received."
                : "This order was cancelled.");
        }

        var supplier = await suppliers.GetByIdAsync(invoice.BusinessPartnerId, ct);
        var ids = invoice.BatchDetails.Select(b => b.ProductId).ToList();
        var found = (await products.GetByIdsAsync(ids, ct)).ToDictionary(p => p.Id);

        var now = UtcNow();
        PutIntoStock(invoice, supplier, found, now);
        invoice.UpdatedAt = now;

        await purchases.SaveChangesAsync(ct);
        return Success(invoice);
    }

    public async Task<ServiceResult<PurchaseDto>> CancelAsync(int id, CancellationToken ct = default)
    {
        using var _ = await StockLock.AcquireAsync(ct);

        var invoice = await purchases.GetByIdAsync(id, ct);
        if (invoice is null)
        {
            return NotFound();
        }

        if (invoice.Status != PurchaseStatus.Ordered)
        {
            return Failure(ServiceErrorType.Conflict, invoice.Status == PurchaseStatus.Received
                ? "A purchase already received cannot be cancelled."
                : "This order was already cancelled.");
        }

        if (invoice.PaidAmount > 0)
        {
            return Failure(ServiceErrorType.Conflict, "Money was paid on this order: it cannot be cancelled.");
        }

        invoice.Status = PurchaseStatus.Cancelled;
        invoice.IsDraft = false;
        invoice.UpdatedAt = UtcNow();

        await purchases.SaveChangesAsync(ct);
        return Success(invoice);
    }

    public async Task<ServiceResult<PurchaseDto>> PayAsync(int id, PurchasePaymentRequest request, CancellationToken ct = default)
    {
        using var _ = await StockLock.AcquireAsync(ct);

        var invoice = await purchases.GetByIdAsync(id, ct);
        if (invoice is null)
        {
            return NotFound();
        }

        if (invoice.Status == PurchaseStatus.Cancelled)
        {
            return Failure(ServiceErrorType.Conflict, "This order was cancelled: there is nothing to pay.");
        }

        var amount = Money(request.Amount);
        var balance = invoice.TotalAmount - invoice.PaidAmount;
        if (amount > balance)
        {
            return Failure(ServiceErrorType.Validation, balance == 0
                ? "This purchase is already paid."
                : $"The amount cannot be more than what is left to pay ({Format(balance)}).");
        }

        invoice.PaidAmount += amount;
        invoice.PaymentState = PaymentStateOf(invoice);
        invoice.UpdatedAt = UtcNow();

        await purchases.SaveChangesAsync(ct);
        return Success(invoice);
    }

    public async Task<ServiceResult<IReadOnlyList<PurchaseDto>>> PaySupplierAsync(SupplierPaymentRequest request, CancellationToken ct = default)
    {
        using var _ = await StockLock.AcquireAsync(ct);

        var supplier = await suppliers.GetByIdAsync(request.SupplierId, ct);
        if (supplier is null)
        {
            return ServiceResult<IReadOnlyList<PurchaseDto>>.Failure(ServiceErrorType.NotFound, "Supplier not found.");
        }

        // The oldest due first; a purchase without a payment term was due the day it arrived.
        var open = (await purchases.GetUnpaidReceivedAsync(supplier.Id, ct))
            .Where(i => i.TotalAmount > i.PaidAmount)
            .OrderBy(i => i.DueDate ?? i.ReceivedAt)
            .ThenBy(i => i.InvoiceNumber)
            .ToList();

        var amount = Money(request.Amount);
        var owed = open.Sum(i => i.TotalAmount - i.PaidAmount);
        if (amount > owed)
        {
            return ServiceResult<IReadOnlyList<PurchaseDto>>.Failure(ServiceErrorType.Validation, owed == 0
                ? $"Nothing is owed to {supplier.Name}."
                : $"The amount cannot be more than what is owed to {supplier.Name} ({Format(owed)}).");
        }

        var now = UtcNow();
        var changed = new List<PurchasesInvoice>();
        var left = amount;
        foreach (var invoice in open)
        {
            if (left <= 0)
            {
                break;
            }

            var part = Math.Min(left, invoice.TotalAmount - invoice.PaidAmount);
            invoice.PaidAmount += part;
            invoice.PaymentState = PaymentStateOf(invoice);
            invoice.UpdatedAt = now;
            left -= part;
            changed.Add(invoice);
        }

        await purchases.SaveChangesAsync(ct); // every invoice of the payment, or none
        return ServiceResult<IReadOnlyList<PurchaseDto>>.Success(changed.Select(ToDto).ToList());
    }

    // ---------- Helpers ----------

    /// <summary>
    /// The goods arrived: each line goes into its product's stock and its unit cost becomes the product's
    /// buying price. The payment term starts on the delivery day.
    /// </summary>
    private static void PutIntoStock(PurchasesInvoice invoice, Supplier? supplier, Dictionary<int, Product> found, DateTime now)
    {
        foreach (var batch in invoice.BatchDetails)
        {
            var product = found[batch.ProductId];
            product.StockLevel += batch.ProductQuantity;
            product.PurchasePrice = batch.ProductPurchasePrice;
            product.UpdatedAt = now;

            batch.ProductStockLevel = batch.ProductQuantity;
            batch.ProductRetailSellPrice = product.RetailSellPrice;
            batch.UpdatedAt = now;
        }

        var term = supplier?.PaymentTermDays ?? 0;
        invoice.Status = PurchaseStatus.Received;
        invoice.IsDraft = false;
        invoice.ReceivedAt = now;
        invoice.DueDate = term > 0 ? now.AddDays(term) : null;
    }

    private static PaymentState PaymentStateOf(PurchasesInvoice invoice) =>
        invoice.PaidAmount >= invoice.TotalAmount ? PaymentState.Paid
        : invoice.PaidAmount > 0 ? PaymentState.PartiallyPaid
        : PaymentState.Unpaid;

    private static PurchaseDto ToDto(PurchasesInvoice invoice) => new()
    {
        Id = invoice.Id,
        InvoiceNumber = invoice.InvoiceNumber,
        SupplierId = invoice.BusinessPartnerId,
        SupplierName = invoice.BusinessPartnerName,
        SupplierPhone = invoice.BusinessPartnerPhone,
        Reference = invoice.Reference,
        Status = invoice.Status switch
        {
            PurchaseStatus.Received => "received",
            PurchaseStatus.Cancelled => "cancelled",
            _ => "ordered",
        },
        PaymentState = invoice.PaymentState switch
        {
            PaymentState.Paid => "paid",
            PaymentState.PartiallyPaid => "partiallyPaid",
            _ => "unpaid",
        },
        OrderedAt = invoice.CreatedAt,
        ExpectedAt = invoice.ExpectedAt,
        ReceivedAt = invoice.ReceivedAt,
        DueDate = invoice.DueDate,
        TotalAmount = invoice.TotalAmount,
        PaidAmount = invoice.PaidAmount,
        Lines = invoice.BatchDetails
            .OrderBy(b => b.Id)
            .Select(b => new PurchaseLineDto
            {
                ProductId = b.ProductId,
                ProductName = b.ProductName,
                BarCode = b.ProductBarCode,
                PurchasePrice = b.ProductPurchasePrice,
                Quantity = b.ProductQuantity,
                Total = Money(b.ProductQuantity * b.ProductPurchasePrice),
            })
            .ToList(),
    };

    private static ServiceResult<PurchaseDto> Success(PurchasesInvoice invoice) =>
        ServiceResult<PurchaseDto>.Success(ToDto(invoice));

    private static ServiceResult<PurchaseDto> Failure(ServiceErrorType type, string message) =>
        ServiceResult<PurchaseDto>.Failure(type, message);

    private static ServiceResult<PurchaseDto> NotFound() => Failure(ServiceErrorType.NotFound, "Purchase not found.");

    private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string Format(decimal value) => value.ToString("#,0.00", CultureInfo.InvariantCulture) + " DZD";

    /// <summary>Trimmed text, or null when empty.</summary>
    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;
}
