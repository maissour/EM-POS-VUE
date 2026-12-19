using Service.DTOs;

namespace Service.Interface;

public interface ISupplierService
{
    /// <summary>Every supplier, active ones first, then by name.</summary>
    Task<IReadOnlyList<SupplierDto>> GetAllAsync(CancellationToken ct = default);

    /// <summary>NotFound when there is no such supplier.</summary>
    Task<ServiceResult<SupplierDto>> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>Validation on bad data; Conflict when another supplier already uses the phone number.</summary>
    Task<ServiceResult<SupplierDto>> CreateAsync(SaveSupplierRequest request, CancellationToken ct = default);

    /// <summary>NotFound, Validation, or Conflict when another supplier already uses the phone number.</summary>
    Task<ServiceResult<SupplierDto>> UpdateAsync(int id, SaveSupplierRequest request, CancellationToken ct = default);
}
