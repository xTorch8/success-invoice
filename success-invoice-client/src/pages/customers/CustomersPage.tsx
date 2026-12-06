import React, { useCallback, useEffect, useState } from "react";
import { Pencil, Plus, Trash2, Users } from "lucide-react";
import { customersApi } from "../../api/endpoints";
import { ApiClientError } from "../../api/client";
import { useToast } from "../../contexts/ToastContext";
import type { Customer, CustomerFormPayload, SortDirection } from "../../types/api";
import { DataTable, type DataTableColumn } from "../../components/ui/DataTable";
import { DynamicKeyValueEditor } from "../../components/ui/DynamicKeyValueEditor";
import { Badge, Button, EmptyState, Input, Modal, Textarea } from "../../components/ui/Primitives";

const emptyForm: CustomerFormPayload = {
	customerCode: "",
	fullName: "",
	email: "",
	phoneNumber: "",
	address: "",
	taxId: "",
	otherInformation: {},
};

export const CustomersPage: React.FC = () => {
	const { toast } = useToast();
	const [rows, setRows] = useState<Customer[]>([]);
	const [totalCount, setTotalCount] = useState(0);
	const [loading, setLoading] = useState(true);
	const [error, setError] = useState<string | null>(null);

	const [search, setSearch] = useState("");
	const [debouncedSearch, setDebouncedSearch] = useState("");
	const [hasEmailFilter, setHasEmailFilter] = useState<string>("all");
	const [pageNumber, setPageNumber] = useState(1);
	const [pageSize, setPageSize] = useState(10);
	const [sortBy, setSortBy] = useState("createdAt");
	const [sortDirection, setSortDirection] = useState<SortDirection>("desc");

	const [modalOpen, setModalOpen] = useState(false);
	const [editing, setEditing] = useState<Customer | null>(null);
	const [form, setForm] = useState<CustomerFormPayload>(emptyForm);
	const [saving, setSaving] = useState(false);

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
			const res = await customersApi.list({
				pageNumber,
				pageSize,
				search: debouncedSearch || undefined,
				sortBy,
				sortDirection,
				hasEmail: hasEmailFilter === "all" ? undefined : hasEmailFilter === "yes",
			});
			setRows(res.items);
			setTotalCount(res.total_count);
		} catch (err) {
			setError(err instanceof ApiClientError ? err.message : "Failed to load customers.");
		} finally {
			setLoading(false);
		}
	}, [pageNumber, pageSize, debouncedSearch, sortBy, sortDirection, hasEmailFilter]);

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

	const openCreate = () => {
		setEditing(null);
		setForm({ ...emptyForm, otherInformation: {} });
		setModalOpen(true);
	};

	const openEdit = (c: Customer) => {
		setEditing(c);
		setForm({
			customerCode: c.customerCode,
			fullName: c.fullName,
			email: c.email || "",
			phoneNumber: c.phoneNumber || "",
			address: c.address || "",
			taxId: c.taxId || "",
			otherInformation: { ...c.otherInformation },
		});
		setModalOpen(true);
	};

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setSaving(true);
		try {
			if (editing) {
				await customersApi.update(editing.id, form);
				toast("success", "Customer updated", `${form.fullName} has been updated.`);
			} else {
				await customersApi.create(form);
				toast("success", "Customer added", `${form.fullName} has been added.`);
			}
			setModalOpen(false);
			load();
		} catch (err) {
			toast("error", "Save failed", err instanceof ApiClientError ? err.message : "Could not save customer.");
		} finally {
			setSaving(false);
		}
	};

	const handleDelete = async (c: Customer) => {
		if (!window.confirm(`Delete customer "${c.fullName}" (${c.customerCode})?`)) return;
		try {
			await customersApi.remove(c.id);
			toast("success", "Customer deleted");
			load();
		} catch (err) {
			toast("error", "Delete failed", err instanceof ApiClientError ? err.message : "Could not delete customer.");
		}
	};

	const columns: DataTableColumn<Customer>[] = [
		{
			key: "customerCode",
			header: "Customer ID",
			render: (c) => <span className="font-mono font-bold text-[#1D4ED8]">{c.customerCode}</span>,
		},
		{
			key: "fullName",
			header: "Full Name",
			render: (c) => (
				<div>
					<p className="font-semibold text-[#172554]">{c.fullName}</p>
					{Object.keys(c.otherInformation).length > 0 && (
						<div className="flex flex-wrap gap-1 mt-1">
							{Object.entries(c.otherInformation)
								.slice(0, 2)
								.map(([k, v]) => (
									<Badge key={k} variant="blue" className="text-[10px]">
										{k}: {v}
									</Badge>
								))}
						</div>
					)}
				</div>
			),
		},
		{ key: "email", header: "Email", render: (c) => c.email || <span className="text-slate-400">—</span> },
		{ key: "phoneNumber", header: "Phone", render: (c) => c.phoneNumber || <span className="text-slate-400">—</span> },
		{
			key: "address",
			header: "Address",
			render: (c) => <span className="max-w-[200px] truncate block">{c.address || "—"}</span>,
		},
		{
			key: "createdAt",
			header: "Created",
			render: (c) => new Date(c.createdAt).toLocaleDateString(),
		},
		{
			key: "actions",
			header: "Actions",
			sortable: false,
			align: "right",
			render: (c) => (
				<div className="inline-flex items-center gap-1">
					<Button variant="ghost" size="sm" onClick={() => openEdit(c)} aria-label={`Edit ${c.fullName}`}>
						<Pencil className="h-3.5 w-3.5" />
					</Button>
					<Button
						variant="ghost"
						size="sm"
						onClick={() => handleDelete(c)}
						className="text-rose-600 hover:bg-rose-50"
						aria-label={`Delete ${c.fullName}`}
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
					<h1 className="text-2xl font-extrabold text-[#172554]">Master Customer</h1>
					<p className="text-sm text-slate-600 mt-0.5">Manage your private customer directory with custom dynamic fields.</p>
				</div>
				<Button onClick={openCreate}>
					<Plus className="h-4 w-4" /> Add Customer
				</Button>
			</div>

			<DataTable
				columns={columns}
				rows={rows}
				rowKey={(c) => c.id}
				isLoading={loading}
				error={error}
				onRetry={load}
				search={search}
				onSearchChange={setSearch}
				searchPlaceholder="Search by Customer ID, name, email, phone..."
				filters={
					<select
						aria-label="Filter by email"
						value={hasEmailFilter}
						onChange={(e) => {
							setHasEmailFilter(e.target.value);
							setPageNumber(1);
						}}
						className="rounded-xl border border-[#BFDBFE] bg-white px-3 py-2 text-xs font-semibold text-[#172554]"
					>
						<option value="all">All Customers</option>
						<option value="yes">With Email</option>
						<option value="no">Without Email</option>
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
					<EmptyState
						icon={<Users className="h-7 w-7" />}
						title="No customers yet"
						description="Add your first customer so you can select them when creating invoices."
						action={
							<Button onClick={openCreate}>
								<Plus className="h-4 w-4" /> Add Customer
							</Button>
						}
					/>
				}
			/>

			<Modal
				open={modalOpen}
				onClose={() => setModalOpen(false)}
				title={editing ? "Edit Customer" : "Add New Customer"}
				subtitle="Customer records are isolated to your account."
				size="lg"
			>
				<form onSubmit={handleSubmit} className="space-y-4">
					<div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
						<Input
							label="Customer ID"
							required
							placeholder="CUST-001"
							value={form.customerCode}
							onChange={(e) => setForm({ ...form, customerCode: e.target.value })}
						/>
						<Input
							label="Full Name"
							required
							placeholder="PT Maju Bersama / John Smith"
							value={form.fullName}
							onChange={(e) => setForm({ ...form, fullName: e.target.value })}
						/>
						<Input
							label="Email"
							type="email"
							placeholder="billing@customer.com"
							value={form.email || ""}
							onChange={(e) => setForm({ ...form, email: e.target.value })}
						/>
						<Input
							label="Phone Number"
							placeholder="+62 812-3456-7890"
							value={form.phoneNumber || ""}
							onChange={(e) => setForm({ ...form, phoneNumber: e.target.value })}
						/>
					</div>

					<Input
						label="Tax ID / NPWP (Optional)"
						placeholder="01.234.567.8-901.000"
						value={form.taxId || ""}
						onChange={(e) => setForm({ ...form, taxId: e.target.value })}
					/>

					<Textarea
						label="Address"
						rows={2}
						placeholder="Street, City, Postal Code"
						value={form.address || ""}
						onChange={(e) => setForm({ ...form, address: e.target.value })}
					/>

					<DynamicKeyValueEditor value={form.otherInformation} onChange={(next) => setForm((prev) => ({ ...prev, otherInformation: next }))} />

					<div className="flex justify-end gap-2 pt-2">
						<Button type="button" variant="outline" onClick={() => setModalOpen(false)}>
							Cancel
						</Button>
						<Button type="submit" loading={saving}>
							{editing ? "Save Changes" : "Create Customer"}
						</Button>
					</div>
				</form>
			</Modal>
		</div>
	);
};
