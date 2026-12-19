using Service.DTOs;

namespace Service.Interface;

public interface ISalesService
{
    /// <summary>Sales made between <paramref name="from"/> and <paramref name="to"/> (UTC, null = no limit), newest first.</summary>
    Task<IReadOnlyList<SaleDto>> GetAllAsync(DateTime? from, DateTime? to, CancellationToken ct = default);

    /// <summary>NotFound when there is no such sale.</summary>
    Task<ServiceResult<SaleDto>> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Saves a sale paid at the till: it gets the next ticket number of the day and its units leave the
    /// stock (oldest batches first). NotFound for an unknown client or product; Validation for a product
    /// listed twice, cash below the total, or a credit sale without a client, without credit allowed or
    /// over the client's limit.
    /// </summary>
    Task<ServiceResult<SaleDto>> CreateAsync(CreateSaleRequest request, Cashier cashier, CancellationToken ct = default);

    /// <summary>The client gives everything back: the units go back into stock. Conflict when already refunded.</summary>
    Task<ServiceResult<SaleDto>> RefundAsync(int id, CancellationToken ct = default);

    /// <summary>Credit sales and payments of one client (or of every client when null), oldest first.</summary>
    Task<IReadOnlyList<ClientAccountEntryDto>> GetClientEntriesAsync(int? clientId, CancellationToken ct = default);

    /// <summary>A client pays against their credit account. NotFound for an unknown client; Validation when more than they owe.</summary>
    Task<ServiceResult<ClientAccountEntryDto>> PayClientAsync(ClientPaymentRequest request, Cashier cashier, CancellationToken ct = default);
}
