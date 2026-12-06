export interface ApiError {
	code: string;
	details?: Record<string, string[]> | Record<string, unknown> | string | null;
	trace_id?: string | null;
}

export interface ApiResponse<T> {
	is_success: boolean;
	status_code: number;
	payload: T;
	error: ApiError | null;
	message: string;
}

export interface PagedResult<T> {
	items: T[];
	page_number: number;
	page_size: number;
	total_count: number;
	total_pages: number;
	has_previous: boolean;
	has_next: boolean;
	sort_by?: string | null;
	sort_direction: "asc" | "desc";
}

export type SortDirection = "asc" | "desc";

export interface PagedQueryParams {
	pageNumber?: number;
	pageSize?: number;
	search?: string;
	sortBy?: string;
	sortDirection?: SortDirection;
}

export interface QuotaUsage {
	planCode: string;
	planName: string;
	templatesUsed: number;
	maxTemplates: number;
	monthlyInvoicesUsed: number;
	maxMonthlyInvoices: number | null;
}

export interface UserProfile {
	id: string;
	fullName: string;
	jobTitle: string;
	companyName?: string | null;
	companyAddress?: string | null;
	companyPhone?: string | null;
	companyEmail?: string | null;
	companyTaxId?: string | null;
	companyLogoUrl?: string | null;
	defaultCurrency?: string;
	email: string;
	emailConfirmed: boolean;
	isActive: boolean;
	roles: string[];
	quota: QuotaUsage;
	lastLoginAt?: string | null;
	createdAt: string;
}

export interface AuthTokenResponse {
	accessToken: string;
	accessTokenExpiresAt: string;
	user: UserProfile;
}

export interface Customer {
	id: string;
	customerCode: string;
	fullName: string;
	email?: string | null;
	phoneNumber?: string | null;
	address?: string | null;
	taxId?: string | null;
	otherInformation: Record<string, string>;
	isActive: boolean;
	createdAt: string;
	updatedAt: string;
}

export interface CustomerFormPayload {
	customerCode: string;
	fullName: string;
	email?: string | null;
	phoneNumber?: string | null;
	address?: string | null;
	taxId?: string | null;
	otherInformation: Record<string, string>;
}

export interface Product {
	id: string;
	productCode: string;
	name: string;
	description?: string | null;
	unitOfMeasurement: string;
	productionCost?: number | null;
	basePrice: number;
	defaultTaxRate?: number | null;
	currency: string;
	otherInformation: Record<string, string>;
	isActive: boolean;
	createdAt: string;
	updatedAt: string;
}

export interface ProductFormPayload {
	productCode: string;
	name: string;
	description?: string | null;
	unitOfMeasurement: string;
	productionCost?: number | null;
	basePrice: number;
	defaultTaxRate?: number | null;
	currency?: string;
	otherInformation: Record<string, string>;
}

export type PageSizePreset = "A4" | "A5" | "A6" | "Letter" | "HalfLetter" | "Thermal80mm" | "Thermal58mm" | "Custom";

export type PageOrientation = "Portrait" | "Landscape";
export type SequenceResetFrequency = "Never" | "Yearly" | "Monthly" | "Daily";
export type InvoiceStatus = "Draft" | "Sent" | "Paid" | "Overdue" | "Cancelled";

export interface PageMargins {
	top: number;
	right: number;
	bottom: number;
	left: number;
}

export type CanvasElementType =
	| "shape_rect"
	| "shape_circle"
	| "shape_triangle"
	| "shape_diamond"
	| "shape_pentagon"
	| "shape_hexagon"
	| "shape_star"
	| "shape_parallelogram"
	| "shape_arrow_right"
	| "shape_badge_pill"
	| "shape_callout"
	| "shape_line"
	| "image"
	| "custom_table"
	| "logo"
	| "company_info"
	| "invoice_meta"
	| "customer_info"
	| "line_items_table"
	| "totals_summary"
	| "custom_fields"
	| "payment_info"
	| "notes_terms"
	| "signature"
	| "custom_text"
	| "dynamic_field"
	| "divider";

export type ProductTableColumnKey = "rowNumber" | "code" | "name" | "description" | "uom" | "qty" | "unitPrice" | "discount" | "taxRate" | "total";

export interface ProductTableColumnConfig {
	key: ProductTableColumnKey;
	label: string;
	widthWeight: number;
	align: "left" | "center" | "right";
}

export type TableLayoutVariant = "striped" | "grid" | "minimal" | "boxed" | "compact";

