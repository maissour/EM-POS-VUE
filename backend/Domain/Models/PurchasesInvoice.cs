namespace Domain.Models;

/// <summary>
/// Purchase invoice received from a supplier (table: PurchasesInvoices).
/// The business partner's details are copied at the time of the invoice.
/// </summary>
/// <remarks>
/// A purchase is either an order still to be delivered (<see cref="PurchaseStatus.Ordered"/>, a draft
/// invoice) or goods received (<see cref="PurchaseStatus.Received"/>), whose lines went into stock.
/// An order nothing was paid on can be cancelled. Purchases are never deleted.
/// The order date is <see cref="BaseEntity.CreatedAt"/>.
/// </remarks>
public class PurchasesInvoice : BaseEntity
{
    public int Id { get; set; }

    /// <summary>The store's own purchase number (1, 2, 3...), shown as PO-0001.</summary>
    public int InvoiceNumber { get; set; }

    /// <summary>The supplier (<see cref="Supplier"/>).</summary>
    public int BusinessPartnerId { get; set; }

    public string BusinessPartnerName { get; set; } = string.Empty;

    public string BusinessPartnerPhone { get; set; } = string.Empty;

    public string BusinessPartnerAddress { get; set; } = string.Empty;

    public string BusinessPartnerRegistrationNumber { get; set; } = string.Empty;

    /// <summary>Not used by purchases yet: 0.</summary>
    public int TransactionId { get; set; }

    /// <summary>True while the purchase is an order not delivered yet (<see cref="Status"/> = Ordered).</summary>
    public bool IsDraft { get; set; }

    public PaymentState PaymentState { get; set; }

    /// <summary>The supplier's invoice or delivery note number, or null.</summary>
    public string? Reference { get; set; }

    public PurchaseStatus Status { get; set; }

    /// <summary>Delivery day announced for an order; null once received or for a direct delivery.</summary>
    public DateTime? ExpectedAt { get; set; }

    public DateTime? ReceivedAt { get; set; }

    /// <summary>Last day to pay: delivery + the supplier's payment term. Null when paid on delivery.</summary>
    public DateTime? DueDate { get; set; }

    /// <summary>Sum of the line totals.</summary>
    public decimal TotalAmount { get; set; }

    public decimal PaidAmount { get; set; }

    /// <summary>The products bought: one batch per product.</summary>
    public ICollection<BatchDetail> BatchDetails { get; set; } = new List<BatchDetail>();
}
