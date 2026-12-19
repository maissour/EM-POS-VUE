namespace Domain.Models;

/// <summary>
/// Where a purchase stands.
/// </summary>
public enum PurchaseStatus
{
    /// <summary>Ordered, not delivered yet: nothing is in stock.</summary>
    Ordered = 0,

    /// <summary>Delivered: the lines went into stock.</summary>
    Received = 1,

    /// <summary>An order that will not be delivered.</summary>
    Cancelled = 2,
}
