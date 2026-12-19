using System.ComponentModel.DataAnnotations;

namespace Service.DTOs;

/// <summary>A product as returned by the API.</summary>
public sealed record ProductDto
{
    public int Id { get; init; }

    /// <summary>Name shown at the till.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>The store's own reference (SKU), or empty.</summary>
    public string Reference { get; init; } = string.Empty;

    /// <summary>EAN-13 / EAN-8 / UPC, or null.</summary>
    public string? BarCode { get; init; }

    public string Category { get; init; } = string.Empty;
    public decimal RetailSellPrice { get; init; }
    public decimal PurchasePrice { get; init; }
    public decimal StockLevel { get; init; }
    public decimal MinStockLevel { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}

/// <summary>Body of POST /api/products and PUT /api/products/{id}.</summary>
public sealed record SaveProductRequest
{
    [Required, StringLength(150, MinimumLength = 2)]
    public string Description { get; init; } = string.Empty;

    [StringLength(50)]
    public string? Reference { get; init; }

    /// <summary>8 to 14 digits; a 13-digit code must have a valid EAN-13 check digit. Null or empty = no barcode.</summary>
    [RegularExpression(@"^(\d{8,14})?$", ErrorMessage = "The barcode must have 8 to 14 digits.")]
    public string? BarCode { get; init; }

    [Required, StringLength(30, MinimumLength = 2)]
    public string Category { get; init; } = string.Empty;

    [Range(typeof(decimal), "0.01", "100000000", ErrorMessage = "The selling price must be more than 0.")]
    public decimal RetailSellPrice { get; init; }

    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "The buying price cannot be negative.")]
    public decimal PurchasePrice { get; init; }

    /// <summary>Quantity in stock when the product is created. Ignored by PUT: use a stock count or stock movements.</summary>
    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "The stock cannot be negative.")]
    public decimal StockLevel { get; init; }

    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "The alert threshold cannot be negative.")]
    public decimal MinStockLevel { get; init; }

    public bool IsActive { get; init; } = true;
}

/// <summary>Body of POST /api/products/{id}/stock-count: the quantity found on the shelves.</summary>
public sealed record StockCountRequest
{
    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "The counted quantity cannot be negative.")]
    public decimal Quantity { get; init; }
}

/// <summary>One stock change: a sale line (negative quantity) or a delivery line (positive quantity).</summary>
public sealed record StockMovement
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }

    /// <summary>Units added (positive) or taken out (negative). The stock never goes below 0.</summary>
    [Range(typeof(decimal), "-100000000", "100000000")]
    public decimal Quantity { get; init; }

    /// <summary>For a delivery: the unit cost paid, which becomes the product's buying price. Null otherwise.</summary>
    [Range(typeof(decimal), "0", "100000000")]
    public decimal? PurchasePrice { get; init; }
}

/// <summary>Body of POST /api/products/stock-movements: every line of one sale or one delivery, applied together.</summary>
public sealed record StockMovementsRequest
{
    [Required, MinLength(1), MaxLength(500)]
    public List<StockMovement> Movements { get; init; } = [];
}
