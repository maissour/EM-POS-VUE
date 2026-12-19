namespace Domain.Models;

/// <summary>
/// How much of an invoice has been paid.
/// </summary>
public enum PaymentState
{
    Unpaid = 0,
    PartiallyPaid = 1,
    Paid = 2,
}
