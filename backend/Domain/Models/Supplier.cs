namespace Domain.Models;

/// <summary>
/// Supplier the store buys from (table: Suppliers).
/// </summary>
/// <remarks>
/// Suppliers are never deleted: a supplier the store stops working with is set inactive,
/// so its purchase history keeps pointing to it.
/// </remarks>
public class Supplier : BaseEntity
{
    public int Id { get; set; }

    public required string Name { get; set; }

    /// <summary>Empty when unknown.</summary>
    public required string Address { get; set; }

    public required string Phone { get; set; }

    /// <summary>Empty when unknown.</summary>
    public required string Email { get; set; }

    /// <summary>Trade register number (RC). Empty when unknown.</summary>
    public required string RegistrationNumber { get; set; }

    /// <summary>Tax identification number (NIF): 15 digits. Empty when unknown.</summary>
    public required string TaxNumber { get; set; }

    /// <summary>Statistical identification number (NIS): 15 digits. Empty when unknown.</summary>
    public required string StatisticalIdentificationNumber { get; set; }

    /// <summary>Person to call at the supplier (sales rep, driver...).</summary>
    public string? ContactName { get; set; }

    /// <summary>Days the store has to pay after a delivery; 0 = paid on delivery.</summary>
    public int PaymentTermDays { get; set; }

    /// <summary>Usual number of days between two deliveries.</summary>
    public int DeliveryEveryDays { get; set; } = 7;

    /// <summary>Product categories the supplier delivers (e.g. "dairy", "drinks").</summary>
    public List<string> Categories { get; set; } = [];

    public string? Notes { get; set; }

    /// <summary>Inactive suppliers are kept for the history but cannot receive new purchases.</summary>
    public bool IsActive { get; set; } = true;
}
