import { describe, expect, it } from "vitest";
import { convertCurrency, formatCurrency, formatCurrencyCode, getCurrencyDecimals, getExchangeRate } from "../utils/currency";
import type { ExchangeRateSnapshot } from "../types/api";

const mockSnapshot: ExchangeRateSnapshot = {
	baseCurrency: "USD",
	rates: {
		USD: 1,
		IDR: 16000,
		EUR: 0.9,
		JPY: 150,
	},
	fetchedAtUtc: "2026-12-06T05:00:00Z",
	provider: "open.er-api.com",
	isFallback: false,
};

describe("Dynamic Multi-Currency utilities", () => {
	it("respects currency minor unit decimals", () => {
		expect(getCurrencyDecimals("USD")).toBe(2);
		expect(getCurrencyDecimals("IDR")).toBe(0);
		expect(getCurrencyDecimals("JPY")).toBe(0);
		expect(getCurrencyDecimals("EUR")).toBe(2);
	});

	it("formats currency codes matching PDF style", () => {
		expect(formatCurrencyCode(18000, "IDR")).toBe("IDR 18,000");
		expect(formatCurrencyCode(5, "USD")).toBe("USD 5.00");
		expect(formatCurrency(6.13, "USD")).toContain("6.13");
	});

	it("converts Product A (USD) into IDR invoice currency accurately", () => {
		const { converted, rate } = convertCurrency(10, "USD", "IDR", mockSnapshot);
		expect(rate).toBe(16000);
		expect(converted).toBe(160000);
	});

	it("keeps Product B (IDR) unchanged in IDR invoice currency", () => {
		const { converted, rate } = convertCurrency(50000, "IDR", "IDR", mockSnapshot);
		expect(rate).toBe(1);
		expect(converted).toBe(50000);
	});

	it("converts Invoice #1 (IDR 18,000) to USD and adds Invoice #2 (USD 5)", () => {
		const inv1Usd = convertCurrency(18000, "IDR", "USD", mockSnapshot).converted;
		expect(inv1Usd).toBe(1.13);
		expect(Number((inv1Usd + 5).toFixed(2))).toBe(6.13);
	});

	it("computes cross-currency rate via USD base (EUR -> IDR)", () => {
		const rate = getExchangeRate("EUR", "IDR", mockSnapshot);
		expect(rate).toBeCloseTo(16000 / 0.9, 4);
	});
});
