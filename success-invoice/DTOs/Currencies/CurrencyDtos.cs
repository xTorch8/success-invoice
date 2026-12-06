namespace SuccessInvoice.DTOs.Currencies;

public sealed record CurrencyInfoDto(
    string Code,
    string Name,
    string Symbol,
    int DecimalPlaces,
    string Locale);

public sealed record ExchangeRateSnapshotDto(
    string BaseCurrency,
    IReadOnlyDictionary<string, decimal> Rates,
    DateTime FetchedAtUtc,
    string Provider,
    bool IsFallback);

public sealed record CurrencyConversionDto(
    string FromCurrency,
    string ToCurrency,
    decimal OriginalAmount,
    decimal ConvertedAmount,
    decimal ExchangeRate,
    DateTime RatesFetchedAtUtc,
    bool IsFallback);