export interface CanvasElementStyle {
	backgroundColor?: string;
	borderColor?: string;
	borderWidthPt?: number;
	borderStyle?: "solid" | "dashed" | "dotted";
	borderRadiusMm?: number;
	paddingMm?: number;
	opacity?: number;
	shadow?: boolean;
	textAlign?: "left" | "center" | "right";
	fontFamily?: string;
	fontSizePt?: number;
	fontWeight?: "normal" | "semibold" | "bold";
	fontStyle?: "normal" | "italic";
	textDecoration?: "none" | "underline";
	fontColor?: string;
	headerBgColor?: string;
	headerTextColor?: string;
	zebraBgColor?: string;
}

export interface CanvasElement {
	id: string;
	type: CanvasElementType;
	label: string;
	xMm: number;
	yMm: number;
	widthMm: number;
	heightMm: number;
	rotationDeg?: number;
	zIndex: number;
	visible: boolean;
	locked?: boolean;
	flowMode: "fixed" | "auto_grow" | "flow_below_table";
	style: CanvasElementStyle;
	props: Record<string, unknown>;
}

export interface TemplateLayoutSchema {
	version: string;
	canvasBackgroundColor?: string;
	canvasBackgroundType?: "solid" | "gradient";
	canvasGradientEndColor?: string;
	canvasGradientAngle?: number;
	canvasBorderColor?: string;
	canvasBorderWidthPt?: number;
	theme: {
		primaryColor: string;
		accentColor: string;
		surfaceColor: string;
		fontFamily: string;
		baseFontSizePt: number;
	};
	gridSnapMm: number;
	elements: CanvasElement[];
}

export interface NumberingRule {
	pattern: string;
	sequenceStart: number;
	sequenceStep: number;
	resetFrequency: SequenceResetFrequency;
	allowManualOverride: boolean;
}

export interface FinancialRule {
	currency: string;
	defaultDueDays: number;
	enableTax: boolean;
	defaultTaxRate: number;
	taxMode: "exclusive" | "inclusive";
	allowItemDiscount: boolean;
	allowInvoiceDiscount: boolean;
}

export interface ValidationRule {
	requireCustomerEmail: boolean;
	requireCustomerAddress: boolean;
	requireNotes: boolean;
	requireTerms: boolean;
}

export interface CustomFieldDefinition {
	key: string;
	label: string;
	type: "text" | "number" | "date" | "select";
	required: boolean;
	defaultValue?: string | null;
	options?: string[] | null;
}

export interface TemplateRules {
	numbering: NumberingRule;
	financials: FinancialRule;
	validation: ValidationRule;
	customFields: CustomFieldDefinition[];
	defaults: {
		notes?: string | null;
		terms?: string | null;
		paymentInstructions?: string | null;
	};
}

export interface InvoiceTemplate {
	id: string;
	name: string;
	description?: string | null;
	isDefault: boolean;
	pageSizePreset: PageSizePreset;
	pageWidthMm: number;
	pageHeightMm: number;
	orientation: PageOrientation;
	margins: PageMargins;
	logoAssetUrl?: string | null;
	layoutSchema: TemplateLayoutSchema;
	rules: TemplateRules;
	nextSequenceNumber: number;
	isActive: boolean;
	createdAt: string;
	updatedAt: string;
}

export interface InvoiceTemplateFormPayload {
	name: string;
	description?: string | null;
	isDefault: boolean;
	pageSizePreset: PageSizePreset;
	pageWidthMm?: number;
	pageHeightMm?: number;
	orientation: PageOrientation;
	margins: PageMargins;
	layoutSchema: TemplateLayoutSchema;
	rules: TemplateRules;
}

export interface TemplateListResponse {
	templates: PagedResult<InvoiceTemplate>;
	templatesUsed: number;
	maxTemplates: number;
}

export interface CurrencyInfo {
	code: string;
	name: string;
	symbol: string;
	decimalPlaces: number;
	locale: string;
}

export interface ExchangeRateSnapshot {
	baseCurrency: string;
	rates: Record<string, number>;
	fetchedAtUtc: string;
	provider: string;
	isFallback: boolean;
}

export interface CurrencyConversion {
	fromCurrency: string;
	toCurrency: string;
	originalAmount: number;
	convertedAmount: number;
	exchangeRate: number;
	ratesFetchedAtUtc: string;
	isFallback: boolean;
}

export interface InvoiceItemPayload {
	productId?: string | null;
	productCode: string;
	productName: string;
	description?: string | null;
	unitOfMeasurement: string;
	quantity: number;
	unitPrice: number;
	discountAmount: number;
	taxRate: number;
	sourceCurrency?: string | null;
	sourceUnitPrice?: number | null;
	exchangeRateApplied?: number | null;
}

