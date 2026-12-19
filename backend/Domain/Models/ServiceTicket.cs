namespace Domain.Models;

/// <summary>
/// A repair job (table: ServiceTickets): a device a customer left at the store, from drop-off to pickup.
/// Shown as S-0001 (its id).
/// </summary>
/// <remarks>
/// Tickets are never deleted: a job the customer does not want any more is <see cref="ServiceStatus.Cancelled"/>
/// and its deposit is given back. The customer's name and phone are copied when the ticket is written, so
/// a walk-in customer can leave a repair too.
/// </remarks>
public class ServiceTicket : BaseEntity
{
    public int Id { get; set; }

    /// <summary>The registered client (<see cref="Client"/>), or null for a walk-in customer.</summary>
    public int? ClientId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    /// <summary>Number to call when the device is ready.</summary>
    public string CustomerPhone { get; set; } = string.Empty;

    /// <summary>What was left, e.g. "Samsung A15, black".</summary>
    public string Device { get; set; } = string.Empty;

    /// <summary>What the customer says is wrong.</summary>
    public string Problem { get; set; } = string.Empty;

    /// <summary>The technician's notes (diagnosis, parts used...).</summary>
    public string? Notes { get; set; }

    /// <summary>Agreed price of the repair, in DZD; 0 while not quoted (or a free repair).</summary>
    public decimal Price { get; set; }

    /// <summary>Paid at drop-off; taken off what is left to pay at pickup.</summary>
    public decimal Deposit { get; set; }

    public ServiceStatus Status { get; set; }

    public DateTime? ReadyAt { get; set; }

    public DateTime? DeliveredAt { get; set; }

    public DateTime? CancelledAt { get; set; }

    /// <summary>How the rest was paid at pickup (cash or card); null until delivered.</summary>
    public PaymentMethod? PaymentMethod { get; set; }

    /// <summary>Paid at pickup: the price minus the deposit.</summary>
    public decimal PaidAtPickup { get; set; }

    /// <summary>The user who took the device in.</summary>
    public int ReceivedById { get; set; }

    public string ReceivedByName { get; set; } = string.Empty;

    /// <summary>The user who gave the device back, once delivered.</summary>
    public string? DeliveredByName { get; set; }
}

/// <summary>
/// Where a repair job stands. Waiting, InProgress and Ready are open; Delivered and Cancelled are closed for good.
/// </summary>
public enum ServiceStatus
{
    /// <summary>Left at the store, not started.</summary>
    Waiting = 0,

    InProgress = 1,

    /// <summary>Repaired: waiting for the customer to pick it up.</summary>
    Ready = 2,

    /// <summary>Picked up and paid.</summary>
    Delivered = 3,

    /// <summary>Given back unrepaired at the customer's request; the deposit was given back.</summary>
    Cancelled = 4,
}
