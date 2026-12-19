namespace Domain.Models;

/// <summary>
/// Quantity taken from a batch by a transaction (table: BatchTransactions).
/// Links <see cref="Transaction"/> and <see cref="BatchDetail"/>: a sale takes its units from the oldest
/// batches still in stock first. Units the product had before any delivery (opening stock) have no batch.
/// </summary>
public class BatchTransaction : BaseEntity
{
    public int TransactionId { get; set; }

    public int BatchDetailId { get; set; }

    /// <summary>The sale's client, or 0 for a walk-in customer.</summary>
    public int ClientId { get; set; }

    public decimal Quantity { get; set; }

    public decimal SellPrice { get; set; }

    public Transaction Transaction { get; set; } = null!;

    public BatchDetail BatchDetail { get; set; } = null!;
}
