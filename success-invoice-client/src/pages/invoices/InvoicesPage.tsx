import React, { useCallback, useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { ArrowRightLeft, Download, FileText, Pencil, Plus, Trash2 } from "lucide-react";
import { invoicesApi } from "../../api/endpoints";
import { ApiClientError } from "../../api/client";
import { useAuth } from "../../contexts/AuthContext";
import { useToast } from "../../contexts/ToastContext";
import type { InvoiceStatus, InvoiceSummary, SortDirection } from "../../types/api";
import { DataTable, type DataTableColumn } from "../../components/ui/DataTable";
import { Badge, Button, EmptyState, Input, Modal } from "../../components/ui/Primitives";
import { formatCurrencyCode } from "../../utils/currency";

const STATUS_BADGE: Record<InvoiceStatus, "slate" | "blue" | "green" | "red" | "amber"> = {
	Draft: "slate",
	Sent: "blue",
	Paid: "green",
	Overdue: "red",
	Cancelled: "amber",
};

const STATUS_OPTIONS: Array<{ value: InvoiceStatus; label: string; description: string }> = [
	{ value: "Draft", label: "Draft", description: "Work in progress; not yet sent to the customer." },
	{ value: "Sent", label: "Sent", description: "Issued to the customer and awaiting payment." },
	{ value: "Paid", label: "Paid", description: "Payment received in full or recorded below." },
	{ value: "Overdue", label: "Overdue", description: "Past the due date with an unpaid balance." },
	{ value: "Cancelled", label: "Cancelled", description: "Voided invoice excluded from revenue totals." },
];

export const InvoicesPage: React.FC = () => {
	const { user } = useAuth();
	const { toast } = useToast();
	const navigate = useNavigate();
	const hasTemplates = (user?.quota.templatesUsed ?? 0) > 0;

	const [rows, setRows] = useState<InvoiceSummary[]>([]);
	const [totalCount, setTotalCount] = useState(0);
	const [loading, setLoading] = useState(true);
	const [error, setError] = useState<string | null>(null);

	const [search, setSearch] = useState("");
	const [debouncedSearch, setDebouncedSearch] = useState("");
	const [statusFilter, setStatusFilter] = useState<InvoiceStatus | "">("");
	const [pageNumber, setPageNumber] = useState(1);
	const [pageSize, setPageSize] = useState(10);
	const [sortBy, setSortBy] = useState("createdAt");
	const [sortDirection, setSortDirection] = useState<SortDirection>("desc");

	// Clear Status Update Modal state
	const [statusModalInvoice, setStatusModalInvoice] = useState<InvoiceSummary | null>(null);
	const [nextStatus, setNextStatus] = useState<InvoiceStatus>("Sent");
	const [paidAmount, setPaidAmount] = useState<number>(0);
	const [updatingStatus, setUpdatingStatus] = useState(false);

	useEffect(() => {
		const t = setTimeout(() => {
			setDebouncedSearch(search);
			setPageNumber(1);
		}, 300);
		return () => clearTimeout(t);
	}, [search]);

	const load = useCallback(async () => {
		setLoading(true);
		setError(null);
		try {
			const res = await invoicesApi.list({
				pageNumber,
				pageSize,
				search: debouncedSearch || undefined,
				status: statusFilter || undefined,
				sortBy,
				sortDirection,
			});
			setRows(res.items);
			setTotalCount(res.total_count);
		} catch (err) {
			setError(err instanceof ApiClientError ? err.message : "Failed to load invoices.");
		} finally {
			setLoading(false);
		}
	}, [pageNumber, pageSize, debouncedSearch, statusFilter, sortBy, sortDirection]);

	useEffect(() => {
		load();
	}, [load]);

	const handleSort = (key: string) => {
		if (sortBy === key) {
			setSortDirection((d) => (d === "asc" ? "desc" : "asc"));
		} else {
			setSortBy(key);
			setSortDirection("asc");
		}
		setPageNumber(1);
	};

	const openStatusModal = (inv: InvoiceSummary) => {
		setStatusModalInvoice(inv);
		setNextStatus(inv.status);
		setPaidAmount(inv.paidAmount > 0 ? inv.paidAmount : inv.totalAmount);
	};

	const handleConfirmStatusUpdate = async (e: React.FormEvent) => {
		e.preventDefault();
		if (!statusModalInvoice) return;
		setUpdatingStatus(true);
		try {
			await invoicesApi.updateStatus(statusModalInvoice.id, nextStatus, nextStatus === "Paid" ? paidAmount : undefined);
			toast("success", "Status updated", `${statusModalInvoice.invoiceNumber} is now ${nextStatus}.`);
			setStatusModalInvoice(null);
			load();
		} catch (err) {
			toast("error", "Status update failed", err instanceof ApiClientError ? err.message : "Error updating status");
		} finally {
			setUpdatingStatus(false);
		}
	};

	const handleDownloadPdf = async (inv: InvoiceSummary) => {
		try {
			await invoicesApi.downloadPdf(inv.id, inv.invoiceNumber);
			toast("info", "PDF Downloaded", `Invoice_${inv.invoiceNumber}.pdf`);
		} catch (err) {
			toast("error", "PDF failed", err instanceof ApiClientError ? err.message : "Could not download PDF");
		}
	};

	const handleDelete = async (inv: InvoiceSummary) => {
		if (!window.confirm(`Delete invoice "${inv.invoiceNumber}"?`)) return;
		try {
			await invoicesApi.remove(inv.id);
			toast("success", "Invoice deleted");
			load();
		} catch (err) {
			toast("error", "Delete failed", err instanceof ApiClientError ? err.message : "Could not delete invoice");
		}
	};

	const columns: DataTableColumn<InvoiceSummary>[] = [
		{
			key: "invoiceNumber",
			header: "Invoice #",
			render: (i) => <span className="font-mono font-bold text-[#1D4ED8]">{i.invoiceNumber}</span>,
		},
		{
			key: "customerName",
			header: "Customer",
			render: (i) => (
				<div className="max-w-[160px]">
					<p className="font-semibold text-[#172554] truncate">{i.customerName}</p>
					<p className="text-[11px] text-slate-500 truncate">{i.customerCode}</p>
				</div>
			),
		},
		{
			key: "templateName",
			header: "Template",
			render: (i) => (
				<span className="text-xs max-w-[140px] truncate block" title={i.templateName}>
					{i.templateName}
				</span>
			),
		},
		{ key: "issueDate", header: "Issue Date", render: (i) => <span className="text-xs whitespace-nowrap">{i.issueDate}</span> },
		{ key: "dueDate", header: "Due Date", render: (i) => <span className="text-xs whitespace-nowrap">{i.dueDate}</span> },
		{
			key: "status",
			header: "Status",
			render: (i) => (
				<button
					type="button"
					onClick={() => openStatusModal(i)}
					title="Click to change invoice status"
					className="cursor-pointer hover:opacity-80 transition-opacity"
				>
					<Badge variant={STATUS_BADGE[i.status]}>{i.status}</Badge>
				</button>
			),
		},
		{
			key: "totalAmount",
			header: "Total",
			align: "right",
			render: (i) => <span className="font-bold text-[#172554] whitespace-nowrap">{formatCurrencyCode(i.totalAmount, i.currency)}</span>,
		},
		{
			key: "actions",
			header: "Actions",
			sortable: false,
			align: "right",
			render: (i) => (
				<div className="inline-flex items-center gap-1 whitespace-nowrap">
					<Button
						variant="secondary"
						size="sm"
						className="px-2 py-1 text-[11px]"
						onClick={() => openStatusModal(i)}
						aria-label={`Change status for ${i.invoiceNumber}`}
					>
						<ArrowRightLeft className="h-3 w-3" /> Status
					</Button>
					<Button
						variant="outline"
						size="sm"
						className="px-2 py-1 text-[11px]"
						onClick={() => handleDownloadPdf(i)}
						aria-label={`Download PDF for ${i.invoiceNumber}`}
					>
						<Download className="h-3 w-3" /> PDF
					</Button>
					<Button
						variant="ghost"
						size="sm"
						className="px-1.5 py-1"
						onClick={() => navigate(`/invoices/${i.id}/edit`)}
						aria-label={`Edit ${i.invoiceNumber}`}
					>
						<Pencil className="h-3.5 w-3.5" />
					</Button>
					<Button
						variant="ghost"
						size="sm"
						onClick={() => handleDelete(i)}
						className="px-1.5 py-1 text-rose-600 hover:bg-rose-50"
						aria-label={`Delete ${i.invoiceNumber}`}
					>
						<Trash2 className="h-3.5 w-3.5" />
					</Button>
				</div>
			),
		},
	];

	return (
		<div className="space-y-5">
			<div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
				<div>
					<h1 className="text-2xl font-extrabold text-[#172554]">Invoices</h1>
					<p className="text-sm text-slate-600 mt-0.5">
						Create, manage, update status, and export PDF invoices governed by your Master Invoice Templates.
					</p>
				</div>
				{hasTemplates ? (
					<Link to="/invoices/new">
						<Button>
							<Plus className="h-4 w-4" /> New Invoice
						</Button>
					</Link>
				) : (
					<Button type="button" disabled title="Create at least one Master Invoice Template first before generating invoices.">
						<Plus className="h-4 w-4" /> New Invoice
					</Button>
				)}
			</div>

			{!hasTemplates && (
				<div className="rounded-2xl border border-amber-200 bg-amber-50/80 px-5 py-4 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
					<div>
						<p className="text-sm font-bold text-amber-900">No Master Invoice Template Yet</p>
						<p className="text-xs text-amber-800 mt-0.5">
							Create at least one Master Invoice Template first to define your invoice layout, numbering format, and tax/discount rules.
						</p>
					</div>
					<Link to="/templates/new">
						<Button size="sm">
							<Plus className="h-4 w-4" /> Create Template
						</Button>
					</Link>
				</div>
			)}

			<DataTable
				columns={columns}
				rows={rows}
				rowKey={(i) => i.id}
				isLoading={loading}
				error={error}
				onRetry={load}
				search={search}
				onSearchChange={setSearch}
				searchPlaceholder="Search by invoice number, customer, or template..."
				filters={
					<select
						aria-label="Filter by invoice status"
						value={statusFilter}
						onChange={(e) => {
							setStatusFilter(e.target.value as InvoiceStatus | "");
							setPageNumber(1);
						}}
						className="rounded-xl border border-[#BFDBFE] bg-white px-3 py-2 text-xs font-semibold text-[#172554]"
					>
						<option value="">All Statuses</option>
						<option value="Draft">Draft</option>
						<option value="Sent">Sent</option>
						<option value="Paid">Paid</option>
						<option value="Overdue">Overdue</option>
						<option value="Cancelled">Cancelled</option>
					</select>
				}
				sortBy={sortBy}
				sortDirection={sortDirection}
				onSortChange={handleSort}
				pageNumber={pageNumber}
				pageSize={pageSize}
				totalCount={totalCount}
				onPageChange={setPageNumber}
				onPageSizeChange={(size) => {
					setPageSize(size);
					setPageNumber(1);
				}}
				emptyState={
					hasTemplates ? (
						<EmptyState
							icon={<FileText className="h-7 w-7" />}
							title="No invoices generated yet"
							description="Create an invoice using one of your Master Invoice Templates to automatically apply numbering and tax rules."
							action={
								<Link to="/invoices/new">
									<Button>
										<Plus className="h-4 w-4" /> Create First Invoice
									</Button>
								</Link>
							}
						/>
					) : (
						<EmptyState
							icon={<FileText className="h-7 w-7" />}
							title="Create a template first"
							description="Invoices are governed by your Master Invoice Templates. Create your first template to start generating invoices."
							action={
								<Link to="/templates/new">
									<Button>
										<Plus className="h-4 w-4" /> Create Master Template
									</Button>
								</Link>
							}
						/>
					)
				}
			/>

			{/* Clear, Dedicated Status Update Modal */}
			<Modal
				open={Boolean(statusModalInvoice)}
				onClose={() => setStatusModalInvoice(null)}
				title="Update Invoice Status"
				subtitle={
					statusModalInvoice
						? `${statusModalInvoice.invoiceNumber} • ${statusModalInvoice.customerName} (${statusModalInvoice.currency} ${statusModalInvoice.totalAmount.toFixed(2)})`
						: undefined
				}
			>
				{statusModalInvoice && (
					<form onSubmit={handleConfirmStatusUpdate} className="space-y-4">
						<div className="space-y-2">
							<p className="text-xs font-bold uppercase tracking-wider text-slate-500">Select New Status</p>
							{STATUS_OPTIONS.map((opt) => {
								const selected = nextStatus === opt.value;
								return (
									<label
										key={opt.value}
										className={`flex items-start gap-3 p-3 rounded-xl border cursor-pointer transition-all ${
											selected ? "border-[#2563EB] bg-[#EEF6FF] ring-1 ring-[#93C5FD]" : "border-[#DBEAFE] hover:bg-[#EEF6FF]/40"
										}`}
									>
										<input
											type="radio"
											name="invoiceStatus"
											value={opt.value}
											checked={selected}
											onChange={() => {
												setNextStatus(opt.value);
												if (opt.value === "Paid") {
													setPaidAmount(statusModalInvoice.totalAmount);
												}
											}}
											className="mt-1"
										/>
										<div className="flex-1">
											<div className="flex items-center gap-2">
												<Badge variant={STATUS_BADGE[opt.value]}>{opt.label}</Badge>
												{statusModalInvoice.status === opt.value && <span className="text-[11px] font-semibold text-slate-500">(Current)</span>}
											</div>
											<p className="text-xs text-slate-600 mt-1">{opt.description}</p>
										</div>
									</label>
								);
							})}
						</div>

						{nextStatus === "Paid" && (
							<Input
								label={`Paid Amount (${statusModalInvoice.currency})`}
								type="number"
								step="0.01"
								min={0}
								max={statusModalInvoice.totalAmount}
								required
								value={paidAmount}
								onChange={(e) => setPaidAmount(Number(e.target.value))}
								hint={`Invoice total: ${statusModalInvoice.currency} ${statusModalInvoice.totalAmount.toFixed(2)}`}
							/>
						)}

						<div className="flex justify-end gap-2 pt-2">
							<Button type="button" variant="outline" onClick={() => setStatusModalInvoice(null)}>
								Cancel
							</Button>
							<Button type="submit" loading={updatingStatus}>
								Update Status
							</Button>
						</div>
					</form>
				)}
			</Modal>
		</div>
	);
};
