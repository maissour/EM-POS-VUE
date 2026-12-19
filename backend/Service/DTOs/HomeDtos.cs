namespace Service.DTOs;

/// <summary>Everything the Home dashboard shows, computed for the store's current day (local time).</summary>
public sealed record HomeDto
{
    /// <summary>The store's day the figures are for, e.g. 2026-12-08.</summary>
    public DateOnly Today { get; init; }

    public DayFiguresDto TodayFigures { get; init; } = new();

    public DayFiguresDto YesterdayFigures { get; init; } = new();

    /// <summary>The last 7 days, oldest first, today last; days without sales are 0.</summary>
    public IReadOnlyList<DaySalesDto> Week { get; init; } = [];

    /// <summary>The most urgent products at or below their minimum stock (at most 6).</summary>
    public IReadOnlyList<LowStockDto> LowStock { get; init; } = [];

    /// <summary>How many products are at or below their minimum stock in all.</summary>
    public int LowStockCount { get; init; }

    /// <summary>Best sellers of the last 7 days by quantity (at most 5).</summary>
    public IReadOnlyList<TopProductDto> TopProducts { get; init; } = [];

    /// <summary>Clients who owe the most (at most 5).</summary>
    public IReadOnlyList<ClientDebtDto> Debts { get; init; } = [];

    /// <summary>What all clients owe together.</summary>
    public decimal DebtTotal { get; init; }

    /// <summary>How many clients owe something.</summary>
    public int DebtCount { get; init; }

    /// <summary>Today's latest completed sales, newest first (at most 6).</summary>
    public IReadOnlyList<RecentSaleDto> RecentSales { get; init; } = [];

    /// <summary>Open repairs, ready for pickup first, then in progress, then waiting; oldest first (at most 5).</summary>
    public IReadOnlyList<OpenServiceDto> Services { get; init; } = [];

    /// <summary>How many repairs are open in all.</summary>
    public int OpenServiceCount { get; init; }
}

/// <summary>An open repair ticket on the Home dashboard.</summary>
public sealed record OpenServiceDto
{
    public int Id { get; init; }

    /// <summary>e.g. "S-0012".</summary>
    public string Number { get; init; } = string.Empty;

    public string CustomerName { get; init; } = string.Empty;

    public string Device { get; init; } = string.Empty;

    /// <summary>"waiting", "inProgress" or "ready".</summary>
    public string Status { get; init; } = string.Empty;
}

/// <summary>Completed (not refunded) sales of one day.</summary>
public sealed record DayFiguresDto
{
    public decimal Sales { get; init; }

    public int Tickets { get; init; }

    /// <summary>Sales minus what the units sold cost to buy.</summary>
    public decimal GrossProfit { get; init; }
}

public sealed record DaySalesDto
{
    public DateOnly Date { get; init; }

    public decimal Total { get; init; }

    public int Tickets { get; init; }
}

public sealed record LowStockDto
{
    public int ProductId { get; init; }

    public string Name { get; init; } = string.Empty;

    /// <summary>The store's reference, or the barcode when there is none; empty when neither.</summary>
    public string Code { get; init; } = string.Empty;

    public decimal Stock { get; init; }

    public decimal MinStock { get; init; }
}

public sealed record TopProductDto
{
    public int ProductId { get; init; }

    public string Name { get; init; } = string.Empty;

    public decimal Quantity { get; init; }
}

public sealed record ClientDebtDto
{
    public int ClientId { get; init; }

    public string Name { get; init; } = string.Empty;

    public decimal Amount { get; init; }

    /// <summary>When the oldest credit sale not yet paid off was made (UTC).</summary>
    public DateTime Since { get; init; }
}

public sealed record RecentSaleDto
{
    public int Id { get; init; }

    /// <summary>e.g. "T-0012".</summary>
    public string Ticket { get; init; } = string.Empty;

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; init; }

    /// <summary>Null for a walk-in customer.</summary>
    public string? ClientName { get; init; }

    /// <summary>Units sold (sum of the line quantities).</summary>
    public decimal Items { get; init; }

    public decimal Total { get; init; }

    /// <summary>"cash", "card" or "credit".</summary>
    public string PaymentMethod { get; init; } = string.Empty;
}
