namespace Domain.Models;

/// <summary>
/// Audit dates shared by the business tables.
/// </summary>
public class BaseEntity
{
    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }
}
