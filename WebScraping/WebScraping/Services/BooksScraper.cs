using AngleSharp;
using System.Globalization;
using WebScraping.Models;

namespace WebScraping.Services;

public sealed class BooksScraper : IBooksScraper
{
    private const string BaseUrl = "https://books.toscrape.com/";

    public async Task<IReadOnlyList<BookDto>> ScrapeAsync(ScrapeRequest request, CancellationToken ct)
    {
        // normalizes categories (Title Case, no extra spaces)
        var targetCats = request.Categories
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var results = new List<BookDto>();

        // limits concurrency (e.g., 2 categories, maximum, in parallel)
        using var semaphore = new SemaphoreSlim(2);
        var tasks = targetCats.Select(async category =>
        {
            await semaphore.WaitAsync(ct);
            try
            {
                var items = await ScrapeCategoryAsync(category, request, ct);
                lock (results) results.AddRange(items);
            }
            finally
            {
                semaphore.Release();
            }
        });

        await Task.WhenAll(tasks);
        return results;
    }

    private async Task<IReadOnlyList<BookDto>> ScrapeCategoryAsync(string category, ScrapeRequest request, CancellationToken ct)
    {
        // Configura o contexto do AngleSharp com o loader padrão para baixar conteúdo web
        var config = Configuration.Default.WithDefaultLoader();

        // Cria um novo contexto de navegação usando a configuração
        using var context = BrowsingContext.New(config);

        // 1) Abre a página inicial e encontra a URL da categoria
        var homeDocument = await context.OpenAsync(BaseUrl, ct);

        // Seleciona todos os links de categoria no menu de navegação
        var categoryLinks = homeDocument.QuerySelectorAll("ul.nav-list li ul li a");

        // Encontra o link específico da categoria desejada (compara texto ignorando maiúsculas/minúsculas)
        var catLink = categoryLinks.FirstOrDefault(a => a.TextContent.Trim().Equals(category, StringComparison.OrdinalIgnoreCase));

        if (catLink is null)
            return []; // categoria inexistente

        // Lista para armazenar os livros coletados
        var collected = new List<BookDto>();

        // Constrói a URL completa da categoria combinando a URL base com o href do link
        var pageUrl = new Uri(new Uri(BaseUrl), catLink.GetAttribute("href")).ToString();

        // Loop através das páginas de resultados
        while (!string.IsNullOrEmpty(pageUrl))
        {
            // Verifica se a operação foi cancelada
            ct.ThrowIfCancellationRequested();

            // Carrega a página da categoria usando o AngleSharp
            var document = await context.OpenAsync(pageUrl, ct);

            // Seleciona todos os elementos de produtos na página
            var productPods = document.QuerySelectorAll("article.product_pod");

            // Itera através de cada produto na página
            foreach (var pod in productPods)
            {
                // Extrai o título do livro do elemento h3 > a
                var titleEl = pod.QuerySelector("h3 a");
                var title = titleEl?.GetAttribute("title")?.Trim() ?? "";

                // Extrai o link para a página de detalhes do livro
                var href = titleEl?.GetAttribute("href") ?? "";
                var detailUrl = new Uri(new Uri(BaseUrl), href).ToString();

                // Extrai e parseia o preço do livro
                var priceText = pod.QuerySelector("p.price_color")?.TextContent.Trim() ?? ""; // "£53.74"
                var price = ParsePrice(priceText);

                // Verifica a disponibilidade do livro
                var availability = pod.QuerySelector("p.instock.availability")?.TextContent ?? "";
                var inStock = availability.Contains("In stock", StringComparison.OrdinalIgnoreCase);

                // Extrai e parseia a avaliação (rating) do livro
                var ratingElement = pod.QuerySelector("p.star-rating");
                var ratingClass = ratingElement?.ClassName ?? "";
                var rating = ParseRating(ratingClass); // "star-rating Three" -> 3

                // Extrai a URL da imagem do livro
                var imageEl = pod.QuerySelector("div.image_container img");
                var imageRel = imageEl?.GetAttribute("src") ?? "";
                var imageUrl = new Uri(new Uri(BaseUrl), imageRel).ToString();

                // Cria um objeto DTO com os dados extraídos
                var dto = new BookDto
                {
                    Title = title,
                    Category = category,
                    Price = price,
                    InStock = inStock,
                    Rating = rating,
                    DetailUrl = detailUrl,
                    ImageUrl = imageUrl
                };

                // Aplica filtros (se especificados no request) e adiciona à lista se passar
                if (ParseFilters(dto, request))
                    collected.Add(dto);

                // Verifica se atingiu o limite máximo de itens por categoria
                if (request.MaxItemsPerCategory is int cap && collected.Count >= cap)
                    break;
            }

            // Verifica novamente o limite após processar todos os itens da página
            if (request.MaxItemsPerCategory is int cap2 && collected.Count >= cap2)
                break;

            // Procura pelo link de próxima página (pagination)
            var next = document.QuerySelector("li.next a");
            if (next is null) break;

            // Constrói a URL completa da próxima página
            pageUrl = new Uri(new Uri(pageUrl), next.GetAttribute("href")).ToString();

            // Aguarda um tempo aleatório para ser "educado" com o servidor
            await Task.Delay(RandomDelay(350, 700), ct);
        }

        // Retorna a lista de livros coletados
        return collected;
    }

    private static bool ParseFilters(BookDto dto, ScrapeRequest req)
    {
        if (req.MinRating is int min && dto.Rating < min) return false;
        if (req.MaxPrice is decimal max && dto.Price > max) return false;
        return true;
    }

    private static decimal ParsePrice(string priceText)
    {
        // "£53.74" -> 53.74 (ignore symbol)
        var cleaned = new string(priceText.Where(ch => char.IsDigit(ch) || ch == '.' || ch == ',').ToArray());
        if (decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var val))
            return val;
        return 0m;
    }

    private static int ParseRating(string classAttr)
    {
        // classes possíveis: One, Two, Three, Four, Five
        if (classAttr.Contains("One")) return 1;
        if (classAttr.Contains("Two")) return 2;
        if (classAttr.Contains("Three")) return 3;
        if (classAttr.Contains("Four")) return 4;
        if (classAttr.Contains("Five")) return 5;
        return 0;
    }

    private static int RandomDelay(int minMs, int maxMs) => Random.Shared.Next(minMs, maxMs + 1);
}
