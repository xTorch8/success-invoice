import { httpClient, unwrap } from "./client";
import type {
	AdminOverview,
	AdminUserListItem,
	ApiResponse,
	AuditLogEntry,
	AuthTokenResponse,
	CurrencyConversion,
	CurrencyInfo,
	Customer,
	CustomerFormPayload,
	DashboardSummary,
	ExchangeRateSnapshot,
	InvoiceDetail,
	InvoiceFormPayload,
	InvoiceStatus,
	InvoiceSummary,
	InvoiceTemplate,
	InvoiceTemplateFormPayload,
	MonthlyRevenuePoint,
	NumberingRule,
	PagedQueryParams,
	PagedResult,
	Product,
	ProductFormPayload,
	SystemHealth,
	TemplateListResponse,
	TopEntities,
	UserProfile,
} from "../types/api";

export const authApi = {
	getJobOptions: () => unwrap<string[]>(httpClient.get<ApiResponse<string[]>>("/api/v1/auth/job-options")),
	register: (payload: { fullName: string; jobTitle: string; companyName?: string; email: string; password: string; confirmPassword: string }) =>
		httpClient.post<ApiResponse<{ email: string }>>("/api/v1/auth/register", payload).then((r) => r.data),
	confirmEmail: (userId: string, token: string) =>
		httpClient.post<ApiResponse<{ confirmed: boolean }>>("/api/v1/auth/confirm-email", { userId, token }).then((r) => r.data),
	resendConfirmation: (email: string) =>
		httpClient.post<ApiResponse<{ sent: boolean }>>("/api/v1/auth/resend-confirmation", { email }).then((r) => r.data),
	login: (email: string, password: string) =>
		unwrap<AuthTokenResponse>(httpClient.post<ApiResponse<AuthTokenResponse>>("/api/v1/auth/login", { email, password })),
	refresh: () => unwrap<AuthTokenResponse>(httpClient.post<ApiResponse<AuthTokenResponse>>("/api/v1/auth/refresh", {})),
	logout: () => unwrap<{ logged_out: boolean }>(httpClient.post<ApiResponse<{ logged_out: boolean }>>("/api/v1/auth/logout", {})),
	forgotPassword: (email: string) => httpClient.post<ApiResponse<{ sent: boolean }>>("/api/v1/auth/forgot-password", { email }).then((r) => r.data),
	resetPassword: (payload: { email: string; token: string; newPassword: string; confirmPassword: string }) =>
		httpClient.post<ApiResponse<{ reset: boolean }>>("/api/v1/auth/reset-password", payload).then((r) => r.data),
	me: () => unwrap<UserProfile>(httpClient.get<ApiResponse<UserProfile>>("/api/v1/auth/me")),
	updateMe: (payload: {
		fullName: string;
		jobTitle: string;
		companyName?: string | null;
		companyAddress?: string | null;
		companyPhone?: string | null;
		companyEmail?: string | null;
		companyTaxId?: string | null;
		defaultCurrency?: string | null;
	}) => unwrap<UserProfile>(httpClient.put<ApiResponse<UserProfile>>("/api/v1/auth/me", payload)),
	uploadCompanyLogo: (file: File) => {
		const form = new FormData();
		form.append("file", file);
		return unwrap<UserProfile>(
			httpClient.post<ApiResponse<UserProfile>>("/api/v1/auth/me/logo", form, {
				headers: { "Content-Type": "multipart/form-data" },
			}),
		);
	},
	deleteCompanyLogo: () => unwrap<UserProfile>(httpClient.delete<ApiResponse<UserProfile>>("/api/v1/auth/me/logo")),
	fetchCompanyLogoBlobUrl: async (): Promise<string | null> => {
		try {
			const res = await httpClient.get("/api/v1/auth/me/logo", { responseType: "blob" });
			return URL.createObjectURL(res.data as Blob);
		} catch {
			return null;
		}
	},
};

