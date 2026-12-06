using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SuccessInvoice.Configuration;
using SuccessInvoice.Domain.Constants;
using SuccessInvoice.DTOs.Currencies;

namespace SuccessInvoice.Services.Interfaces;

public sealed record ExchangeRateSnapshot(
    string BaseCurrency,
    IReadOnlyDictionary<string, decimal> Rates,
    DateTime FetchedAtUtc,
    string Provider,
    bool IsFallback);

public interface IExchangeRateService
{
    Task<ExchangeRateSnapshot> GetRatesAsync(
        string baseCurrency = "USD",
        bool forceRefresh = false,
        CancellationToken cancellationToken = default);

    decimal GetRate(string fromCurrency, string toCurrency, ExchangeRateSnapshot snapshot);

    decimal ConvertUsingSnapshot(
        decimal amount,
        string fromCurrency,
        string toCurrency,
        ExchangeRateSnapshot snapshot,
        bool roundToTargetDecimals = true);

    Task<CurrencyConversionDto> ConvertAsync(
        decimal amount,
        string fromCurrency,
        string toCurrency,
        CancellationToken cancellationToken = default);
}

public sealed class ExchangeRateService(
    HttpClient httpClient,
    IMemoryCache cache,
    IOptions<ExchangeRateSettings> options,
    ILogger<ExchangeRateService> logger) : IExchangeRateService
{
    private const string UsdRatesCacheKey = "fx_rates_usd_v1";

    private readonly ExchangeRateSettings _settings = options.Value;
    private static readonly object FallbackLock = new();
    private static ExchangeRateSnapshot? _lastKnownGoodUsd;

    // Static baseline fallback (units per 1 USD) used only if external FX provider is unreachable and no cached rate exists.
    private static readonly IReadOnlyDictionary<string, decimal> BaselineRatesPerUsd =
        new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["USD"] = 1m,
            ["IDR"] = 16000m,
            ["EUR"] = 0.92m,
            ["GBP"] = 0.79m,
            ["SGD"] = 1.34m,
            ["MYR"] = 4.45m,
            ["JPY"] = 152m,
            ["AUD"] = 1.54m,
            ["CAD"] = 1.39m,
            ["CNY"] = 7.24m,
            ["INR"] = 84.5m,
            ["PHP"] = 58.5m,
            ["THB"] = 34.5m,
            ["VND"] = 25400m,
            ["KRW"] = 1390m,
            ["CHF"] = 0.88m,
            ["HKD"] = 7.78m,
            ["NZD"] = 1.68m
        };

    public async Task<ExchangeRateSnapshot> GetRatesAsync(
        string baseCurrency = "USD",
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        var normalizedBase = CurrencyCatalog.Normalize(baseCurrency);
        var usdSnapshot = await GetUsdSnapshotAsync(forceRefresh, cancellationToken);

        if (string.Equals(normalizedBase, "USD", StringComparison.OrdinalIgnoreCase))
            return usdSnapshot;

        return RebaseSnapshot(usdSnapshot, normalizedBase);
    }

    public decimal GetRate(string fromCurrency, string toCurrency, ExchangeRateSnapshot snapshot)
    {
        var from = CurrencyCatalog.Normalize(fromCurrency);
        var to = CurrencyCatalog.Normalize(toCurrency);

        if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
            return 1m;

        if (!TryGetRateRelativeToBase(snapshot, from, out var fromRate) ||
            !TryGetRateRelativeToBase(snapshot, to, out var toRate) ||
            fromRate <= 0m)
        {
            return 1m;
        }

        return toRate / fromRate;
    }

    public decimal ConvertUsingSnapshot(
        decimal amount,
        string fromCurrency,
        string toCurrency,
        ExchangeRateSnapshot snapshot,
        bool roundToTargetDecimals = true)
    {
        var from = CurrencyCatalog.Normalize(fromCurrency);
        var to = CurrencyCatalog.Normalize(toCurrency);

        if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
            return roundToTargetDecimals ? CurrencyCatalog.RoundAmount(amount, to) : amount;

        var rate = GetRate(from, to, snapshot);
        var converted = amount * rate;

        return roundToTargetDecimals ? CurrencyCatalog.RoundAmount(converted, to) : converted;
    }

    public async Task<CurrencyConversionDto> ConvertAsync(
        decimal amount,
        string fromCurrency,
        string toCurrency,
        CancellationToken cancellationToken = default)
    {
        var from = CurrencyCatalog.Normalize(fromCurrency);
        var to = CurrencyCatalog.Normalize(toCurrency);
        var snapshot = await GetRatesAsync("USD", forceRefresh: false, cancellationToken);
        var rate = GetRate(from, to, snapshot);
        var converted = ConvertUsingSnapshot(amount, from, to, snapshot, roundToTargetDecimals: true);

        return new CurrencyConversionDto(
            from,
            to,
            amount,
            converted,
            Math.Round(rate, 6, MidpointRounding.AwayFromZero),
            snapshot.FetchedAtUtc,
            snapshot.IsFallback);
    }

    private async Task<ExchangeRateSnapshot> GetUsdSnapshotAsync(bool forceRefresh, CancellationToken cancellationToken)
    {
        if (!forceRefresh && cache.TryGetValue<ExchangeRateSnapshot>(UsdRatesCacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        var fetched = await TryFetchLiveUsdRatesAsync(cancellationToken);
        if (fetched is not null)
        {
            var ttl = TimeSpan.FromMinutes(Math.Clamp(_settings.CacheDurationMinutes, 1, 1440));
            cache.Set(UsdRatesCacheKey, fetched, ttl);
            lock (FallbackLock)
            {
                _lastKnownGoodUsd = fetched;
            }
            return fetched;
        }

        lock (FallbackLock)
        {
            if (_lastKnownGoodUsd is not null)
            {
                logger.LogWarning("Live FX provider unavailable; serving last-known-good rates from {FetchedAtUtc}.", _lastKnownGoodUsd.FetchedAtUtc);
                return _lastKnownGoodUsd with { IsFallback = true };
            }
        }

        logger.LogWarning("Live FX provider unavailable and no cached rates exist; serving baseline fallback rates.");
        return new ExchangeRateSnapshot(
            "USD",
            BaselineRatesPerUsd,
            DateTime.UtcNow,
            "baseline-fallback",
            IsFallback: true);
    }

    private async Task<ExchangeRateSnapshot?> TryFetchLiveUsdRatesAsync(CancellationToken cancellationToken)
    {
        var templateUrl = string.IsNullOrWhiteSpace(_settings.ProviderUrl)
            ? "https://open.er-api.com/v6/latest/{base}"
            : _settings.ProviderUrl.Trim();

        var url = templateUrl
            .Replace("{base}", "USD", StringComparison.OrdinalIgnoreCase)
            .Replace("{apiKey}", _settings.ApiKey ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_settings.TimeoutSeconds, 2, 30)));

            using var response = await httpClient.GetAsync(url, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("FX provider {Url} returned HTTP {StatusCode}.", url, (int)response.StatusCode);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cts.Token);

            JsonElement ratesElement;
            if (!doc.RootElement.TryGetProperty("rates", out ratesElement) &&
                !doc.RootElement.TryGetProperty("conversion_rates", out ratesElement))
            {
                logger.LogWarning("FX provider {Url} response did not contain 'rates' or 'conversion_rates'.", url);
                return null;
            }

            var rates = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["USD"] = 1m
            };

            foreach (var prop in ratesElement.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetDecimal(out var val) && val > 0m)
                {
                    rates[prop.Name.ToUpperInvariant()] = val;
                }
            }

            if (rates.Count <= 1)
            {
                logger.LogWarning("FX provider {Url} returned an empty rates dictionary.", url);
                return null;
            }

            var providerHost = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : "live-fx";
            return new ExchangeRateSnapshot(
                "USD",
                rates,
                DateTime.UtcNow,
                providerHost,
                IsFallback: false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Failed to fetch live exchange rates from {Url}.", url);
            return null;
        }
    }

    private static ExchangeRateSnapshot RebaseSnapshot(ExchangeRateSnapshot usdSnapshot, string newBase)
    {
        if (!usdSnapshot.Rates.TryGetValue(newBase, out var baseRate) || baseRate <= 0m)
            return usdSnapshot;

        var rebased = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in usdSnapshot.Rates)
        {
            rebased[kv.Key] = Math.Round(kv.Value / baseRate, 8, MidpointRounding.AwayFromZero);
        }
        rebased[newBase] = 1m;

        return usdSnapshot with
        {
            BaseCurrency = newBase,
            Rates = rebased
        };
    }

    private static bool TryGetRateRelativeToBase(ExchangeRateSnapshot snapshot, string currency, out decimal rate)
    {
        if (string.Equals(currency, snapshot.BaseCurrency, StringComparison.OrdinalIgnoreCase))
        {
            rate = 1m;
            return true;
        }
        return snapshot.Rates.TryGetValue(currency, out rate);
    }
}

