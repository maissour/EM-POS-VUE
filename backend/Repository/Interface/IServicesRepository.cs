using Domain.Models;

namespace Repository.Interface;

/// <summary>
/// Data access for the Service page: repair tickets, and the day's sales the till shows.
/// </summary>
public interface IServicesRepository
{
    /// <summary>Every repair ticket, newest first.</summary>
    Task<List<ServiceTicket>> GetTicketsAsync(CancellationToken ct = default);

    /// <summary>The ticket, tracked so it can be changed and saved with <see cref="SaveChangesAsync"/>; or null.</summary>
    Task<ServiceTicket?> GetTicketByIdAsync(int id, CancellationToken ct = default);

    /// <summary>How many tickets are in each open status (Waiting, InProgress, Ready).</summary>
    Task<Dictionary<ServiceStatus, int>> CountOpenTicketsAsync(CancellationToken ct = default);

    /// <summary>The number the next ticket of this store day gets: the highest one + 1 (1 for the first sale).</summary>
    Task<int> GetNextSaleNumberAsync(DateOnly businessDay, CancellationToken ct = default);

    /// <summary>The totals of the completed (not refunded) sales of this store day.</summary>
    Task<List<decimal>> GetCompletedSaleTotalsAsync(DateOnly businessDay, CancellationToken ct = default);

    /// <summary>Adds a ticket. Saved with <see cref="SaveChangesAsync"/>.</summary>
    void Add(ServiceTicket ticket);

    Task SaveChangesAsync(CancellationToken ct = default);
}