export interface InvoiceFormPayload {
	templateId: string;
	customerId: string;
	manualInvoiceNumber?: string | null;
	issueDate: string;
	dueDate?: string | null;
	currency?: string | null;
	discountAmount: number;
	notes?: string | null;
	terms?: string | null;
	customFields: Record<string, string>;
	items: InvoiceItemPayload[];
}

export interface InvoiceSummary {
	id: string;
	templateId: string;
	templateName: string;
	customerId: string;
	customerCode: string;
	customerName: string;
	invoiceNumber: string;
	status: InvoiceStatus;
	issueDate: string;
	dueDate: string;
	currency: string;
	exchangeRateTimestampUtc?: string | null;
	subtotal: number;
	discountAmount: number;
	taxAmount: number;
	totalAmount: number;
	paidAmount: number;
	paidAt?: string | null;
	isActive: boolean;
	createdAt: string;
	updatedAt: string;
}

export interface InvoiceItemDetail extends InvoiceItemPayload {
	id: string;
	sortOrder: number;
	productionCostSnapshot?: number | null;
	lineTotal: number;
}

export interface InvoiceDetail {
	id: string;
	templateId: string;
	templateName: string;
	customerId: string;
	invoiceNumber: string;
	status: InvoiceStatus;
	issueDate: string;
	dueDate: string;
	currency: string;
	exchangeRateTimestampUtc?: string | null;
	subtotal: number;
	discountAmount: number;
	taxAmount: number;
	totalAmount: number;
	paidAmount: number;
	paidAt?: string | null;
	notes?: string | null;
	terms?: string | null;
	customFields: Record<string, string>;
	customerSnapshot: Record<string, unknown>;
	templateSnapshot: Record<string, unknown>;
	items: InvoiceItemDetail[];
	hasCachedPdf: boolean;
	pdfRevision: number;
	isActive: boolean;
	createdAt: string;
	updatedAt: string;
}

export interface CurrencyBreakdown {
	currency: string;
	invoiceCount: number;
	nativeTotalBilled: number;
	convertedTotalBilled: number;
}

export interface DashboardSummary {
	totalRevenuePaid: number;
	totalBilled: number;
	outstandingBalance: number;
	overdueAmount: number;
	estimatedGrossProfit: number;
	totalInvoices: number;
	draftInvoices: number;
	sentInvoices: number;
	paidInvoices: number;
	overdueInvoices: number;
	cancelledInvoices: number;
	totalCustomers: number;
	totalProducts: number;
	templatesUsed: number;
	maxTemplates: number;
	primaryCurrency: string;
	exchangeRatesUpdatedAtUtc?: string | null;
	usedFallbackRates?: boolean;
	currencyBreakdown?: CurrencyBreakdown[] | null;
}

export interface MonthlyRevenuePoint {
	month: string;
	billedAmount: number;
	paidAmount: number;
	invoiceCount: number;
}

export interface TopEntities {
	topCustomers: Array<{
		customerId: string;
		customerCode: string;
		fullName: string;
		totalBilled: number;
		invoiceCount: number;
	}>;
	topProducts: Array<{
		productId?: string | null;
		productCode: string;
		productName: string;
		totalQuantity: number;
		totalRevenue: number;
	}>;
}

export interface AdminOverview {
	totalUsers: number;
	activeUsers: number;
	inactiveUsers: number;
	unconfirmedUsers: number;
	totalCustomers: number;
	totalProducts: number;
	totalTemplates: number;
	totalInvoices: number;
	platformTotalBilled: number;
	auditEventsLast24Hours: number;
	storageProvider: string;
	environmentName: string;
}

export interface AdminUserListItem {
	id: string;
	fullName: string;
	email: string;
	jobTitle: string;
	companyName?: string | null;
	isActive: boolean;
	emailConfirmed: boolean;
	roles: string[];
	planCode: string;
	planName: string;
	templatesUsed: number;
	maxTemplates: number;
	invoicesCount: number;
	lastLoginAt?: string | null;
	createdAt: string;
	updatedAt: string;
}

export interface AuditLogEntry {
	id: string;
	actorUserId?: string | null;
	actorEmail?: string | null;
	action: string;
	entityType: string;
	entityId?: string | null;
	metadataJson: string;
	ipAddress?: string | null;
	correlationId?: string | null;
	createdAt: string;
}

export interface SystemHealth {
	overallStatus: string;
	version: string;
	storageProvider: string;
	checkedAtUtc: string;
	checks: Array<{
		name: string;
		status: string;
		description?: string | null;
		durationMs: number;
	}>;
}
