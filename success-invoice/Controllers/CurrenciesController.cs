using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuccessInvoice.Domain.Constants;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Currencies;
using SuccessInvoice.Services.Interfaces;

namespace SuccessInvoice.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/currencies")]
public sealed class CurrenciesController(IExchangeRateService exchangeRateService) : ControllerBase
{
    [HttpGet]
    public ActionResult<ApiResponse<IReadOnlyList<CurrencyInfoDto>>> GetSupportedCurrencies()
    {
        var list = CurrencyCatalog.Supported
            .Select(c => new CurrencyInfoDto(c.Code, c.Name, c.Symbol, c.DecimalPlaces, c.Locale))
            .ToList();

        return Ok(ApiResponse<IReadOnlyList<CurrencyInfoDto>>.Ok(list, "Supported currencies retrieved."));
    }

    [HttpGet("rates")]
    public async Task<ActionResult<ApiResponse<ExchangeRateSnapshotDto>>> GetRates(
        [FromQuery] string baseCurrency = "USD",
        [FromQuery] bool refresh = false,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await exchangeRateService.GetRatesAsync(baseCurrency, refresh, cancellationToken);

        // Return supported currencies + requested base to keep payload lean and predictable
        var filteredRates = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in CurrencyCatalog.Supported)
        {
            if (snapshot.Rates.TryGetValue(c.Code, out var rate))
            {
                filteredRates[c.Code] = rate;
            }
        }
        filteredRates[snapshot.BaseCurrency] = 1m;

        var dto = new ExchangeRateSnapshotDto(
            snapshot.BaseCurrency,
            filteredRates,
            snapshot.FetchedAtUtc,
            snapshot.Provider,
            snapshot.IsFallback);

        return Ok(ApiResponse<ExchangeRateSnapshotDto>.Ok(dto, "Exchange rates retrieved."));
    }

    [HttpGet("convert")]
    public async Task<ActionResult<ApiResponse<CurrencyConversionDto>>> Convert(
        [FromQuery] string from,
        [FromQuery] string to,
        [FromQuery] decimal amount,
        CancellationToken cancellationToken = default)
    {
        var result = await exchangeRateService.ConvertAsync(amount, from, to, cancellationToken);
        return Ok(ApiResponse<CurrencyConversionDto>.Ok(result, "Currency converted."));
    }
}