export const currenciesApi = {
	list: () => unwrap<CurrencyInfo[]>(httpClient.get<ApiResponse<CurrencyInfo[]>>("/api/v1/currencies")),
	getRates: (baseCurrency = "USD", refresh = false) =>
		unwrap<ExchangeRateSnapshot>(
			httpClient.get<ApiResponse<ExchangeRateSnapshot>>("/api/v1/currencies/rates", {
				params: { baseCurrency, ...(refresh ? { refresh: true } : {}) },
			}),
		),
	convert: (from: string, to: string, amount: number) =>
		unwrap<CurrencyConversion>(
			httpClient.get<ApiResponse<CurrencyConversion>>("/api/v1/currencies/convert", {
				params: { from, to, amount },
			}),
		),
};

export const dashboardApi = {
	getSummary: (params?: { fromDate?: string; toDate?: string; currency?: string; refreshRates?: boolean }) =>
		unwrap<DashboardSummary>(httpClient.get<ApiResponse<DashboardSummary>>("/api/v1/dashboard/summary", { params })),
	getRevenueTrend: (months = 6, currency?: string, refreshRates = false) =>
		unwrap<MonthlyRevenuePoint[]>(
			httpClient.get<ApiResponse<MonthlyRevenuePoint[]>>("/api/v1/dashboard/revenue-trend", {
				params: { months, ...(currency ? { currency } : {}), ...(refreshRates ? { refreshRates: true } : {}) },
			}),
		),
	getTopEntities: (currency?: string, refreshRates = false) =>
		unwrap<TopEntities>(
			httpClient.get<ApiResponse<TopEntities>>("/api/v1/dashboard/top-entities", {
				params: { ...(currency ? { currency } : {}), ...(refreshRates ? { refreshRates: true } : {}) },
			}),
		),
};

export const customersApi = {
	list: (params: PagedQueryParams & { hasEmail?: boolean }) =>
		unwrap<PagedResult<Customer>>(httpClient.get<ApiResponse<PagedResult<Customer>>>("/api/v1/customers", { params })),
	getById: (id: string) => unwrap<Customer>(httpClient.get<ApiResponse<Customer>>(`/api/v1/customers/${id}`)),
	create: (payload: CustomerFormPayload) => unwrap<Customer>(httpClient.post<ApiResponse<Customer>>("/api/v1/customers", payload)),
	update: (id: string, payload: CustomerFormPayload) => unwrap<Customer>(httpClient.put<ApiResponse<Customer>>(`/api/v1/customers/${id}`, payload)),
	remove: (id: string) => unwrap<{ id: string }>(httpClient.delete<ApiResponse<{ id: string }>>(`/api/v1/customers/${id}`)),
};

export const productsApi = {
	list: (params: PagedQueryParams & { unitOfMeasurement?: string; minPrice?: number; maxPrice?: number }) =>
		unwrap<PagedResult<Product>>(httpClient.get<ApiResponse<PagedResult<Product>>>("/api/v1/products", { params })),
	getById: (id: string) => unwrap<Product>(httpClient.get<ApiResponse<Product>>(`/api/v1/products/${id}`)),
	create: (payload: ProductFormPayload) => unwrap<Product>(httpClient.post<ApiResponse<Product>>("/api/v1/products", payload)),
	update: (id: string, payload: ProductFormPayload) => unwrap<Product>(httpClient.put<ApiResponse<Product>>(`/api/v1/products/${id}`, payload)),
	remove: (id: string) => unwrap<{ id: string }>(httpClient.delete<ApiResponse<{ id: string }>>(`/api/v1/products/${id}`)),
};

export const templatesApi = {
	list: (params: PagedQueryParams & { pageSizePreset?: string; isDefault?: boolean }) =>
		unwrap<TemplateListResponse>(httpClient.get<ApiResponse<TemplateListResponse>>("/api/v1/templates", { params })),
	getById: (id: string) => unwrap<InvoiceTemplate>(httpClient.get<ApiResponse<InvoiceTemplate>>(`/api/v1/templates/${id}`)),
	create: (payload: InvoiceTemplateFormPayload) =>
		unwrap<InvoiceTemplate>(httpClient.post<ApiResponse<InvoiceTemplate>>("/api/v1/templates", payload)),
	update: (id: string, payload: InvoiceTemplateFormPayload) =>
		unwrap<InvoiceTemplate>(httpClient.put<ApiResponse<InvoiceTemplate>>(`/api/v1/templates/${id}`, payload)),
	remove: (id: string) => unwrap<{ id: string }>(httpClient.delete<ApiResponse<{ id: string }>>(`/api/v1/templates/${id}`)),
	previewNumber: (numbering: NumberingRule, sampleSequence = 1, sampleCustomerCode = "CUST001") =>
		unwrap<{ previewNumber: string; isValid: boolean; validationMessage?: string | null }>(
			httpClient.post("/api/v1/templates/preview-number", {
				numbering,
				sampleSequence,
				sampleCustomerCode,
			}),
		),
	uploadAsset: (templateId: string, file: File, kind: "logo" | "image" = "logo") => {
		const form = new FormData();
		form.append("file", file);
		return unwrap<{ assetId: string; blobPath: string; assetUrl: string }>(
			httpClient.post(`/api/v1/templates/${templateId}/assets?kind=${kind}`, form, {
				headers: { "Content-Type": "multipart/form-data" },
			}),
		);
	},
};

