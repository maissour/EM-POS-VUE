using Service.DTOs;

namespace Service.Interface;

public interface IPurchasesService
{
    /// <summary>Every purchase with its lines, newest first.</summary>
    Task<IReadOnlyList<PurchaseDto>> GetAllAsync(CancellationToken ct = default);

    /// <summary>NotFound when there is no such purchase.</summary>
    Task<ServiceResult<PurchaseDto>> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Saves a new purchase. Goods received go into stock at once and their unit cost becomes the
    /// product's buying price; an order changes no stock. NotFound for an unknown supplier or product;
    /// Validation for an inactive supplier, a product listed twice, an order without a delivery day,
    /// or more paid than the total.
    /// </summary>
    Task<ServiceResult<PurchaseDto>> CreateAsync(CreatePurchaseRequest request, CancellationToken ct = default);

    /// <summary>The goods of an order arrived: they go into stock. Conflict when it is not an open order.</summary>
    Task<ServiceResult<PurchaseDto>> ReceiveAsync(int id, CancellationToken ct = default);

    /// <summary>Cancels an order. Conflict when it is not an open order or something was paid on it.</summary>
    Task<ServiceResult<PurchaseDto>> CancelAsync(int id, CancellationToken ct = default);

    /// <summary>Records a payment on one purchase. Conflict when cancelled; Validation when more than what is left to pay.</summary>
    Task<ServiceResult<PurchaseDto>> PayAsync(int id, PurchasePaymentRequest request, CancellationToken ct = default);

    /// <summary>
    /// Pays a supplier: the amount settles the received purchases still owed, the oldest due first.
    /// Returns the purchases it changed. NotFound for an unknown supplier; Validation when more than what is owed.
    /// </summary>
    Task<ServiceResult<IReadOnlyList<PurchaseDto>>> PaySupplierAsync(SupplierPaymentRequest request, CancellationToken ct = default);
}
