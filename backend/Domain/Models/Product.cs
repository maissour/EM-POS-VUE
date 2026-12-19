namespace Domain.Models;

/// <summary>
/// Product sold in the store (table: Products).
/// </summary>
/// <remarks>
/// Products are never deleted: one the store stops selling is set inactive, so past sales and
/// purchases keep pointing to it. The stock only changes through stock movements (sales, deliveries)
/// and stock counts, never through a plain edit.
/// </remarks>
public class Product : BaseEntity
{
    public int Id { get; set; }

    /// <summary>Name shown at the till and on tickets, e.g. "Mineral water 1.5 L".</summary>
    public required string Description { get; set; }

    /// <summary>The store's own reference (SKU). Empty when not used.</summary>
    public required string Reference { get; set; }

    /// <summary>
    /// EAN-13, EAN-8 or UPC, kept as text so leading zeros are not lost (e.g. 0012345678905).
    /// Null for items sold without a barcode (found by typing their name). Unique when set.
    /// </summary>
    public string? BarCode { get; set; }

    /// <summary>Product category (e.g. "dairy", "drinks").</summary>
    public required string Category { get; set; }

    /// <summary>Selling price at the till, in DZD.</summary>
    public decimal RetailSellPrice { get; set; }

    /// <summary>Latest buying price, in DZD (updated when a delivery is received).</summary>
    public decimal PurchasePrice { get; set; }

    /// <summary>Quantity in stock; never below 0.</summary>
    public decimal StockLevel { get; set; }

    /// <summary>Alert threshold: at or below this quantity the product is "low stock".</summary>
    public decimal MinStockLevel { get; set; }

    /// <summary>Inactive products are hidden at the till but kept for the history.</summary>
    public bool IsActive { get; set; } = true;
}
