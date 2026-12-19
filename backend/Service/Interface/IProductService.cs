using Service.DTOs;

namespace Service.Interface;

public interface IProductService
{
    /// <summary>Every product, active ones first, then by name.</summary>
    Task<IReadOnlyList<ProductDto>> GetAllAsync(CancellationToken ct = default);

    /// <summary>NotFound when there is no such product.</summary>
    Task<ServiceResult<ProductDto>> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>The product with this barcode (what the till does on a scan); NotFound otherwise.</summary>
    Task<ServiceResult<ProductDto>> GetByBarCodeAsync(string barCode, CancellationToken ct = default);

    /// <summary>Validation on bad data; Conflict when another product already has the barcode.</summary>
    Task<ServiceResult<ProductDto>> CreateAsync(SaveProductRequest request, CancellationToken ct = default);

    /// <summary>Changes everything except the stock. NotFound, Validation, or Conflict on a barcode already used.</summary>
    Task<ServiceResult<ProductDto>> UpdateAsync(int id, SaveProductRequest request, CancellationToken ct = default);

    /// <summary>Replaces the recorded stock with the quantity counted on the shelves.</summary>
    Task<ServiceResult<ProductDto>> CountStockAsync(int id, StockCountRequest request, CancellationToken ct = default);

    /// <summary>
    /// Applies every movement together (one sale or one delivery). NotFound, and nothing changes,
    /// when one of the products does not exist. Returns the changed products.
    /// </summary>
    Task<ServiceResult<IReadOnlyList<ProductDto>>> MoveStockAsync(StockMovementsRequest request, CancellationToken ct = default);
}
