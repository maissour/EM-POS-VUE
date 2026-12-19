namespace Domain.Models;

/// <summary>
/// Customer of the store (table: Clients): regular customers, some of them allowed to buy on credit.
/// </summary>
public class Client : BaseEntity
{
    public int Id { get; set; }

    public required string Name { get; set; }

    /// <summary>Empty when unknown.</summary>
    public required string Address { get; set; }

    public required string Phone { get; set; }

    /// <summary>Empty when unknown.</summary>
    public required string Email { get; set; }

    /// <summary>Trade register number (RC), for business clients. Empty when unknown.</summary>
    public required string RegistrationNumber { get; set; }

    /// <summary>Tax identification number (NIF): 15 digits. Empty when unknown.</summary>
    public required string TaxNumber { get; set; }

    /// <summary>Statistical identification number (NIS): 15 digits. Empty when unknown.</summary>
    public required string StatisticalIdentificationNumber { get; set; }

    /// <summary>Most the client may owe the store, in DZD; 0 = no credit allowed.</summary>
    public decimal CreditLimit { get; set; }

    public string? Notes { get; set; }
}
