namespace DayFragrancias.Models;

public class PerfumeSizeViewModel
{
    public const int LowStockThreshold = 3;

    public string Label { get; init; } = string.Empty;

    public decimal Price { get; init; }

    public int Stock { get; init; }

    public bool IsAvailable => Stock > 0;

    public bool IsLowStock => Stock is > 0 and <= LowStockThreshold;

    public string StockState => Stock <= 0 ? "sold-out" : IsLowStock ? "low" : "in-stock";

    public string StockLabel => Stock switch
    {
        <= 0 => "Esgotado",
        1 => "Última unidade",
        <= LowStockThreshold => $"Últimas {Stock} unidades",
        _ => "Em estoque"
    };
}
