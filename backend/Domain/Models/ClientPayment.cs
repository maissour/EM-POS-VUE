namespace Domain.Models;

/// <summary>
/// Money a client paid against their credit account (table: ClientPayments).
/// A client's balance is their completed credit sales minus their payments.
/// </summary>
public class ClientPayment : BaseEntity
{
    public int Id { get; set; }

    public int ClientId { get; set; }

    public decimal Amount { get; set; }

    /// <summary>The user who took the payment.</summary>
    public int CashierId { get; set; }

    public string CashierName { get; set; } = string.Empty;
}
