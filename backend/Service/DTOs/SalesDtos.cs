using System.ComponentModel.DataAnnotations;

namespace Service.DTOs;

/// <summary>A sale as returned by the API.</summary>
public sealed record SaleDto
{
    public int Id { get; init; }

    /// <summary>Ticket number of the day (1, 2, 3...).</summary>
    public int TicketNumber { get; init; }

    /// <summary>The store's day of the sale (local time), e.g. 2026-12-08.</summary>
    public DateOnly BusinessDay { get; init; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; init; }

    /// <summary>Null for a walk-in customer.</summary>
    public int? ClientId { get; init; }

    public string? ClientName { get; init; }
    public int CashierId { get; init; }
    public string CashierName { get; init; } = string.Empty;

    /// <summary>"cash", "card" or "credit".</summary>
    public string PaymentMethod { get; init; } = string.Empty;

    /// <summary>"completed" or "refunded".</summary>
    public string Status { get; init; } = string.Empty;

    public DateTime? RefundedAt { get; init; }
    public decimal TotalAmount { get; init; }

    /// <summary>Cash handed over (cash sales); the total otherwise.</summary>
    public decimal ReceivedAmount { get; init; }

    public IReadOnlyList<SaleLineDto> Lines { get; init; } = [];
}

/// <summary>One product of a sale.</summary>
public sealed record SaleLineDto
{
    public int ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string? BarCode { get; init; }
    public decimal SellPrice { get; init; }
    public decimal Quantity { get; init; }
    public decimal Total { get; init; }
}

/// <summary>Body of POST /api/sales: a sale paid at the till.</summary>
public sealed record CreateSaleRequest
{
    /// <summary>The client, or null for a walk-in customer. Required for a credit sale.</summary>
    [Range(1, int.MaxValue)]
    public int? ClientId { get; init; }

    [Required, RegularExpression("^(cash|card|credit)$", ErrorMessage = "The payment method must be cash, card or credit.")]
    public string PaymentMethod { get; init; } = string.Empty;

    /// <summary>Cash handed over (cash sales, at least the total). Null = the exact amount. Ignored otherwise.</summary>
    [Range(typeof(decimal), "0", "100000000000", ErrorMessage = "The amount received cannot be negative.")]
    public decimal? Received { get; init; }

    [Required, MinLength(1, ErrorMessage = "The sale has no product."), MaxLength(500)]
    public List<SaleLineRequest> Lines { get; init; } = [];
}

/// <summary>One product of a new sale.</summary>
public sealed record SaleLineRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }

    [Range(typeof(decimal), "0.001", "100000000", ErrorMessage = "The quantity must be more than 0.")]
    public decimal Quantity { get; init; }

    /// <summary>Unit price charged at the till.</summary>
    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "The price cannot be negative.")]
    public decimal SellPrice { get; init; }
}

/// <summary>Body of POST /api/sales/client-payments: money a client pays against their credit account.</summary>
public sealed record ClientPaymentRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose a client.")]
    public int ClientId { get; init; }

    [Range(typeof(decimal), "0.01", "100000000000", ErrorMessage = "The amount must be more than 0.")]
    public decimal Amount { get; init; }
}

/// <summary>A movement of a client's credit account: a credit sale, or a payment.</summary>
public sealed record ClientAccountEntryDto
{
    /// <summary>Unique among entries: "sale-12" or "payment-3".</summary>
    public string Key { get; init; } = string.Empty;

    public int ClientId { get; init; }

    /// <summary>"sale" or "payment".</summary>
    public string Kind { get; init; } = string.Empty;

    public decimal Amount { get; init; }

    /// <summary>UTC.</summary>
    public DateTime Date { get; init; }

    /// <summary>The sale's ticket (e.g. T-0012), or null for a payment.</summary>
    public string? Reference { get; init; }
}

/// <summary>The user making a sale or taking a payment (from the access token).</summary>
public sealed record Cashier(int Id, string Name);
