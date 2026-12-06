import type { CurrencyInfo, ExchangeRateSnapshot } from "../types/api";

export const ZERO_DECIMAL_CURRENCIES = new Set(["IDR", "JPY", "KRW", "VND"]);

export const DEFAULT_CURRENCIES: CurrencyInfo[] = [
	{ code: "USD", name: "US Dollar", symbol: "$", decimalPlaces: 2, locale: "en-US" },
	{ code: "IDR", name: "Indonesian Rupiah", symbol: "Rp", decimalPlaces: 0, locale: "id-ID" },
	{ code: "EUR", name: "Euro", symbol: "€", decimalPlaces: 2, locale: "de-DE" },
	{ code: "GBP", name: "British Pound", symbol: "£", decimalPlaces: 2, locale: "en-GB" },
	{ code: "SGD", name: "Singapore Dollar", symbol: "S$", decimalPlaces: 2, locale: "en-SG" },
	{ code: "MYR", name: "Malaysian Ringgit", symbol: "RM", decimalPlaces: 2, locale: "ms-MY" },
	{ code: "JPY", name: "Japanese Yen", symbol: "¥", decimalPlaces: 0, locale: "ja-JP" },
	{ code: "AUD", name: "Australian Dollar", symbol: "A$", decimalPlaces: 2, locale: "en-AU" },
	{ code: "CAD", name: "Canadian Dollar", symbol: "C$", decimalPlaces: 2, locale: "en-CA" },
	{ code: "CNY", name: "Chinese Yuan", symbol: "¥", decimalPlaces: 2, locale: "zh-CN" },
	{ code: "INR", name: "Indian Rupee", symbol: "₹", decimalPlaces: 2, locale: "en-IN" },
	{ code: "PHP", name: "Philippine Peso", symbol: "₱", decimalPlaces: 2, locale: "en-PH" },
	{ code: "THB", name: "Thai Baht", symbol: "฿", decimalPlaces: 2, locale: "th-TH" },
	{ code: "VND", name: "Vietnamese Dong", symbol: "₫", decimalPlaces: 0, locale: "vi-VN" },
	{ code: "KRW", name: "South Korean Won", symbol: "₩", decimalPlaces: 0, locale: "ko-KR" },
	{ code: "CHF", name: "Swiss Franc", symbol: "CHF", decimalPlaces: 2, locale: "de-CH" },
	{ code: "HKD", name: "Hong Kong Dollar", symbol: "HK$", decimalPlaces: 2, locale: "zh-HK" },
	{ code: "NZD", name: "New Zealand Dollar", symbol: "NZ$", decimalPlaces: 2, locale: "en-NZ" },
];

export const normalizeCurrency = (currency?: string | null, fallback = "USD"): string => {
	if (!currency || !currency.trim()) return fallback;
	return currency.trim().toUpperCase();
};

export const getCurrencyDecimals = (currency?: string | null): number => {
	const code = normalizeCurrency(currency);
	return ZERO_DECIMAL_CURRENCIES.has(code) ? 0 : 2;
};

export const roundForCurrency = (amount: number, currency?: string | null): number => {
	const decimals = getCurrencyDecimals(currency);
	const factor = Math.pow(10, decimals);
	return Math.round((amount + Number.EPSILON) * factor) / factor;
};

/**
 * Formats an amount in `CODE 1,234.56` or `IDR 18,000` style (matches PDF generator 1:1).
 */
export const formatCurrencyCode = (amount: number, currency = "USD"): string => {
	const code = normalizeCurrency(currency);
	const decimals = getCurrencyDecimals(code);
	const rounded = roundForCurrency(Number.isFinite(amount) ? amount : 0, code);
	return `${code} ${rounded.toLocaleString("en-US", {
		minimumFractionDigits: decimals,
		maximumFractionDigits: decimals,
	})}`;
};

/**
 * Formats an amount using Intl currency symbol formatting for dashboard KPIs & charts.
 */
export const formatCurrency = (amount: number, currency = "USD"): string => {
	const code = normalizeCurrency(currency);
	const decimals = getCurrencyDecimals(code);
	const safeAmount = Number.isFinite(amount) ? amount : 0;
	try {
		return new Intl.NumberFormat(code === "IDR" ? "id-ID" : "en-US", {
			style: "currency",
			currency: code,
			minimumFractionDigits: decimals,
			maximumFractionDigits: decimals,
		}).format(safeAmount);
	} catch {
		return formatCurrencyCode(safeAmount, code);
	}
};

/**
 * Computes the cross-currency exchange rate from `fromCurrency` to `toCurrency` using a live snapshot.
 */
export const getExchangeRate = (fromCurrency: string, toCurrency: string, snapshot?: ExchangeRateSnapshot | null): number | null => {
	const from = normalizeCurrency(fromCurrency);
	const to = normalizeCurrency(toCurrency);
	if (from === to) return 1;
	if (!snapshot?.rates) return null;

	const base = normalizeCurrency(snapshot.baseCurrency);
	const fromRate = from === base ? 1 : snapshot.rates[from];
	const toRate = to === base ? 1 : snapshot.rates[to];

	if (!fromRate || !toRate || fromRate <= 0) return null;
	return toRate / fromRate;
};

/**
 * Converts `amount` from `fromCurrency` to `toCurrency` using a live snapshot.
 */
export const convertCurrency = (
	amount: number,
	fromCurrency: string,
	toCurrency: string,
	snapshot?: ExchangeRateSnapshot | null,
): { converted: number; rate: number } => {
	const from = normalizeCurrency(fromCurrency);
	const to = normalizeCurrency(toCurrency);
	if (from === to) {
		return { converted: roundForCurrency(amount, to), rate: 1 };
	}

	const rate = getExchangeRate(from, to, snapshot);
	if (!rate) {
		return { converted: roundForCurrency(amount, to), rate: 1 };
	}

	return {
		converted: roundForCurrency(amount * rate, to),
		rate: Number(rate.toFixed(6)),
	};
};
