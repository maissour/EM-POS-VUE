namespace Domain.Models;

/// <summary>
/// One product of a sale, as printed on the ticket (table: TransactionLines).
/// The product's name and barcode are copied at the time of the sale.
/// </summary>
public class TransactionLine
{
    public int Id { get; set; }

    public int TransactionId { get; set; }

    public int ProductId { get; set; }

    public string ProductName { get; set; } = string.Empty;

    public string? ProductBarCode { get; set; }

    /// <summary>Unit price charged.</summary>
    public decimal SellPrice { get; set; }

    public decimal Quantity { get; set; }

    /// <summary>Quantity × unit price, rounded to the cent.</summary>
    public decimal Total { get; set; }
}
