namespace Domain.Models;

/// <summary>
/// One product line received on a purchase invoice: a stock batch with its own prices (table: BatchDetails).
/// </summary>
public class BatchDetail : BaseEntity
{
    public int Id { get; set; }

    public int InvoiceId { get; set; }

    public int ProductId { get; set; }

    public string ProductName { get; set; } = string.Empty;

    /// <summary>The product's barcode at the time of the purchase, or null.</summary>
    public string? ProductBarCode { get; set; }

    public decimal ProductRetailSellPrice { get; set; }

    public decimal ProductPurchasePrice { get; set; }

    public decimal ProductQuantity { get; set; }

    /// <summary>Quantity of this batch still in stock: 0 while ordered, the quantity once received.</summary>
    public decimal ProductStockLevel { get; set; }

    public ICollection<BatchTransaction> BatchTransaction { get; set; } = new List<BatchTransaction>();
}
