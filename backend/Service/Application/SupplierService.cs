using System.Net.Mail;
using Domain.Models;
using Repository.Interface;
using Service.DTOs;
using Service.Interface;

namespace Service.Application;

/// <summary>
/// Suppliers: list, create and update. Suppliers are never deleted, they are set inactive.
/// Two suppliers cannot share a phone number (compared on its digits only).
/// </summary>
public sealed class SupplierService(ISupplierRepository suppliers, TimeProvider timeProvider) : ISupplierService
{
    public async Task<IReadOnlyList<SupplierDto>> GetAllAsync(CancellationToken ct = default) =>
        (await suppliers.GetAllAsync(ct)).Select(ToDto).ToList();

    public async Task<ServiceResult<SupplierDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var supplier = await suppliers.GetByIdAsync(id, ct);
        return supplier is null
            ? NotFound()
            : ServiceResult<SupplierDto>.Success(ToDto(supplier));
    }

    public async Task<ServiceResult<SupplierDto>> CreateAsync(SaveSupplierRequest request, CancellationToken ct = default)
    {
        var error = await CheckAsync(request, excludeId: null, ct);
        if (error is not null)
        {
            return ServiceResult<SupplierDto>.Failure(error.Type, error.Message);
        }

        var supplier = new Supplier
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
        Apply(request, supplier);

        await suppliers.AddAsync(supplier, ct);
        return ServiceResult<SupplierDto>.Success(ToDto(supplier));
    }

    public async Task<ServiceResult<SupplierDto>> UpdateAsync(int id, SaveSupplierRequest request, CancellationToken ct = default)
    {
        var supplier = await suppliers.GetByIdAsync(id, ct);
        if (supplier is null)
        {
            return NotFound();
        }

        var error = await CheckAsync(request, excludeId: id, ct);
        if (error is not null)
        {
            return ServiceResult<SupplierDto>.Failure(error.Type, error.Message);
        }

        Apply(request, supplier);
        supplier.UpdatedAt = UtcNow();

        await suppliers.SaveChangesAsync(ct);
        return ServiceResult<SupplierDto>.Success(ToDto(supplier));
    }

    // ---------- Helpers ----------

    /// <summary>Rules the request attributes cannot express. Returns null when the request is fine.</summary>
    private async Task<ServiceError?> CheckAsync(SaveSupplierRequest request, int? excludeId, CancellationToken ct)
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

        if (Categories(request.Categories).Count == 0)
        {
            return new ServiceError(ServiceErrorType.Validation, "Choose at least one category.");
        }

        var other = await suppliers.FindByPhoneDigitsAsync(digits, excludeId, ct);
        return other is null
            ? null
            : new ServiceError(ServiceErrorType.Conflict, $"This phone number already belongs to {other.Name}.");
    }

    private static void Apply(SaveSupplierRequest request, Supplier supplier)
    {
        supplier.Name = request.Name.Trim();
        supplier.Phone = request.Phone.Trim();
        supplier.ContactName = Optional(request.ContactName);
        supplier.Email = Optional(request.Email)?.ToLowerInvariant() ?? string.Empty;
        supplier.Address = Optional(request.Address) ?? string.Empty;
        supplier.RegistrationNumber = Optional(request.RegistrationNumber) ?? string.Empty;
        supplier.TaxNumber = Optional(request.TaxNumber) ?? string.Empty;
        supplier.StatisticalIdentificationNumber = Optional(request.StatisticalIdentificationNumber) ?? string.Empty;
        supplier.Categories = Categories(request.Categories);
        supplier.PaymentTermDays = request.PaymentTermDays;
        supplier.DeliveryEveryDays = request.DeliveryEveryDays;
        supplier.Notes = Optional(request.Notes);
        supplier.IsActive = request.IsActive;
    }

    private static SupplierDto ToDto(Supplier supplier) => new()
    {
        Id = supplier.Id,
        Name = supplier.Name,
        Phone = supplier.Phone,
        ContactName = supplier.ContactName,
        Email = supplier.Email,
        Address = supplier.Address,
        RegistrationNumber = supplier.RegistrationNumber,
        TaxNumber = supplier.TaxNumber,
        StatisticalIdentificationNumber = supplier.StatisticalIdentificationNumber,
        Categories = supplier.Categories,
        PaymentTermDays = supplier.PaymentTermDays,
        DeliveryEveryDays = supplier.DeliveryEveryDays,
        Notes = supplier.Notes,
        IsActive = supplier.IsActive,
        CreatedAt = supplier.CreatedAt,
        UpdatedAt = supplier.UpdatedAt,
    };

    private static ServiceResult<SupplierDto> NotFound() =>
        ServiceResult<SupplierDto>.Failure(ServiceErrorType.NotFound, "Supplier not found.");

    /// <summary>Trimmed text, or null when empty.</summary>
    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string PhoneDigits(string phone) => new(phone.Where(char.IsAsciiDigit).ToArray());

    /// <summary>Trimmed, lower-cased, without blanks or duplicates.</summary>
    private static List<string> Categories(IEnumerable<string> categories) =>
        categories
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;
}
