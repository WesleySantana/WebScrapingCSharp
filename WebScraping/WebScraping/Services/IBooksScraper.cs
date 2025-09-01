using WebScraping.Models;

namespace WebScraping.Services;

public interface IBooksScraper
{    
    Task<IReadOnlyList<BookDto>> ScrapeAsync(ScrapeRequest request, CancellationToken ct);
}