export const invoicesApi = {
	list: (
		params: PagedQueryParams & {
			status?: InvoiceStatus | "";
			customerId?: string;
			templateId?: string;
			issueFrom?: string;
			issueTo?: string;
		},
	) => unwrap<PagedResult<InvoiceSummary>>(httpClient.get<ApiResponse<PagedResult<InvoiceSummary>>>("/api/v1/invoices", { params })),
	getById: (id: string) => unwrap<InvoiceDetail>(httpClient.get<ApiResponse<InvoiceDetail>>(`/api/v1/invoices/${id}`)),
	create: (payload: InvoiceFormPayload) => unwrap<InvoiceDetail>(httpClient.post<ApiResponse<InvoiceDetail>>("/api/v1/invoices", payload)),
	update: (id: string, payload: InvoiceFormPayload) =>
		unwrap<InvoiceDetail>(httpClient.put<ApiResponse<InvoiceDetail>>(`/api/v1/invoices/${id}`, payload)),
	updateStatus: (id: string, status: InvoiceStatus, paidAmount?: number) =>
		unwrap<InvoiceDetail>(httpClient.patch<ApiResponse<InvoiceDetail>>(`/api/v1/invoices/${id}/status`, { status, paidAmount })),
	remove: (id: string) => unwrap<{ id: string }>(httpClient.delete<ApiResponse<{ id: string }>>(`/api/v1/invoices/${id}`)),
	downloadPdf: async (id: string, invoiceNumber: string) => {
		const response = await httpClient.get(`/api/v1/invoices/${id}/pdf`, { responseType: "blob" });
		const blobUrl = URL.createObjectURL(new Blob([response.data], { type: "application/pdf" }));
		const link = document.createElement("a");
		link.href = blobUrl;
		link.download = `Invoice_${invoiceNumber}.pdf`;
		document.body.appendChild(link);
		link.click();
		link.remove();
		URL.revokeObjectURL(blobUrl);
	},
};

export const adminApi = {
	getOverview: () => unwrap<AdminOverview>(httpClient.get<ApiResponse<AdminOverview>>("/api/v1/admin/overview")),
	listUsers: (params: PagedQueryParams & { isActive?: boolean; emailConfirmed?: boolean; role?: string }) =>
		unwrap<PagedResult<AdminUserListItem>>(httpClient.get<ApiResponse<PagedResult<AdminUserListItem>>>("/api/v1/admin/users", { params })),
	updateUserStatus: (id: string, isActive: boolean, reason?: string) =>
		unwrap(httpClient.patch(`/api/v1/admin/users/${id}/status`, { isActive, reason })),
	updateUserQuota: (id: string, templateLimitOverride: number | null, monthlyInvoiceLimitOverride: number | null) =>
		unwrap(httpClient.patch(`/api/v1/admin/users/${id}/quota`, { templateLimitOverride, monthlyInvoiceLimitOverride })),
	listAuditLogs: (params: PagedQueryParams & { action?: string; entityType?: string }) =>
		unwrap<PagedResult<AuditLogEntry>>(httpClient.get<ApiResponse<PagedResult<AuditLogEntry>>>("/api/v1/admin/audit-logs", { params })),
	getSystemHealth: () => unwrap<SystemHealth>(httpClient.get<ApiResponse<SystemHealth>>("/api/v1/admin/system-health")),
};
