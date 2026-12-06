import React, { useCallback, useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { Area, AreaChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { DollarSign, Clock, AlertCircle, TrendingUp, Users, Package, LayoutTemplate, RefreshCw } from "lucide-react";
import { currenciesApi, dashboardApi } from "../../api/endpoints";
import type { CurrencyInfo, DashboardSummary, MonthlyRevenuePoint, TopEntities } from "../../types/api";
import { Badge, Button, Card } from "../../components/ui/Primitives";
import { DEFAULT_CURRENCIES, formatCurrency, formatCurrencyCode } from "../../utils/currency";

export const DashboardPage: React.FC = () => {
	const [summary, setSummary] = useState<DashboardSummary | null>(null);
	const [trend, setTrend] = useState<MonthlyRevenuePoint[]>([]);
	const [top, setTop] = useState<TopEntities | null>(null);
	const [currencies, setCurrencies] = useState<CurrencyInfo[]>(DEFAULT_CURRENCIES);
	const [months, setMonths] = useState(6);
	const [selectedCurrency, setSelectedCurrency] = useState("");
	const [loading, setLoading] = useState(true);
	const [refreshingRates, setRefreshingRates] = useState(false);

	useEffect(() => {
		currenciesApi
			.list()
			.then((list) => {
				if (list.length > 0) setCurrencies(list);
			})
			.catch(() => {});
	}, []);

	const loadDashboard = useCallback(
		async (forceRefreshRates = false) => {
			if (forceRefreshRates) setRefreshingRates(true);
			else setLoading(true);

			const curr = selectedCurrency || undefined;
			try {
				const [s, t, te] = await Promise.all([
					dashboardApi.getSummary({
						...(curr ? { currency: curr } : {}),
						...(forceRefreshRates ? { refreshRates: true } : {}),
					}),
					dashboardApi.getRevenueTrend(months, curr, forceRefreshRates),
					dashboardApi.getTopEntities(curr, forceRefreshRates),
				]);
				setSummary(s);
				setTrend(t);
				setTop(te);
			} finally {
				setLoading(false);
				setRefreshingRates(false);
			}
		},
		[months, selectedCurrency],
	);

	useEffect(() => {
		loadDashboard(false);
	}, [loadDashboard]);

	const currency = summary?.primaryCurrency || "USD";

	const kpis = [
		{
			label: "Paid Revenue",
			value: formatCurrency(summary?.totalRevenuePaid ?? 0, currency),
			sub: `${summary?.paidInvoices ?? 0} paid invoices`,
			icon: DollarSign,
			accent: "bg-[#DBEAFE] text-[#1D4ED8]",
		},
		{
			label: "Outstanding Balance",
			value: formatCurrency(summary?.outstandingBalance ?? 0, currency),
			sub: `${summary?.sentInvoices ?? 0} sent • ${summary?.draftInvoices ?? 0} drafts`,
			icon: Clock,
			accent: "bg-[#EEF6FF] text-[#2563EB]",
		},
		{
			label: "Overdue Amount",
			value: formatCurrency(summary?.overdueAmount ?? 0, currency),
			sub: `${summary?.overdueInvoices ?? 0} overdue invoices`,
			icon: AlertCircle,
			accent: "bg-rose-50 text-rose-600",
		},
		{
			label: "Est. Gross Profit",
			value: formatCurrency(summary?.estimatedGrossProfit ?? 0, currency),
			sub: "Based on product production cost",
			icon: TrendingUp,
			accent: "bg-emerald-50 text-emerald-700",
		},
	];

	return (
		<div className="space-y-6">
			<div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
				<div>
					<h1 className="text-2xl font-extrabold text-[#172554]">Dashboard</h1>
					<p className="text-sm text-slate-600 mt-0.5">Real-time financial insights, revenue trends, and invoice performance.</p>
				</div>
				<div className="flex flex-wrap items-center gap-2">
					<label htmlFor="dashboard-currency" className="text-xs font-semibold text-[#172554] whitespace-nowrap">
						Display Currency
					</label>
					<select
						id="dashboard-currency"
						aria-label="Display Currency"
						value={selectedCurrency}
						onChange={(e) => setSelectedCurrency(e.target.value)}
						className="rounded-xl border border-[#BFDBFE] bg-white px-3 py-2 text-xs font-semibold text-[#172554] focus:outline-none focus:ring-2 focus:ring-[#93C5FD]"
					>
						<option value="">Auto ({currency})</option>
						{currencies.map((c) => (
							<option key={c.code} value={c.code}>
								{c.code} — {c.name}
							</option>
						))}
					</select>
					<Button
						type="button"
						variant="secondary"
						size="sm"
						onClick={() => loadDashboard(true)}
						loading={refreshingRates}
						title="Refresh live exchange rates"
						aria-label="Refresh exchange rates"
					>
						<RefreshCw className="h-3.5 w-3.5" />
					</Button>
				</div>
			</div>

			{/* KPI Cards */}
			<div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">
				{kpis.map((kpi) => {
					const Icon = kpi.icon;
					return (
						<Card key={kpi.label} className="p-5">
							<div className="flex items-start justify-between">
								<div>
									<p className="text-xs font-semibold uppercase tracking-wider text-slate-500">{kpi.label}</p>
									<p className="text-2xl font-extrabold text-[#172554] mt-2">{loading ? "—" : kpi.value}</p>
									<p className="text-xs text-slate-500 mt-1">{kpi.sub}</p>
								</div>
								<div className={`h-10 w-10 rounded-xl flex items-center justify-center ${kpi.accent}`}>
									<Icon className="h-5 w-5" />
								</div>
							</div>
						</Card>
					);
				})}
			</div>

			{/* Secondary Stats Row */}
			<div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
				<Card className="p-4 flex items-center justify-between">
					<div className="flex items-center gap-3">
						<div className="h-10 w-10 rounded-xl bg-[#EEF6FF] text-[#2563EB] flex items-center justify-center">
							<Users className="h-5 w-5" />
						</div>
						<div>
							<p className="text-xs text-slate-500 font-medium">Master Customers</p>
							<p className="text-lg font-extrabold text-[#172554]">{summary?.totalCustomers ?? 0}</p>
						</div>
					</div>
					<Link to="/customers" className="text-xs font-semibold text-[#2563EB] hover:underline">
						Manage →
					</Link>
				</Card>

				<Card className="p-4 flex items-center justify-between">
					<div className="flex items-center gap-3">
						<div className="h-10 w-10 rounded-xl bg-[#EEF6FF] text-[#2563EB] flex items-center justify-center">
							<Package className="h-5 w-5" />
						</div>
						<div>
							<p className="text-xs text-slate-500 font-medium">Master Products</p>
							<p className="text-lg font-extrabold text-[#172554]">{summary?.totalProducts ?? 0}</p>
						</div>
					</div>
					<Link to="/products" className="text-xs font-semibold text-[#2563EB] hover:underline">
						Manage →
					</Link>
				</Card>

				<Card className="p-4 flex items-center justify-between">
					<div className="flex items-center gap-3">
						<div className="h-10 w-10 rounded-xl bg-[#DBEAFE] text-[#172554] flex items-center justify-center">
							<LayoutTemplate className="h-5 w-5" />
						</div>
						<div>
							<p className="text-xs text-slate-500 font-medium">Template Quota (v1.0.0)</p>
							<p className="text-lg font-extrabold text-[#172554]">
								{summary?.templatesUsed ?? 0} / {summary?.maxTemplates ?? 2}
							</p>
						</div>
					</div>
					<Badge variant="blue">Free Plan</Badge>
				</Card>
			</div>

			{/* Revenue Chart */}
			<Card className="p-6">
				<div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 mb-5">
					<div>
						<h2 className="text-base font-bold text-[#172554]">Revenue Trend</h2>
						<p className="text-xs text-slate-500">Monthly billed vs. collected revenue</p>
					</div>
					<div className="inline-flex w-fit rounded-xl bg-[#EEF6FF] p-1 border border-[#DBEAFE]">
						{[6, 12].map((m) => (
							<button
								key={m}
								type="button"
								onClick={() => setMonths(m)}
								className={`px-3 py-1 rounded-lg text-xs font-semibold transition-all cursor-pointer ${
									months === m ? "bg-[#2563EB] text-white shadow-xs" : "text-[#172554] hover:bg-[#DBEAFE]"
								}`}
							>
								{m} Months
							</button>
						))}
					</div>
				</div>

				<div className="h-72 w-full">
					<ResponsiveContainer width="100%" height="100%">
						<AreaChart data={trend} margin={{ top: 8, right: 12, left: 0, bottom: 0 }}>
							<defs>
								<linearGradient id="billedFill" x1="0" y1="0" x2="0" y2="1">
									<stop offset="5%" stopColor="#93C5FD" stopOpacity={0.55} />
									<stop offset="95%" stopColor="#93C5FD" stopOpacity={0.05} />
								</linearGradient>
								<linearGradient id="paidFill" x1="0" y1="0" x2="0" y2="1">
									<stop offset="5%" stopColor="#2563EB" stopOpacity={0.45} />
									<stop offset="95%" stopColor="#2563EB" stopOpacity={0.05} />
								</linearGradient>
							</defs>
							<CartesianGrid strokeDasharray="3 3" stroke="#DBEAFE" />
							<XAxis dataKey="month" tick={{ fontSize: 12, fill: "#475569" }} />
							<YAxis tick={{ fontSize: 12, fill: "#475569" }} tickFormatter={(v) => formatCurrency(Number(v), currency)} width={95} />
							<Tooltip formatter={(value) => formatCurrency(Number(value), currency)} />
							<Area type="monotone" dataKey="billedAmount" name="Billed" stroke="#60A5FA" strokeWidth={2} fill="url(#billedFill)" />
							<Area type="monotone" dataKey="paidAmount" name="Paid" stroke="#2563EB" strokeWidth={2.5} fill="url(#paidFill)" />
						</AreaChart>
					</ResponsiveContainer>
				</div>
			</Card>

			{/* Top Customers & Top Products */}
			<div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
				<Card className="p-5">
					<h2 className="text-base font-bold text-[#172554] mb-3">Top 5 Customers</h2>
					{!top?.topCustomers.length ? (
						<p className="text-xs text-slate-500 py-6 text-center">No invoiced customers yet.</p>
					) : (
						<div className="divide-y divide-[#EEF6FF]">
							{top.topCustomers.map((c) => (
								<div key={c.customerId} className="py-2.5 flex items-center justify-between text-sm">
									<div>
										<p className="font-semibold text-[#172554]">{c.fullName}</p>
										<p className="text-xs text-slate-500">
											{c.customerCode} • {c.invoiceCount} invoices
										</p>
									</div>
									<span className="font-bold text-[#1D4ED8]">{formatCurrency(c.totalBilled, currency)}</span>
								</div>
							))}
						</div>
					)}
				</Card>

				<Card className="p-5">
					<h2 className="text-base font-bold text-[#172554] mb-3">Top 5 Products</h2>
					{!top?.topProducts.length ? (
						<p className="text-xs text-slate-500 py-6 text-center">No invoiced products yet.</p>
					) : (
						<div className="divide-y divide-[#EEF6FF]">
							{top.topProducts.map((p, idx) => (
								<div key={`${p.productCode}-${idx}`} className="py-2.5 flex items-center justify-between text-sm">
									<div>
										<p className="font-semibold text-[#172554]">{p.productName}</p>
										<p className="text-xs text-slate-500">
											{p.productCode} • Qty {p.totalQuantity}
										</p>
									</div>
									<span className="font-bold text-[#1D4ED8]">{formatCurrency(p.totalRevenue, currency)}</span>
								</div>
							))}
						</div>
					)}
				</Card>
			</div>
		</div>
	);
};
