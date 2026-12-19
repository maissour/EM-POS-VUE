using System.ComponentModel.DataAnnotations;

namespace Service.DTOs;

/// <summary>A supplier as returned by the API.</summary>
public sealed record SupplierDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string? ContactName { get; init; }
    public string Email { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;

    /// <summary>Trade register number (RC), or empty.</summary>
    public string RegistrationNumber { get; init; } = string.Empty;

    /// <summary>NIF: 15 digits, or empty.</summary>
    public string TaxNumber { get; init; } = string.Empty;

    /// <summary>NIS: 15 digits, or empty.</summary>
    public string StatisticalIdentificationNumber { get; init; } = string.Empty;

    public IReadOnlyList<string> Categories { get; init; } = [];
    public int PaymentTermDays { get; init; }
    public int DeliveryEveryDays { get; init; }
    public string? Notes { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}

/// <summary>Body of POST /api/suppliers and PUT /api/suppliers/{id}. Optional texts may be null or empty.</summary>
public sealed record SaveSupplierRequest
{
    [Required, StringLength(150, MinimumLength = 2)]
    public string Name { get; init; } = string.Empty;

    /// <summary>9 or 10 digits, which may be separated by spaces, dots or dashes, e.g. "021 45 12 30" or "0551 20 30 40".</summary>
    [Required, StringLength(20)]
    [RegularExpression(@"^[0-9 .\-]+$", ErrorMessage = "The phone number may only contain digits, spaces, dots and dashes.")]
    public string Phone { get; init; } = string.Empty;

    [StringLength(100)]
    public string? ContactName { get; init; }

    [StringLength(256)]
    public string? Email { get; init; }

    [StringLength(250)]
    public string? Address { get; init; }

    [StringLength(30)]
    public string? RegistrationNumber { get; init; }

    [RegularExpression(@"^(\d{15})?$", ErrorMessage = "The NIF must have 15 digits.")]
    public string? TaxNumber { get; init; }

    [RegularExpression(@"^(\d{15})?$", ErrorMessage = "The NIS must have 15 digits.")]
    public string? StatisticalIdentificationNumber { get; init; }

    /// <summary>At least one product category, e.g. ["dairy"].</summary>
    [Required, MinLength(1, ErrorMessage = "Choose at least one category."), MaxLength(20)]
    public List<string> Categories { get; init; } = [];

    [Range(0, 365)]
    public int PaymentTermDays { get; init; }

    [Range(1, 90)]
    public int DeliveryEveryDays { get; init; } = 7;

    [StringLength(500)]
    public string? Notes { get; init; }

    public bool IsActive { get; init; } = true;
}
