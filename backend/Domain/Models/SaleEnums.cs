namespace Domain.Models;

/// <summary>
/// How a sale was paid.
/// </summary>
public enum PaymentMethod
{
    Cash = 0,
    Card = 1,

    /// <summary>On the client's account, paid later (<see cref="ClientPayment"/>).</summary>
    Credit = 2,
}

/// <summary>
/// Where a sale stands.
/// </summary>
public enum SaleStatus
{
    Completed = 0,

    /// <summary>Given back: the units went back into stock.</summary>
    Refunded = 1,
}
