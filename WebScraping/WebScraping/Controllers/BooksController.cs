using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using WebScraping.Models;
using WebScraping.Services;

namespace WebScraping.Controllers;
[Route("api/[controller]")]
[ApiController]
public class BooksController(IBooksScraper scraper, ILogger<BooksController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
       [FromQuery] string categories,
       [FromQuery] int? minRating,
       [FromQuery] decimal? maxPrice,
       [FromQuery] int? maxItemsPerCategory,
       CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(categories))
            return BadRequest("Report 'categories', ex.: Travel,Mystery");

        var req = new ScrapeRequest
        {
            Categories = categories.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
            MinRating = minRating,
            MaxPrice = maxPrice,
            MaxItemsPerCategory = maxItemsPerCategory
        };

        try
        {
            var result = await scraper.ScrapeAsync(req, ct);
            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Scrape canceled by the client.");
            return StatusCode(499, "Canceled by the client.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Scraping failed.");
            return StatusCode(500, "Internal error while performing scraping.");
        }
    }
}
