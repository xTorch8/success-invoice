using System.Globalization;

namespace SuccessInvoice.Domain.Constants;

public sealed record CurrencyInfo(
    string Code,
    string Name,
    string Symbol,
    int DecimalPlaces,
    string Locale);

public static class CurrencyCatalog
{
    private static readonly IReadOnlyList<CurrencyInfo> CurrenciesList =
    [
        new("USD", "US Dollar", "$", 2, "en-US"),
        new("IDR", "Indonesian Rupiah", "Rp", 0, "id-ID"),
        new("EUR", "Euro", "€", 2, "de-DE"),
        new("GBP", "British Pound", "£", 2, "en-GB"),
        new("SGD", "Singapore Dollar", "S$", 2, "en-SG"),
        new("MYR", "Malaysian Ringgit", "RM", 2, "ms-MY"),
        new("JPY", "Japanese Yen", "¥", 0, "ja-JP"),
        new("AUD", "Australian Dollar", "A$", 2, "en-AU"),
        new("CAD", "Canadian Dollar", "C$", 2, "en-CA"),
        new("CNY", "Chinese Yuan", "¥", 2, "zh-CN"),
        new("INR", "Indian Rupee", "₹", 2, "en-IN"),
        new("PHP", "Philippine Peso", "₱", 2, "en-PH"),
        new("THB", "Thai Baht", "฿", 2, "th-TH"),
        new("VND", "Vietnamese Dong", "₫", 0, "vi-VN"),
        new("KRW", "South Korean Won", "₩", 0, "ko-KR"),
        new("CHF", "Swiss Franc", "CHF", 2, "de-CH"),
        new("HKD", "Hong Kong Dollar", "HK$", 2, "zh-HK"),
        new("NZD", "New Zealand Dollar", "NZ$", 2, "en-NZ")
    ];

    private static readonly Dictionary<string, CurrencyInfo> ByCode =
        CurrenciesList.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<CurrencyInfo> Supported => CurrenciesList;

    public static string Normalize(string? code, string fallback = "USD")
    {
        if (string.IsNullOrWhiteSpace(code))
            return fallback;
        return code.Trim().ToUpperInvariant();
    }

    public static bool IsSupported(string? code) =>
        !string.IsNullOrWhiteSpace(code) && ByCode.ContainsKey(code.Trim());

    public static CurrencyInfo? GetInfo(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        return ByCode.TryGetValue(code.Trim(), out var info) ? info : null;
    }

    public static int GetDecimalPlaces(string? code) =>
        GetInfo(code)?.DecimalPlaces ?? 2;

    public static decimal RoundAmount(decimal amount, string? currency)
    {
        var decimals = GetDecimalPlaces(currency);
        return Math.Round(amount, decimals, MidpointRounding.AwayFromZero);
    }

    public static string FormatAmount(decimal amount, string? currency)
    {
        var code = Normalize(currency);
        var decimals = GetDecimalPlaces(code);
        var format = decimals == 0 ? "N0" : $"N{decimals}";
        var rounded = RoundAmount(amount, code);
        return $"{code} {rounded.ToString(format, CultureInfo.InvariantCulture)}";
    }
}

