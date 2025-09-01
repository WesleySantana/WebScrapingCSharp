namespace WebScraping.Models;

public sealed class BookDto
{
    public string Title { get; init; } = "";
    public string Category { get; init; } = "";
    public decimal Price { get; init; }
    public int Rating { get; init; } // 1..5
    public bool InStock { get; init; }
    public string DetailUrl { get; init; } = "";
    public string ImageUrl { get; init; } = "";
}
