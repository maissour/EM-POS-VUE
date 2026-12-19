using System.ComponentModel.DataAnnotations;

namespace Service.DTOs;

/// <summary>A purchase as returned by the API.</summary>
public sealed record PurchaseDto
{
    public int Id { get; init; }

    /// <summary>The store's own purchase number (1, 2, 3...).</summary>
    public int InvoiceNumber { get; init; }

    public int SupplierId { get; init; }

    /// <summary>The supplier's name when the purchase was made.</summary>
    public string SupplierName { get; init; } = string.Empty;

    public string SupplierPhone { get; init; } = string.Empty;

    /// <summary>The supplier's invoice or delivery note number, or null.</summary>
    public string? Reference { get; init; }

    /// <summary>"ordered", "received" or "cancelled".</summary>
    public string Status { get; init; } = string.Empty;

    /// <summary>"unpaid", "partiallyPaid" or "paid".</summary>
    public string PaymentState { get; init; } = string.Empty;

    /// <summary>When the purchase was made (ordered, or received for a direct delivery).</summary>
    public DateTime OrderedAt { get; init; }

    public DateTime? ExpectedAt { get; init; }
    public DateTime? ReceivedAt { get; init; }

    /// <summary>Last day to pay; null when the supplier is paid on delivery or the goods are not received.</summary>
    public DateTime? DueDate { get; init; }

    public decimal TotalAmount { get; init; }
    public decimal PaidAmount { get; init; }
    public IReadOnlyList<PurchaseLineDto> Lines { get; init; } = [];
}

/// <summary>One product of a purchase.</summary>
public sealed record PurchaseLineDto
{
    public int ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string? BarCode { get; init; }

    /// <summary>Unit cost paid to the supplier.</summary>
    public decimal PurchasePrice { get; init; }

    public decimal Quantity { get; init; }

    /// <summary>Quantity × unit cost, rounded to the cent.</summary>
    public decimal Total { get; init; }
}

/// <summary>Body of POST /api/purchases.</summary>
public sealed record CreatePurchaseRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose a supplier.")]
    public int SupplierId { get; init; }

    [StringLength(50)]
    public string? Reference { get; init; }

    /// <summary>true: the goods are here and go into stock now; false: an order delivered later.</summary>
    public bool Received { get; init; }

    /// <summary>Announced delivery day. Required for an order, ignored for goods received.</summary>
    public DateTime? ExpectedAt { get; init; }

    /// <summary>Paid to the supplier now (0 to the total).</summary>
    [Range(typeof(decimal), "0", "100000000000", ErrorMessage = "The amount paid cannot be negative.")]
    public decimal Paid { get; init; }

    [Required, MinLength(1, ErrorMessage = "Add at least one product."), MaxLength(500)]
    public List<PurchaseLineRequest> Lines { get; init; } = [];
}

/// <summary>One product of a new purchase.</summary>
public sealed record PurchaseLineRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }

    [Range(typeof(decimal), "0.001", "100000000", ErrorMessage = "The quantity must be more than 0.")]
    public decimal Quantity { get; init; }

    /// <summary>Unit cost paid to the supplier; it becomes the product's buying price when received.</summary>
    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "The unit cost cannot be negative.")]
    public decimal PurchasePrice { get; init; }
}

/// <summary>Body of POST /api/purchases/{id}/payments.</summary>
public sealed record PurchasePaymentRequest
{
    [Range(typeof(decimal), "0.01", "100000000000", ErrorMessage = "The amount must be more than 0.")]
    public decimal Amount { get; init; }
}

/// <summary>Body of POST /api/purchases/supplier-payments: a payment that settles the supplier's oldest debts first.</summary>
public sealed record SupplierPaymentRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose a supplier.")]
    public int SupplierId { get; init; }

    [Range(typeof(decimal), "0.01", "100000000000", ErrorMessage = "The amount must be more than 0.")]
    public decimal Amount { get; init; }
}
