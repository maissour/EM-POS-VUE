using Domain.Models;
using Repository.Interface;
using Service.DTOs;
using Service.Interface;

namespace Service.Application;

/// <summary>
/// The Home dashboard: figures computed from the recorded sales, products and client accounts.
/// Refunded sales count nowhere. Days are the store's days (local time), like ticket numbers.
/// </summary>
public sealed class HomeService(IHomeRepository home, TimeProvider timeProvider) : IHomeService
{
    private const int WeekDays = 7;
    private const int LowStockShown = 6;
    private const int TopProductsShown = 5;
    private const int DebtsShown = 5;
    private const int RecentSalesShown = 6;
    private const int ServicesShown = 5;

    public async Task<HomeDto> GetAsync(CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, timeProvider.LocalTimeZone));
        var yesterday = today.AddDays(-1);
        var firstDay = today.AddDays(1 - WeekDays);

        var weekSales = await home.GetCompletedSalesAsync(firstDay, today, ct);
        var lowStock = await home.GetLowStockProductsAsync(ct);
        var (debts, debtTotal) = await GetDebtsAsync(ct);
        var openServices = await home.GetOpenServiceTicketsAsync(ct);

        // Units taken from the opening stock have no batch: they cost the product's current buying price.
        var soldIds = weekSales
            .Where(s => s.BusinessDay >= yesterday)
            .SelectMany(s => s.Lines)
            .Select(l => l.ProductId)
            .Distinct()
            .ToList();
        var buyingPrices = soldIds.Count == 0
            ? new Dictionary<int, decimal>()
            : await home.GetPurchasePricesAsync(soldIds, ct);

        return new HomeDto
        {
            Today = today,
            TodayFigures = Figures(weekSales.Where(s => s.BusinessDay == today), buyingPrices),
            YesterdayFigures = Figures(weekSales.Where(s => s.BusinessDay == yesterday), buyingPrices),
            Week = Enumerable.Range(0, WeekDays)
                .Select(offset =>
                {
                    var day = firstDay.AddDays(offset);
                    var ofDay = weekSales.Where(s => s.BusinessDay == day).ToList();
                    return new DaySalesDto { Date = day, Total = Money(ofDay.Sum(s => s.TotalAmount)), Tickets = ofDay.Count };
                })
                .ToList(),
            LowStock = lowStock
                .Take(LowStockShown)
                .Select(p => new LowStockDto
                {
                    ProductId = p.Id,
                    Name = p.Description,
                    Code = string.IsNullOrWhiteSpace(p.Reference) ? p.BarCode ?? string.Empty : p.Reference,
                    Stock = p.StockLevel,
                    MinStock = p.MinStockLevel,
                })
                .ToList(),
            LowStockCount = lowStock.Count,
            TopProducts = weekSales
                .SelectMany(s => s.Lines) // newest sale first: First() is the product's latest name
                .GroupBy(l => l.ProductId)
                .Select(g => new TopProductDto { ProductId = g.Key, Name = g.First().ProductName, Quantity = g.Sum(l => l.Quantity) })
                .OrderByDescending(p => p.Quantity)
                .ThenBy(p => p.Name)
                .Take(TopProductsShown)
                .ToList(),
            Debts = debts.Take(DebtsShown).ToList(),
            DebtTotal = debtTotal,
            DebtCount = debts.Count,
            RecentSales = weekSales
                .Where(s => s.BusinessDay == today)
                .Take(RecentSalesShown)
                .Select(s => new RecentSaleDto
                {
                    Id = s.Id,
                    Ticket = $"T-{s.TransactionNumber:0000}",
                    CreatedAt = s.CreatedAt,
                    ClientName = s.ClientName,
                    Items = s.Lines.Sum(l => l.Quantity),
                    Total = s.TotalAmount,
                    PaymentMethod = s.PaymentMethod.ToString().ToLowerInvariant(),
                })
                .ToList(),
            Services = openServices
                .OrderByDescending(s => s.Status) // Ready, then InProgress, then Waiting
                .ThenBy(s => s.Id)
                .Take(ServicesShown)
                .Select(s => new OpenServiceDto
                {
                    Id = s.Id,
                    Number = $"S-{s.Id:0000}",
                    CustomerName = s.CustomerName,
                    Device = s.Device,
                    Status = s.Status switch
                    {
                        ServiceStatus.Ready => "ready",
                        ServiceStatus.InProgress => "inProgress",
                        _ => "waiting",
                    },
                })
                .ToList(),
            OpenServiceCount = openServices.Count,
        };
    }

    /// <summary>Sales, tickets and gross profit of these sales.</summary>
    private static DayFiguresDto Figures(IEnumerable<Transaction> sales, IReadOnlyDictionary<int, decimal> buyingPrices)
    {
        var list = sales.ToList();
        var total = list.Sum(s => s.TotalAmount);
        var cost = list.Sum(s => Cost(s, buyingPrices));
        return new DayFiguresDto { Sales = Money(total), Tickets = list.Count, GrossProfit = Money(total - cost) };
    }

    /// <summary>What the units of a sale cost to buy: their batch's price, or the current price without a batch.</summary>
    private static decimal Cost(Transaction sale, IReadOnlyDictionary<int, decimal> buyingPrices)
    {
        decimal cost = 0;
        foreach (var line in sale.Lines)
        {
            var batches = sale.BatchTransaction.Where(bt => bt.BatchDetail.ProductId == line.ProductId).ToList();
            cost += batches.Sum(bt => bt.Quantity * bt.BatchDetail.ProductPurchasePrice);
            var unbatched = Math.Max(0, line.Quantity - batches.Sum(bt => bt.Quantity));
            cost += unbatched * buyingPrices.GetValueOrDefault(line.ProductId);
        }

        return cost;
    }

    /// <summary>
    /// Every client who owes something, largest debt first, and the total owed. Payments pay off the
    /// oldest credit sales first: the debt dates from the oldest sale not fully paid off.
    /// </summary>
    private async Task<(List<ClientDebtDto> Debts, decimal Total)> GetDebtsAsync(CancellationToken ct)
    {
        var creditSales = await home.GetCreditSalesAsync(ct);
        if (creditSales.Count == 0)
        {
            return ([], 0);
        }

        var paid = (await home.GetClientPaymentsAsync(ct))
            .GroupBy(p => p.ClientId)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

        var debts = new List<ClientDebtDto>();
        foreach (var client in creditSales.GroupBy(s => s.ClientId!.Value))
        {
            var payments = paid.GetValueOrDefault(client.Key);
            var owed = client.Sum(s => s.TotalAmount) - payments;
            if (owed <= 0)
            {
                continue;
            }

            var since = client.First().CreatedAt;
            foreach (var sale in client) // oldest first
            {
                if (payments < sale.TotalAmount)
                {
                    since = sale.CreatedAt;
                    break;
                }

                payments -= sale.TotalAmount;
            }

            debts.Add(new ClientDebtDto
            {
                ClientId = client.Key,
                Name = client.Last().ClientName ?? string.Empty,
                Amount = Money(owed),
                Since = since,
            });
        }

        if (debts.Count > 0)
        {
            var names = await home.GetClientNamesAsync(debts.Select(d => d.ClientId).ToList(), ct);
            debts = debts
                .Select(d => names.TryGetValue(d.ClientId, out var name) ? d with { Name = name } : d)
                .ToList();
        }

        return (
            debts.OrderByDescending(d => d.Amount).ThenBy(d => d.Name).ToList(),
            Money(debts.Sum(d => d.Amount)));
    }

    private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
