using Service.DTOs;

namespace Service.Interface;

/// <summary>
/// The Service page: the till (selling) and the repair jobs customers leave at the store.
/// </summary>
public interface IServicesService
{
    /// <summary>Today's figures for the till and the open repairs. Zeros while nothing was sold or left.</summary>
    Task<TillDto> GetTillAsync(CancellationToken ct = default);

    /// <summary>
    /// Saves a sale paid at the till (the same rules as <see cref="ISalesService.CreateAsync"/>) and returns
    /// it with the till's figures after it.
    /// </summary>
    Task<ServiceResult<CheckoutDto>> CheckoutAsync(CreateSaleRequest request, Cashier cashier, CancellationToken ct = default);

    /// <summary>Every repair ticket, newest first.</summary>
    Task<IReadOnlyList<ServiceTicketDto>> GetTicketsAsync(CancellationToken ct = default);

    /// <summary>NotFound when there is no such ticket.</summary>
    Task<ServiceResult<ServiceTicketDto>> GetTicketAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// A device left at the store: a Waiting ticket. NotFound for an unknown client; Validation for a
    /// walk-in customer without a name or a 9-10 digit phone, or a deposit above the price.
    /// </summary>
    Task<ServiceResult<ServiceTicketDto>> CreateTicketAsync(SaveServiceTicketRequest request, Cashier cashier, CancellationToken ct = default);

    /// <summary>Changes an open ticket (same rules as create). Conflict once delivered or cancelled.</summary>
    Task<ServiceResult<ServiceTicketDto>> UpdateTicketAsync(int id, SaveServiceTicketRequest request, CancellationToken ct = default);

    /// <summary>Moves an open ticket to waiting, inProgress or ready. Conflict once delivered or cancelled.</summary>
    Task<ServiceResult<ServiceTicketDto>> SetStatusAsync(int id, ServiceStatusRequest request, CancellationToken ct = default);

    /// <summary>
    /// The customer picks the device up and pays the price minus the deposit. Conflict once delivered or
    /// cancelled; Validation for cash below what is due.
    /// </summary>
    Task<ServiceResult<ServiceTicketDto>> DeliverAsync(int id, DeliverServiceRequest request, Cashier cashier, CancellationToken ct = default);

    /// <summary>The customer takes the device back unrepaired; the deposit is given back. Conflict once delivered or cancelled.</summary>
    Task<ServiceResult<ServiceTicketDto>> CancelAsync(int id, CancellationToken ct = default);
}
