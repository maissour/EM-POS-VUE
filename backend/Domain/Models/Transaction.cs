namespace Domain.Models;

/// <summary>
/// A sale at the till (table: Transactions): its ticket lines, and the stock batches its units came from.
/// </summary>
/// <remarks>
/// Sales are never deleted or changed: a sale given back is <see cref="SaleStatus.Refunded"/> and its units
/// go back into stock. The client's and the cashier's names are copied at the time of the sale.
/// </remarks>
public class Transaction : BaseEntity
{
    public int Id { get; set; }

    /// <summary>Ticket number of the day (1, 2, 3...), shown as T-0001; it starts again each day.</summary>
    public int TransactionNumber { get; set; }

    /// <summary>The store's day the sale belongs to (local time).</summary>
    public DateOnly BusinessDay { get; set; }

    /// <summary>The client (<see cref="Client"/>), or null for a walk-in customer.</summary>
    public int? ClientId { get; set; }

    public string? ClientName { get; set; }

    /// <summary>The user who made the sale.</summary>
    public int CashierId { get; set; }

    public string CashierName { get; set; } = string.Empty;

    public PaymentMethod PaymentMethod { get; set; }

    public SaleStatus Status { get; set; }

    public DateTime? RefundedAt { get; set; }

    /// <summary>Sum of the line totals.</summary>
    public decimal TotalAmount { get; set; }

    /// <summary>Cash handed over by the client (cash sales); the total otherwise.</summary>
    public decimal ReceivedAmount { get; set; }

    /// <summary>The products sold, one line per product.</summary>
    public ICollection<TransactionLine> Lines { get; set; } = new List<TransactionLine>();

    public ICollection<BatchTransaction> BatchTransaction { get; set; } = new List<BatchTransaction>();
}
