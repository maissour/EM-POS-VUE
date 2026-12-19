using System.Globalization;
using Domain.Models;
using Repository.Interface;
using Service.DTOs;
using Service.Interface;

namespace Service.Application;

/// <summary>
/// The Service page: the till's figures and checkout (sales are saved by <see cref="ISalesService"/>), and
/// repair jobs: Waiting → InProgress → Ready → Delivered (paid), or Cancelled (deposit given back).
/// Delivered and cancelled tickets do not change any more.
/// </summary>
public sealed class ServicesService(
    IServicesRepository services,
    ISalesService sales,
    IClientRepository clients,
    TimeProvider timeProvider) : IServicesService
{
    public async Task<TillDto> GetTillAsync(CancellationToken ct = default)
    {
        var today = Today();
        var totals = await services.GetCompletedSaleTotalsAsync(today, ct);
        var open = await services.CountOpenTicketsAsync(ct);
        return new TillDto
        {
            Today = today,
            NextTicket = await services.GetNextSaleNumberAsync(today, ct),
            TodayTickets = totals.Count,
            TodayTotal = Money(totals.Sum()),
            OpenServices = open.Values.Sum(),
            ReadyServices = open.GetValueOrDefault(ServiceStatus.Ready),
        };
    }

    public async Task<ServiceResult<CheckoutDto>> CheckoutAsync(CreateSaleRequest request, Cashier cashier, CancellationToken ct = default)
    {
        var saved = await sales.CreateAsync(request, cashier, ct);
        if (!saved.Succeeded)
        {
            return ServiceResult<CheckoutDto>.Failure(saved.Error.Type, saved.Error.Message);
        }

        return ServiceResult<CheckoutDto>.Success(new CheckoutDto
        {
            Sale = saved.Value,
            Till = await GetTillAsync(ct),
        });
    }

    public async Task<IReadOnlyList<ServiceTicketDto>> GetTicketsAsync(CancellationToken ct = default) =>
        (await services.GetTicketsAsync(ct)).Select(ToDto).ToList();

    public async Task<ServiceResult<ServiceTicketDto>> GetTicketAsync(int id, CancellationToken ct = default)
    {
        var ticket = await services.GetTicketByIdAsync(id, ct);
        return ticket is null ? NotFound() : Success(ticket);
    }

    public async Task<ServiceResult<ServiceTicketDto>> CreateTicketAsync(SaveServiceTicketRequest request, Cashier cashier, CancellationToken ct = default)
    {
        var ticket = new ServiceTicket
        {
            Status = ServiceStatus.Waiting,
            ReceivedById = cashier.Id,
            ReceivedByName = cashier.Name,
            CreatedAt = UtcNow(),
        };

        var error = await ApplyAsync(ticket, request, ct);
        if (error is not null)
        {
            return Failure(error);
        }

        services.Add(ticket);
        await services.SaveChangesAsync(ct);
        return Success(ticket);
    }

    public async Task<ServiceResult<ServiceTicketDto>> UpdateTicketAsync(int id, SaveServiceTicketRequest request, CancellationToken ct = default)
    {
        using var _ = await StockLock.AcquireAsync(ct);

        var ticket = await services.GetTicketByIdAsync(id, ct);
        if (ticket is null)
        {
            return NotFound();
        }

        if (Closed(ticket) is { } closed)
        {
            return closed;
        }

        var error = await ApplyAsync(ticket, request, ct);
        if (error is not null)
        {
            return Failure(error);
        }

        ticket.UpdatedAt = UtcNow();
        await services.SaveChangesAsync(ct);
        return Success(ticket);
    }

    public async Task<ServiceResult<ServiceTicketDto>> SetStatusAsync(int id, ServiceStatusRequest request, CancellationToken ct = default)
    {
        using var _ = await StockLock.AcquireAsync(ct);

        var ticket = await services.GetTicketByIdAsync(id, ct);
        if (ticket is null)
        {
            return NotFound();
        }

        if (Closed(ticket) is { } closed)
        {
            return closed;
        }

        var status = request.Status switch
        {
            "inProgress" => ServiceStatus.InProgress,
            "ready" => ServiceStatus.Ready,
            _ => ServiceStatus.Waiting,
        };

        if (ticket.Status != status)
        {
            var now = UtcNow();
            ticket.Status = status;
            ticket.ReadyAt = status == ServiceStatus.Ready ? now : null;
            ticket.UpdatedAt = now;
            await services.SaveChangesAsync(ct);
        }

        return Success(ticket);
    }

    public async Task<ServiceResult<ServiceTicketDto>> DeliverAsync(int id, DeliverServiceRequest request, Cashier cashier, CancellationToken ct = default)
    {
        using var _ = await StockLock.AcquireAsync(ct);

        var ticket = await services.GetTicketByIdAsync(id, ct);
        if (ticket is null)
        {
            return NotFound();
        }

        if (Closed(ticket) is { } closed)
        {
            return closed;
        }

        if (ticket.Deposit > ticket.Price)
        {
            return Failure(new ServiceError(ServiceErrorType.Validation,
                $"The deposit ({Format(ticket.Deposit)}) is more than the price: set the price of the repair first."));
        }

        var due = ticket.Price - ticket.Deposit;
        var method = request.PaymentMethod == "card" ? PaymentMethod.Card : PaymentMethod.Cash;
        if (method == PaymentMethod.Cash && request.Received is { } received && Money(received) < due)
        {
            return Failure(new ServiceError(ServiceErrorType.Validation,
                $"The cash received is less than what is due ({Format(due)})."));
        }

        var now = UtcNow();
        ticket.Status = ServiceStatus.Delivered;
        ticket.DeliveredAt = now;
        ticket.PaymentMethod = method;
        ticket.PaidAtPickup = due;
        ticket.DeliveredByName = cashier.Name;
        ticket.UpdatedAt = now;
        await services.SaveChangesAsync(ct);
        return Success(ticket);
    }

    public async Task<ServiceResult<ServiceTicketDto>> CancelAsync(int id, CancellationToken ct = default)
    {
        using var _ = await StockLock.AcquireAsync(ct);

        var ticket = await services.GetTicketByIdAsync(id, ct);
        if (ticket is null)
        {
            return NotFound();
        }

        if (Closed(ticket) is { } closed)
        {
            return closed;
        }

        var now = UtcNow();
        ticket.Status = ServiceStatus.Cancelled;
        ticket.CancelledAt = now;
        ticket.UpdatedAt = now;
        await services.SaveChangesAsync(ct);
        return Success(ticket);
    }

    // ---------- Helpers ----------

    /// <summary>Copies the request onto the ticket. Returns why it cannot, or null.</summary>
    private async Task<ServiceError?> ApplyAsync(ServiceTicket ticket, SaveServiceTicketRequest request, CancellationToken ct)
    {
        if (request.ClientId is { } clientId)
        {
            var client = await clients.GetByIdAsync(clientId, ct);
            if (client is null)
            {
                return new ServiceError(ServiceErrorType.NotFound, "Client not found.");
            }

            ticket.ClientId = client.Id;
            ticket.CustomerName = client.Name;
            ticket.CustomerPhone = client.Phone;
        }
        else
        {
            var name = request.CustomerName?.Trim() ?? string.Empty;
            if (name.Length < 2)
            {
                return new ServiceError(ServiceErrorType.Validation, "Give the customer's name.");
            }

            var phone = request.CustomerPhone?.Trim() ?? string.Empty;
            var digits = phone.Count(char.IsAsciiDigit);
            if (digits is < 9 or > 10)
            {
                return new ServiceError(ServiceErrorType.Validation, "The phone number must have 9 or 10 digits.");
            }

            ticket.ClientId = null;
            ticket.CustomerName = name;
            ticket.CustomerPhone = phone;
        }

        var price = Money(request.Price);
        var deposit = Money(request.Deposit);
        if (price > 0 && deposit > price)
        {
            return new ServiceError(ServiceErrorType.Validation, "The deposit cannot be more than the price.");
        }

        ticket.Device = request.Device.Trim();
        ticket.Problem = request.Problem.Trim();
        ticket.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        ticket.Price = price;
        ticket.Deposit = deposit;
        return null;
    }

    /// <summary>A Conflict when the ticket was delivered or cancelled (it cannot change any more), or null.</summary>
    private static ServiceResult<ServiceTicketDto>? Closed(ServiceTicket ticket) => ticket.Status switch
    {
        ServiceStatus.Delivered => Failure(new ServiceError(ServiceErrorType.Conflict, "This repair was already delivered.")),
        ServiceStatus.Cancelled => Failure(new ServiceError(ServiceErrorType.Conflict, "This repair was cancelled.")),
        _ => null,
    };

    private static bool IsOpen(ServiceTicket ticket) =>
        ticket.Status is ServiceStatus.Waiting or ServiceStatus.InProgress or ServiceStatus.Ready;

    private static ServiceTicketDto ToDto(ServiceTicket ticket) => new()
    {
        Id = ticket.Id,
        Number = $"S-{ticket.Id:0000}",
        ClientId = ticket.ClientId,
        CustomerName = ticket.CustomerName,
        CustomerPhone = ticket.CustomerPhone,
        Device = ticket.Device,
        Problem = ticket.Problem,
        Notes = ticket.Notes,
        Price = ticket.Price,
        Deposit = ticket.Deposit,
        Due = IsOpen(ticket) ? Math.Max(0, ticket.Price - ticket.Deposit) : 0,
        Status = ticket.Status switch
        {
            ServiceStatus.InProgress => "inProgress",
            ServiceStatus.Ready => "ready",
            ServiceStatus.Delivered => "delivered",
            ServiceStatus.Cancelled => "cancelled",
            _ => "waiting",
        },
        CreatedAt = ticket.CreatedAt,
        UpdatedAt = ticket.UpdatedAt,
        ReadyAt = ticket.ReadyAt,
        DeliveredAt = ticket.DeliveredAt,
        CancelledAt = ticket.CancelledAt,
        PaymentMethod = ticket.PaymentMethod switch
        {
            PaymentMethod.Card => "card",
            PaymentMethod.Cash => "cash",
            _ => null,
        },
        PaidAtPickup = ticket.PaidAtPickup,
        ReceivedByName = ticket.ReceivedByName,
        DeliveredByName = ticket.DeliveredByName,
    };

    private static ServiceResult<ServiceTicketDto> Success(ServiceTicket ticket) =>
        ServiceResult<ServiceTicketDto>.Success(ToDto(ticket));

    private static ServiceResult<ServiceTicketDto> Failure(ServiceError error) =>
        ServiceResult<ServiceTicketDto>.Failure(error.Type, error.Message);

    private static ServiceResult<ServiceTicketDto> NotFound() =>
        Failure(new ServiceError(ServiceErrorType.NotFound, "Repair not found."));

    private DateOnly Today() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(UtcNow(), timeProvider.LocalTimeZone));

    private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string Format(decimal value) => value.ToString("#,0.00", CultureInfo.InvariantCulture) + " DZD";

    private DateTime UtcNow() => timeProvider.GetUtcNow().UtcDateTime;
}
