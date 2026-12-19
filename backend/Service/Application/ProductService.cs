using Domain.Models;
using Repository.Interface;
using Service.DTOs;
using Service.Interface;

namespace Service.Application;

/// <summary>
/// Products: catalog (create, edit, deactivate) and stock (counts, and movements from sales and deliveries).
/// Two products cannot share a barcode, because the till finds a product by scanning it.
/// </summary>
public sealed class ProductService(IProductRepository products, TimeProvider timeProvider) : IProductService
{
    public async Task<IReadOnlyList<ProductDto>> GetAllAsync(CancellationToken ct = default) =>
        (await products.GetAllAsync(ct)).Select(ToDto).ToList();

    public async Task<ServiceResult<ProductDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var product = await products.GetByIdAsync(id, ct);
        return product is null ? NotFound() : ServiceResult<ProductDto>.Success(ToDto(product));
    }

    public async Task<ServiceResult<ProductDto>> GetByBarCodeAsync(string barCode, CancellationToken ct = default)
    {
        var product = await products.FindByBarCodeAsync(barCode.Trim(), excludeId: null, ct);
        return product is null ? NotFound() : ServiceResult<ProductDto>.Success(ToDto(product));
    }

    public async Task<ServiceResult<ProductDto>> CreateAsync(SaveProductRequest request, CancellationToken ct = default)
    {
        var error = await CheckAsync(request, excludeId: null, ct);
        if (error is not null)
        {
            return ServiceResult<ProductDto>.Failure(error.Type, error.Message);
        }

        var product = new Product
        {
            Description = string.Empty,
            Reference = string.Empty,
            Category = string.Empty,
            StockLevel = request.StockLevel,
            CreatedAt = UtcNow(),
        };
        Apply(request, product);

        await products.AddAsync(product, ct);
        return ServiceResult<ProductDto>.Success(ToDto(product));
    }

    public async Task<ServiceResult<ProductDto>> UpdateAsync(int id, SaveProductRequest request, CancellationToken ct = default)
    {
        var product = await products.GetByIdAsync(id, ct);
        if (product is null)
        {
            return NotFound();
        }

        var error = await CheckAsync(request, excludeId: id, ct);
        if (error is not null)
        {
            return ServiceResult<ProductDto>.Failure(error.Type, error.Message);
        }

        Apply(request, product); // the stock is left as it is
        product.UpdatedAt = UtcNow();

        await products.SaveChangesAsync(ct);
        return ServiceResult<ProductDto>.Success(ToDto(product));
    }

    public async Task<ServiceResult<ProductDto>> CountStockAsync(int id, StockCountRequest request, CancellationToken ct = default)
    {
        // Stock changes run one at a time (see StockLock).
        using var _ = await StockLock.AcquireAsync(ct);
        var product = await products.GetByIdAsync(id, ct);
        if (product is null)
        {
            return NotFound();
        }

        product.StockLevel = request.Quantity;
        product.UpdatedAt = UtcNow();
        await products.SaveChangesAsync(ct);
        return ServiceResult<ProductDto>.Success(ToDto(product));
    }

    public async Task<ServiceResult<IReadOnlyList<ProductDto>>> MoveStockAsync(StockMovementsRequest request, CancellationToken ct = default)
    {
        var ids = request.Movements.Select(m => m.ProductId).Distinct().ToList();

        using var _ = await StockLock.AcquireAsync(ct);
        var found = (await products.GetByIdsAsync(ids, ct)).ToDictionary(p => p.Id);
        var missing = ids.Where(id => !found.ContainsKey(id)).ToList();
        if (missing.Count > 0)
        {
            return ServiceResult<IReadOnlyList<ProductDto>>.Failure(
                ServiceErrorType.NotFound, $"Unknown product(s): {string.Join(", ", missing)}.");
        }

        var now = UtcNow();
        foreach (var movement in request.Movements)
        {
            var product = found[movement.ProductId];
            product.StockLevel = Math.Max(0, product.StockLevel + movement.Quantity);
            if (movement.PurchasePrice is { } cost)
            {
                product.PurchasePrice = Math.Round(cost, 2);
            }

            product.UpdatedAt = now;
        }

        await products.SaveChangesAsync(ct); // one transaction: all lines or none
        return ServiceResult<IReadOnlyList<ProductDto>>.Success(found.Values.Select(ToDto).ToList());
    }

    // ---------- Helpers ----------

    /// <summary>Rules the request attributes cannot express. Returns null when the request is fine.</summary>
    private async Task<ServiceError?> CheckAsync(SaveProductRequest request, int? excludeId, CancellationToken ct)
    {
        if (request.Description.Trim().Length < 2)
        {
            return new ServiceError(ServiceErrorType.Validation, "The name must have at least 2 characters.");
        }

        var barCode = Optional(request.BarCode);
        if (barCode is null)
        {
            return null;
        }

        if (barCode.Length == 13 && !IsValidEan13(barCode))
        {
            return new ServiceError(ServiceErrorType.Validation, "This EAN-13 barcode has a wrong check digit.");
        }

        var other = await products.FindByBarCodeAsync(barCode, excludeId, ct);
        return other is null
            ? null
            : new ServiceError(ServiceErrorType.Conflict, $"This barcode already belongs to {other.Description}.");
    }

    private static void Apply(SaveProductRequest request, Product product)
    {
        product.Description = request.Description.Trim();
        product.Reference = Optional(request.Reference) ?? string.Empty;
        product.BarCode = Optional(request.BarCode);
        product.Category = request.Category.Trim().ToLowerInvariant();
        product.RetailSellPrice = Math.Round(request.RetailSellPrice, 2);
        product.PurchasePrice = Math.Round(request.PurchasePrice, 2);
        product.MinStockLevel = request.MinStockLevel;
        product.IsActive = request.IsActive;
    }

    /// <summary>The 13th digit must match the weighted sum of the first 12 (weights 1, 3, 1, 3...).</summary>
    private static bool IsValidEan13(string code)
    {
        var sum = 0;
        for (var i = 0; i < 12; i++)
        {
            sum += (code[i] - '0') * (i % 2 == 0 ? 1 : 3);
        }

        return (10 - sum % 10) % 10 == code[12] - '0';
    }

    private static ProductDto ToDto(Product product) => new()
    {
        Id = product.Id,
        Description = product.Description,
        Reference = product.Reference,
        BarCode = product.BarCode,
        Category = product.Category,
        RetailSellPrice = product.RetailSellPrice,
        PurchasePrice = product.PurchasePrice,
        StockLevel = product.StockLevel,
        MinStockLevel = product.MinStockLevel,
        IsActive = product.IsActive,
        CreatedAt = product.CreatedAt,
        UpdatedAt = product.UpdatedAt,
    };

    private static ServiceResult<ProductDto> NotFound() =>
        ServiceResult<ProductDto>.Failure(ServiceErrorType.NotFound, "Product not found.");

    /// <summary>Trimmed text, or null when empty.</summary>
    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;
}
