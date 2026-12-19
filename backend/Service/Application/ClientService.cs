using System.Net.Mail;
using Domain.Models;
using Repository.Interface;
using Service.DTOs;
using Service.Interface;

namespace Service.Application;

/// <summary>
/// Clients: list, create and update. Two clients cannot share a phone number (compared on its digits only),
/// because the till finds a client by phone.
/// </summary>
public sealed class ClientService(IClientRepository clients, TimeProvider timeProvider) : IClientService
{
    public async Task<IReadOnlyList<ClientDto>> GetAllAsync(CancellationToken ct = default) =>
        (await clients.GetAllAsync(ct)).Select(ToDto).ToList();

    public async Task<ServiceResult<ClientDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var client = await clients.GetByIdAsync(id, ct);
        return client is null
            ? NotFound()
            : ServiceResult<ClientDto>.Success(ToDto(client));
    }

    public async Task<ServiceResult<ClientDto>> CreateAsync(SaveClientRequest request, CancellationToken ct = default)
    {
        var error = await CheckAsync(request, excludeId: null, ct);
        if (error is not null)
        {
            return ServiceResult<ClientDto>.Failure(error.Type, error.Message);
        }

        var client = new Client
        {
            Name = string.Empty,
            Address = string.Empty,
            Phone = string.Empty,
            Email = string.Empty,
            RegistrationNumber = string.Empty,
            TaxNumber = string.Empty,
            StatisticalIdentificationNumber = string.Empty,
            CreatedAt = UtcNow(),
        };
        Apply(request, client);

        await clients.AddAsync(client, ct);
        return ServiceResult<ClientDto>.Success(ToDto(client));
    }

    public async Task<ServiceResult<ClientDto>> UpdateAsync(int id, SaveClientRequest request, CancellationToken ct = default)
    {
        var client = await clients.GetByIdAsync(id, ct);
        if (client is null)
        {
            return NotFound();
        }

        var error = await CheckAsync(request, excludeId: id, ct);
        if (error is not null)
        {
            return ServiceResult<ClientDto>.Failure(error.Type, error.Message);
        }

        Apply(request, client);
        client.UpdatedAt = UtcNow();

        await clients.SaveChangesAsync(ct);
        return ServiceResult<ClientDto>.Success(ToDto(client));
    }

    // ---------- Helpers ----------

    /// <summary>Rules the request attributes cannot express. Returns null when the request is fine.</summary>
    private async Task<ServiceError?> CheckAsync(SaveClientRequest request, int? excludeId, CancellationToken ct)
    {
        if (request.Name.Trim().Length < 2)
        {
            return new ServiceError(ServiceErrorType.Validation, "The name must have at least 2 characters.");
        }

        var digits = PhoneDigits(request.Phone);
        if (digits.Length is < 9 or > 10)
        {
            return new ServiceError(ServiceErrorType.Validation, "The phone number must have 9 or 10 digits.");
        }

        var email = Optional(request.Email);
        if (email is not null && !MailAddress.TryCreate(email, out _))
        {
            return new ServiceError(ServiceErrorType.Validation, "The email address is not valid.");
        }

        var other = await clients.FindByPhoneDigitsAsync(digits, excludeId, ct);
        return other is null
            ? null
            : new ServiceError(ServiceErrorType.Conflict, $"This phone number already belongs to {other.Name}.");
    }

    private static void Apply(SaveClientRequest request, Client client)
    {
        client.Name = request.Name.Trim();
        client.Phone = request.Phone.Trim();
        client.Email = Optional(request.Email)?.ToLowerInvariant() ?? string.Empty;
        client.Address = Optional(request.Address) ?? string.Empty;
        client.RegistrationNumber = Optional(request.RegistrationNumber) ?? string.Empty;
        client.TaxNumber = Optional(request.TaxNumber) ?? string.Empty;
        client.StatisticalIdentificationNumber = Optional(request.StatisticalIdentificationNumber) ?? string.Empty;
        client.CreditLimit = Math.Round(request.CreditLimit, 2);
        client.Notes = Optional(request.Notes);
    }

    private static ClientDto ToDto(Client client) => new()
    {
        Id = client.Id,
        Name = client.Name,
        Phone = client.Phone,
        Email = client.Email,
        Address = client.Address,
        RegistrationNumber = client.RegistrationNumber,
        TaxNumber = client.TaxNumber,
        StatisticalIdentificationNumber = client.StatisticalIdentificationNumber,
        CreditLimit = client.CreditLimit,
        Notes = client.Notes,
        CreatedAt = client.CreatedAt,
        UpdatedAt = client.UpdatedAt,
    };

    private static ServiceResult<ClientDto> NotFound() =>
        ServiceResult<ClientDto>.Failure(ServiceErrorType.NotFound, "Client not found.");

    /// <summary>Trimmed text, or null when empty.</summary>
    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string PhoneDigits(string phone) => new(phone.Where(char.IsAsciiDigit).ToArray());

    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;
}
