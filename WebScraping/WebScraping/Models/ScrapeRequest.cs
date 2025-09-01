namespace WebScraping.Models;

public sealed class ScrapeRequest
{
    public List<string> Categories { get; init; } = [];
    public int? MinRating { get; init; } // 1..5
    public decimal? MaxPrice { get; init; }
    public int? MaxItemsPerCategory { get; init; } // opcional limite
}
