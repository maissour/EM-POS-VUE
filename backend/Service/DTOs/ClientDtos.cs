using System.ComponentModel.DataAnnotations;

namespace Service.DTOs;

/// <summary>A client as returned by the API.</summary>
public sealed record ClientDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;

    /// <summary>Trade register number (RC), or empty.</summary>
    public string RegistrationNumber { get; init; } = string.Empty;

    /// <summary>NIF: 15 digits, or empty.</summary>
    public string TaxNumber { get; init; } = string.Empty;

    /// <summary>NIS: 15 digits, or empty.</summary>
    public string StatisticalIdentificationNumber { get; init; } = string.Empty;

    /// <summary>Most the client may owe, in DZD; 0 = no credit.</summary>
    public decimal CreditLimit { get; init; }

    public string? Notes { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}

/// <summary>Body of POST /api/clients and PUT /api/clients/{id}. Optional texts may be null or empty.</summary>
public sealed record SaveClientRequest
{
    [Required, StringLength(150, MinimumLength = 2)]
    public string Name { get; init; } = string.Empty;

    /// <summary>9 or 10 digits, which may be separated by spaces, dots or dashes, e.g. "0550 12 34 56".</summary>
    [Required, StringLength(20)]
    [RegularExpression(@"^[0-9 .\-]+$", ErrorMessage = "The phone number may only contain digits, spaces, dots and dashes.")]
    public string Phone { get; init; } = string.Empty;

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

    /// <summary>0 = no credit.</summary>
    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "The credit limit must be between 0 and 100,000,000.")]
    public decimal CreditLimit { get; init; }

    [StringLength(500)]
    public string? Notes { get; init; }
}
