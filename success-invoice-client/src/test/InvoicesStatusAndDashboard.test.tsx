import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter } from "react-router-dom";
import { describe, expect, it, vi } from "vitest";
import { DashboardPage } from "../pages/dashboard/DashboardPage";
import { InvoicesPage } from "../pages/invoices/InvoicesPage";
import { ToastProvider } from "../contexts/ToastContext";

const updateStatusMock = vi.fn().mockResolvedValue({});

vi.mock("../contexts/AuthContext", () => ({
	useAuth: () => ({
		user: {
			id: "user-1",
			email: "test@example.com",
			fullName: "Test User",
			jobTitle: "Freelancer",
			roles: ["User"],
			quota: { planCode: "FREE", planName: "Free Plan", templatesUsed: 1, maxTemplates: 2, monthlyInvoicesUsed: 1, maxMonthlyInvoices: null },
		},
		companyLogoObjectUrl: null,
		isLoading: false,
		isAuthenticated: true,
		isAdmin: false,
	}),
}));

vi.mock("../api/endpoints", () => ({
	currenciesApi: {
		list: vi.fn().mockResolvedValue([
			{ code: "USD", name: "US Dollar", symbol: "$", decimalPlaces: 2, locale: "en-US" },
			{ code: "IDR", name: "Indonesian Rupiah", symbol: "Rp", decimalPlaces: 0, locale: "id-ID" },
		]),
		getRates: vi.fn().mockResolvedValue({
			baseCurrency: "USD",
			rates: { USD: 1, IDR: 16000 },
			fetchedAtUtc: "2026-12-06T05:00:00Z",
			provider: "test",
			isFallback: false,
		}),
	},
	dashboardApi: {
		getSummary: vi.fn().mockResolvedValue({
			totalRevenuePaid: 1000,
			totalBilled: 1500,
			outstandingBalance: 500,
			overdueAmount: 0,
			estimatedGrossProfit: 400,
			totalInvoices: 2,
			draftInvoices: 1,
			sentInvoices: 0,
			paidInvoices: 1,
			overdueInvoices: 0,
			cancelledInvoices: 0,
			totalCustomers: 3,
			totalProducts: 4,
			templatesUsed: 1,
			maxTemplates: 2,
			primaryCurrency: "USD",
		}),
		getRevenueTrend: vi.fn().mockResolvedValue([]),
		getTopEntities: vi.fn().mockResolvedValue({ topCustomers: [], topProducts: [] }),
	},
	invoicesApi: {
		list: vi.fn().mockResolvedValue({
			items: [
				{
					id: "inv-1",
					templateId: "tpl-1",
					templateName: "Standard",
					customerId: "c-1",
					customerCode: "CUST-01",
					customerName: "Acme Corp",
					invoiceNumber: "INV/2026/12/0001",
					status: "Draft",
					issueDate: "2026-12-01",
					dueDate: "2026-12-15",
					currency: "USD",
					subtotal: 100,
					discountAmount: 0,
					taxAmount: 10,
					totalAmount: 110,
					paidAmount: 0,
					isActive: true,
					createdAt: "2026-12-01T00:00:00Z",
					updatedAt: "2026-12-01T00:00:00Z",
				},
			],
			page_number: 1,
			page_size: 10,
			total_count: 1,
			total_pages: 1,
			has_previous: false,
			has_next: false,
			sort_direction: "desc",
		}),
		updateStatus: (...args: unknown[]) => updateStatusMock(...args),
		downloadPdf: vi.fn(),
		remove: vi.fn(),
	},
}));

describe("Dashboard Header & Invoice Status Modal", () => {
	it("does not render New Template or Create Invoice buttons on DashboardPage", async () => {
		render(
			<MemoryRouter>
				<DashboardPage />
			</MemoryRouter>,
		);

		expect(await screen.findByText("Dashboard")).toBeInTheDocument();
		expect(screen.queryByRole("button", { name: /new template/i })).not.toBeInTheDocument();
		expect(screen.queryByRole("button", { name: /create invoice/i })).not.toBeInTheDocument();
	});

	it("opens clear Update Invoice Status modal and updates status", async () => {
		const user = userEvent.setup();

		render(
			<ToastProvider>
				<MemoryRouter>
					<InvoicesPage />
				</MemoryRouter>
			</ToastProvider>,
		);

		const statusBtn = await screen.findByRole("button", { name: /change status for inv\/2026\/12\/0001/i });
		await user.click(statusBtn);

		expect(screen.getByRole("dialog", { name: /update invoice status/i })).toBeInTheDocument();

		const paidRadio = screen.getByRole("radio", { name: /^paid\b/i });
		await user.click(paidRadio);

		await user.click(screen.getByRole("button", { name: /^update status$/i }));
		expect(updateStatusMock).toHaveBeenCalledWith("inv-1", "Paid", 110);
	});
});
