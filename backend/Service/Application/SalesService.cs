using System.Globalization;
using Domain.Models;
using Repository.Interface;
using Service.DTOs;
using Service.Interface;

namespace Service.Application;

/// <summary>
/// Sales at the till, refunds, and clients' credit accounts (credit sales and payments).
/// A sale, its lines and the stock of its products are saved together: all or nothing.
/// </summary>
public sealed class SalesService(
    ISalesRepository sales,
    IClientRepository clients,
    IProductRepository products,
    TimeProvider timeProvider) : ISalesService
{
    public async Task<IReadOnlyList<SaleDto>> GetAllAsync(DateTime? from, DateTime? to, CancellationToken ct = default) =>
        (await sales.GetAllAsync(from?.ToUniversalTime(), to?.ToUniversalTime(), ct)).Select(ToDto).ToList();

    public async Task<ServiceResult<SaleDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var sale = await sales.GetByIdAsync(id, ct);
        return sale is null ? NotFound() : Success(sale);
    }

    public async Task<ServiceResult<SaleDto>> CreateAsync(CreateSaleRequest request, Cashier cashier, CancellationToken ct = default)
    {
        if (request.Lines.GroupBy(l => l.ProductId).Any(g => g.Count() > 1))
        {
            return Failure(ServiceErrorType.Validation, "A product is listed twice: put its whole quantity on one line.");
        }

        var method = ParseMethod(request.PaymentMethod);
        if (method == PaymentMethod.Credit && request.ClientId is null)
        {
            return Failure(ServiceErrorType.Validation, "Choose the client this credit sale is for.");
        }

        // The ticket number, the stock and the client's balance are read then written: one change at a time.
        using var _ = await StockLock.AcquireAsync(ct);

        Client? client = null;
        if (request.ClientId is { } clientId)
        {
            client = await clients.GetByIdAsync(clientId, ct);
            if (client is null)
            {
                return Failure(ServiceErrorType.NotFound, "Client not found.");
            }
        }

        var ids = request.Lines.Select(l => l.ProductId).ToList();
        var found = (await products.GetByIdsAsync(ids, ct)).ToDictionary(p => p.Id);
        var missing = ids.Where(id => !found.ContainsKey(id)).ToList();
        if (missing.Count > 0)
        {
            return Failure(ServiceErrorType.NotFound, $"Unknown product(s): {string.Join(", ", missing)}.");
        }

        var now = UtcNow();
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, timeProvider.LocalTimeZone));
        var sale = new Transaction
        {
            TransactionNumber = await sales.GetNextTicketNumberAsync(day, ct),
            BusinessDay = day,
            ClientId = client?.Id,
            ClientName = client?.Name,
            CashierId = cashier.Id,
            CashierName = cashier.Name,
            PaymentMethod = method,
            Status = SaleStatus.Completed,
            CreatedAt = now,
        };

        foreach (var line in request.Lines)
        {
            var product = found[line.ProductId];
            var quantity = Math.Round(line.Quantity, 3);
            var price = Money(line.SellPrice);
            var total = Money(quantity * price);
            sale.Lines.Add(new TransactionLine
            {
                ProductId = product.Id,
                ProductName = product.Description,
                ProductBarCode = product.BarCode,
                SellPrice = price,
                Quantity = quantity,
                Total = total,
            });
            sale.TotalAmount += total;
        }

        if (method == PaymentMethod.Credit)
        {
            var error = await CheckCreditAsync(client!, sale.TotalAmount, ct);
            if (error is not null)
            {
                return Failure(ServiceErrorType.Validation, error);
            }
        }

        if (method == PaymentMethod.Cash)
        {
            sale.ReceivedAmount = request.Received is { } received ? Money(received) : sale.TotalAmount;
            if (sale.ReceivedAmount < sale.TotalAmount)
            {
                return Failure(ServiceErrorType.Validation,
                    $"The cash received is less than the total ({Format(sale.TotalAmount)}).");
            }
        }
        else
        {
            sale.ReceivedAmount = sale.TotalAmount;
        }

        await TakeFromStockAsync(sale, found, now, ct);

        sales.Add(sale);
        await sales.SaveChangesAsync(ct); // the sale, its lines, the batches and the stock together
        return Success(sale);
    }

    public async Task<ServiceResult<SaleDto>> RefundAsync(int id, CancellationToken ct = default)
    {
        using var _ = await StockLock.AcquireAsync(ct);

        var sale = await sales.GetByIdAsync(id, ct);
        if (sale is null)
        {
            return NotFound();
        }

        if (sale.Status == SaleStatus.Refunded)
        {
            return Failure(ServiceErrorType.Conflict, "This sale was already refunded.");
        }

        var now = UtcNow();
        var ids = sale.Lines.Select(l => l.ProductId).Distinct().ToList();
        var found = (await products.GetByIdsAsync(ids, ct)).ToDictionary(p => p.Id);
        foreach (var line in sale.Lines)
        {
            var product = found[line.ProductId];
            product.StockLevel += line.Quantity;
            product.UpdatedAt = now;
        }

        // The units go back into the batches they came from.
        foreach (var taken in sale.BatchTransaction)
        {
            taken.BatchDetail.ProductStockLevel += taken.Quantity;
            taken.BatchDetail.UpdatedAt = now;
        }

        sale.Status = SaleStatus.Refunded;
        sale.RefundedAt = now;
        sale.UpdatedAt = now;

        await sales.SaveChangesAsync(ct);
        return Success(sale);
    }

    public async Task<IReadOnlyList<ClientAccountEntryDto>> GetClientEntriesAsync(int? clientId, CancellationToken ct = default)
    {
        var credit = await sales.GetCreditSalesAsync(clientId, ct);
        var payments = await sales.GetClientPaymentsAsync(clientId, ct);
        return credit.Select(SaleEntry)
            .Concat(payments.Select(PaymentEntry))
            .OrderBy(e => e.Date)
            .ToList();
    }

    public async Task<ServiceResult<ClientAccountEntryDto>> PayClientAsync(ClientPaymentRequest request, Cashier cashier, CancellationToken ct = default)
    {
        using var _ = await StockLock.AcquireAsync(ct);

        var client = await clients.GetByIdAsync(request.ClientId, ct);
        if (client is null)
        {
            return ServiceResult<ClientAccountEntryDto>.Failure(ServiceErrorType.NotFound, "Client not found.");
        }

        var amount = Money(request.Amount);
        var balance = await sales.GetClientBalanceAsync(client.Id, ct);
        if (amount > balance)
        {
            return ServiceResult<ClientAccountEntryDto>.Failure(ServiceErrorType.Validation, balance == 0
                ? $"{client.Name} owes nothing."
                : $"The amount cannot be more than what {client.Name} owes ({Format(balance)}).");
        }

        var payment = new ClientPayment
        {
            ClientId = client.Id,
            Amount = amount,
            CashierId = cashier.Id,
            CashierName = cashier.Name,
            CreatedAt = UtcNow(),
        };
        sales.AddPayment(payment);
        await sales.SaveChangesAsync(ct);
        return ServiceResult<ClientAccountEntryDto>.Success(PaymentEntry(payment));
    }

    // ---------- Helpers ----------

    /// <summary>A credit sale must fit the client's limit. Returns why it does not, or null.</summary>
    private async Task<string?> CheckCreditAsync(Client client, decimal total, CancellationToken ct)
    {
        if (client.CreditLimit <= 0)
        {
            return $"{client.Name} is not allowed to buy on credit.";
        }

        var balance = await sales.GetClientBalanceAsync(client.Id, ct);
        return balance + total > client.CreditLimit
            ? $"This sale would take {client.Name} over their credit limit ({Format(client.CreditLimit)}; they owe {Format(balance)})."
            : null;
    }

    /// <summary>
    /// The units sold leave the stock (never below 0). Units the product had before any delivery go first,
    /// then the delivered batches, oldest first: each batch used is recorded on the sale.
    /// </summary>
    private async Task TakeFromStockAsync(Transaction sale, Dictionary<int, Product> found, DateTime now, CancellationToken ct)
    {
        var batches = (await sales.GetBatchesInStockAsync(found.Keys.ToList(), ct))
            .GroupBy(b => b.ProductId)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var line in sale.Lines)
        {
            var product = found[line.ProductId];
            var own = batches.GetValueOrDefault(product.Id) ?? [];
            var withoutBatch = Math.Max(0, product.StockLevel - own.Sum(b => b.ProductStockLevel));
            var left = line.Quantity - Math.Min(line.Quantity, withoutBatch);

            foreach (var batch in own)
            {
                if (left <= 0)
                {
                    break;
                }

                var taken = Math.Min(left, batch.ProductStockLevel);
                batch.ProductStockLevel -= taken;
                batch.UpdatedAt = now;
                left -= taken;
                sale.BatchTransaction.Add(new BatchTransaction
                {
                    BatchDetail = batch,
                    ClientId = sale.ClientId ?? 0,
                    Quantity = taken,
                    SellPrice = line.SellPrice,
                    CreatedAt = now,
                });
            }

            product.StockLevel = Math.Max(0, product.StockLevel - line.Quantity);
            product.UpdatedAt = now;
        }
    }

    private static PaymentMethod ParseMethod(string value) => value switch
    {
        "card" => PaymentMethod.Card,
        "credit" => PaymentMethod.Credit,
        _ => PaymentMethod.Cash,
    };

    private static string Ticket(int number) => $"T-{number:0000}";

    private static ClientAccountEntryDto SaleEntry(Transaction sale) => new()
    {
        Key = $"sale-{sale.Id}",
        ClientId = sale.ClientId!.Value,
        Kind = "sale",
        Amount = sale.TotalAmount,
        Date = sale.CreatedAt,
        Reference = Ticket(sale.TransactionNumber),
    };

    private static ClientAccountEntryDto PaymentEntry(ClientPayment payment) => new()
    {
        Key = $"payment-{payment.Id}",
        ClientId = payment.ClientId,
        Kind = "payment",
        Amount = payment.Amount,
        Date = payment.CreatedAt,
        Reference = null,
    };

    private static SaleDto ToDto(Transaction sale) => new()
    {
        Id = sale.Id,
        TicketNumber = sale.TransactionNumber,
        BusinessDay = sale.BusinessDay,
        CreatedAt = sale.CreatedAt,
        ClientId = sale.ClientId,
        ClientName = sale.ClientName,
        CashierId = sale.CashierId,
        CashierName = sale.CashierName,
        PaymentMethod = sale.PaymentMethod switch
        {
            PaymentMethod.Card => "card",
            PaymentMethod.Credit => "credit",
            _ => "cash",
        },
        Status = sale.Status == SaleStatus.Refunded ? "refunded" : "completed",
        RefundedAt = sale.RefundedAt,
        TotalAmount = sale.TotalAmount,
        ReceivedAmount = sale.ReceivedAmount,
        Lines = sale.Lines
            .OrderBy(l => l.Id)
            .Select(l => new SaleLineDto
            {
                ProductId = l.ProductId,
                ProductName = l.ProductName,
                BarCode = l.ProductBarCode,
                SellPrice = l.SellPrice,
                Quantity = l.Quantity,
                Total = l.Total,
            })
            .ToList(),
    };

    private static ServiceResult<SaleDto> Success(Transaction sale) => ServiceResult<SaleDto>.Success(ToDto(sale));

    private static ServiceResult<SaleDto> Failure(ServiceErrorType type, string message) =>
        ServiceResult<SaleDto>.Failure(type, message);

    private static ServiceResult<SaleDto> NotFound() => Failure(ServiceErrorType.NotFound, "Sale not found.");

    private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string Format(decimal value) => value.ToString("#,0.00", CultureInfo.InvariantCulture) + " DZD";

    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;
}
