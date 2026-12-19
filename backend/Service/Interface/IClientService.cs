using Service.DTOs;

namespace Service.Interface;

public interface IClientService
{
    /// <summary>Every client, by name.</summary>
    Task<IReadOnlyList<ClientDto>> GetAllAsync(CancellationToken ct = default);

    /// <summary>NotFound when there is no such client.</summary>
    Task<ServiceResult<ClientDto>> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>Validation on bad data; Conflict when another client already uses the phone number.</summary>
    Task<ServiceResult<ClientDto>> CreateAsync(SaveClientRequest request, CancellationToken ct = default);

    /// <summary>NotFound, Validation, or Conflict when another client already uses the phone number.</summary>
    Task<ServiceResult<ClientDto>> UpdateAsync(int id, SaveClientRequest request, CancellationToken ct = default);
}
