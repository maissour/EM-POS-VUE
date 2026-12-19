using System.ComponentModel.DataAnnotations;

namespace Service.DTOs;

/// <summary>A repair ticket as returned by the API.</summary>
public sealed record ServiceTicketDto
{
    public int Id { get; init; }

    /// <summary>The id shown to people, e.g. "S-0012".</summary>
    public string Number { get; init; } = string.Empty;

    /// <summary>Null for a walk-in customer.</summary>
    public int? ClientId { get; init; }

    public string CustomerName { get; init; } = string.Empty;
    public string CustomerPhone { get; init; } = string.Empty;
    public string Device { get; init; } = string.Empty;
    public string Problem { get; init; } = string.Empty;
    public string? Notes { get; init; }

    /// <summary>Agreed price; 0 while not quoted.</summary>
    public decimal Price { get; init; }

    public decimal Deposit { get; init; }

    /// <summary>What the customer still pays at pickup: the price minus the deposit (0 once delivered or cancelled).</summary>
    public decimal Due { get; init; }

    /// <summary>"waiting", "inProgress", "ready", "delivered" or "cancelled".</summary>
    public string Status { get; init; } = string.Empty;

    /// <summary>UTC, like every date here.</summary>
    public DateTime CreatedAt { get; init; }

    public DateTime? UpdatedAt { get; init; }
    public DateTime? ReadyAt { get; init; }
    public DateTime? DeliveredAt { get; init; }
    public DateTime? CancelledAt { get; init; }

    /// <summary>"cash" or "card" once delivered; null before.</summary>
    public string? PaymentMethod { get; init; }

    public decimal PaidAtPickup { get; init; }
    public string ReceivedByName { get; init; } = string.Empty;
    public string? DeliveredByName { get; init; }
}

/// <summary>
/// Body of POST /api/services/tickets and PUT /api/services/tickets/{id}. With a client, their name
/// and phone are used; a walk-in customer gives them here.
/// </summary>
public sealed record SaveServiceTicketRequest
{
    /// <summary>A registered client, or null for a walk-in customer.</summary>
    [Range(1, int.MaxValue)]
    public int? ClientId { get; init; }

    /// <summary>Walk-in customer's name (ignored with a client).</summary>
    [StringLength(150)]
    public string? CustomerName { get; init; }

    /// <summary>Walk-in customer's phone: 9 or 10 digits (ignored with a client).</summary>
    [StringLength(20)]
    [RegularExpression(@"^[0-9 .\-]*$", ErrorMessage = "The phone number may only contain digits, spaces, dots and dashes.")]
    public string? CustomerPhone { get; init; }

    [Required, StringLength(150, MinimumLength = 2)]
    public string Device { get; init; } = string.Empty;

    [Required, StringLength(500, MinimumLength = 2)]
    public string Problem { get; init; } = string.Empty;

    [StringLength(500)]
    public string? Notes { get; init; }

    /// <summary>0 while not quoted.</summary>
    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "The price must be between 0 and 100,000,000.")]
    public decimal Price { get; init; }

    /// <summary>Paid at drop-off; at most the price once a price is set.</summary>
    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "The deposit must be between 0 and 100,000,000.")]
    public decimal Deposit { get; init; }
}

/// <summary>Body of POST /api/services/tickets/{id}/status: moves an open ticket.</summary>
public sealed record ServiceStatusRequest
{
    [Required, RegularExpression("^(waiting|inProgress|ready)$", ErrorMessage = "The status must be waiting, inProgress or ready.")]
    public string Status { get; init; } = string.Empty;
}

/// <summary>Body of POST /api/services/tickets/{id}/deliver: the customer picks the device up and pays the rest.</summary>
public sealed record DeliverServiceRequest
{
    [Required, RegularExpression("^(cash|card)$", ErrorMessage = "The payment method must be cash or card.")]
    public string PaymentMethod { get; init; } = string.Empty;

    /// <summary>Cash handed over (at least what is due). Null = the exact amount. Ignored for card.</summary>
    [Range(typeof(decimal), "0", "100000000000", ErrorMessage = "The amount received cannot be negative.")]
    public decimal? Received { get; init; }
}

/// <summary>What the Service page shows above the till and the repairs.</summary>
public sealed record TillDto
{
    /// <summary>The store's day (local time).</summary>
    public DateOnly Today { get; init; }

    /// <summary>
    /// The ticket number the next sale will probably get (another till may sell in between: the real
    /// one comes back with the saved sale).
    /// </summary>
    public int NextTicket { get; init; }

    /// <summary>Completed (not refunded) sales of today.</summary>
    public int TodayTickets { get; init; }

    public decimal TodayTotal { get; init; }

    /// <summary>Repairs waiting, in progress or ready.</summary>
    public int OpenServices { get; init; }

    /// <summary>Repairs ready for pickup.</summary>
    public int ReadyServices { get; init; }
}

/// <summary>A sale saved at the till, with the till's figures after it.</summary>
public sealed record CheckoutDto
{
    public SaleDto Sale { get; init; } = new();
    public TillDto Till { get; init; } = new();
}
