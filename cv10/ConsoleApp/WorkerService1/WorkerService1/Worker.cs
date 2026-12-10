using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace WebUptimeWorker;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly WebUptimeOptions _options;

    // Štatistiky: URL -> (Úspešné pokusy, Neúspešné pokusy)
    private readonly ConcurrentDictionary<string, (int Success, int Failed)> _stats = new();

    public Worker(
        ILogger<Worker> logger,
        IHttpClientFactory httpClientFactory,
        IOptions<WebUptimeOptions> options)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Monitorovanie webov spustené. Interval: {Interval}s", _options.IntervalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            var tasks = _options.Urls.Select(url => CheckUrlAsync(url, stoppingToken));
            await Task.WhenAll(tasks);

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(_options.IntervalSeconds), stoppingToken);
            }
            catch (TaskCanceledException)
            {
                // Ignorujeme chybu pri stlačení Ctrl+C počas čakania
                break;
            }
        }
    }

    private async Task CheckUrlAsync(string url, CancellationToken stoppingToken)
    {
        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(5);

        try
        {
            var response = await client.GetAsync(url, stoppingToken);
            int statusCode = (int)response.StatusCode;

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("[OK] {Url} -> Stavový kód: {StatusCode}", url, statusCode);
                UpdateStats(url, isSuccess: true);
            }
            else
            {
                _logger.LogWarning("[CHYBA] {Url} -> Stavový kód: {StatusCode}", url, statusCode);
                UpdateStats(url, isSuccess: false);
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError("[NEDOSTUPNÉ] {Url} -> Chyba siete/DNS: {Message}", url, ex.Message);
            UpdateStats(url, isSuccess: false);
        }
        catch (TaskCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            _logger.LogError("[TIMEOUT] {Url} -> Časový limit vypršal.", url);
            UpdateStats(url, isSuccess: false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "[NEZNÁMA CHYBA] {Url}", url);
            UpdateStats(url, isSuccess: false);
        }
    }

    private void UpdateStats(string url, bool isSuccess)
    {
        _stats.AddOrUpdate(
            url,
            _ => isSuccess ? (1, 0) : (0, 1),
            (_, current) => isSuccess ? (current.Success + 1, current.Failed) : (current.Success, current.Failed + 1)
        );
    }

    // Elegantný shutdown po stlačení Ctrl + C
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("=== UKONČOVANIE APLIKÁCIE - ŠTATISTIKA DOSTUPNOSTI ===");
        foreach (var (url, stat) in _stats)
        {
            int total = stat.Success + stat.Failed;
            double rate = total > 0 ? (double)stat.Success / total * 100 : 0;
            _logger.LogInformation("URL: {Url} | Úspešné: {Success} | Zlyhané: {Failed} | Dostupnosť: {Rate:F1}%",
                url, stat.Success, stat.Failed, rate);
        }
        _logger.LogInformation("=====================================================");

        return base.StopAsync(cancellationToken);
    }
}
