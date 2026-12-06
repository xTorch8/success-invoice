import React, { useCallback, useEffect, useState } from "react";
import { Package, Pencil, Plus, Trash2 } from "lucide-react";
import { productsApi } from "../../api/endpoints";
import { ApiClientError } from "../../api/client";
import { useToast } from "../../contexts/ToastContext";
import type { Product, ProductFormPayload, SortDirection } from "../../types/api";
import { DataTable, type DataTableColumn } from "../../components/ui/DataTable";
import { DynamicKeyValueEditor } from "../../components/ui/DynamicKeyValueEditor";
import { Badge, Button, EmptyState, Input, Modal, Select, Textarea } from "../../components/ui/Primitives";
import { DEFAULT_CURRENCIES, formatCurrencyCode } from "../../utils/currency";

const emptyForm: ProductFormPayload = {
	productCode: "",
	name: "",
	description: "",
	unitOfMeasurement: "pcs",
	productionCost: undefined,
	basePrice: 0,
	defaultTaxRate: 0,
	currency: "USD",
	otherInformation: {},
};

export const ProductsPage: React.FC = () => {
	const { toast } = useToast();
	const [rows, setRows] = useState<Product[]>([]);
	const [totalCount, setTotalCount] = useState(0);
	const [loading, setLoading] = useState(true);
	const [error, setError] = useState<string | null>(null);

	const [search, setSearch] = useState("");
	const [debouncedSearch, setDebouncedSearch] = useState("");
	const [pageNumber, setPageNumber] = useState(1);
	const [pageSize, setPageSize] = useState(10);
	const [sortBy, setSortBy] = useState("createdAt");
	const [sortDirection, setSortDirection] = useState<SortDirection>("desc");

	const [modalOpen, setModalOpen] = useState(false);
	const [editing, setEditing] = useState<Product | null>(null);
	const [form, setForm] = useState<ProductFormPayload>(emptyForm);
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
			const res = await productsApi.list({
				pageNumber,
				pageSize,
				search: debouncedSearch || undefined,
				sortBy,
				sortDirection,
			});
			setRows(res.items);
			setTotalCount(res.total_count);
		} catch (err) {
			setError(err instanceof ApiClientError ? err.message : "Failed to load products.");
		} finally {
			setLoading(false);
		}
	}, [pageNumber, pageSize, debouncedSearch, sortBy, sortDirection]);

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

	const openEdit = (p: Product) => {
		setEditing(p);
		setForm({
			productCode: p.productCode,
			name: p.name,
			description: p.description || "",
			unitOfMeasurement: p.unitOfMeasurement,
			productionCost: p.productionCost ?? undefined,
			basePrice: p.basePrice,
			defaultTaxRate: p.defaultTaxRate ?? 0,
			currency: p.currency,
			otherInformation: { ...p.otherInformation },
		});
		setModalOpen(true);
	};

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		setSaving(true);
		try {
			if (editing) {
				await productsApi.update(editing.id, form);
				toast("success", "Product updated", `${form.name} has been updated.`);
			} else {
				await productsApi.create(form);
				toast("success", "Product created", `${form.name} has been added.`);
			}
			setModalOpen(false);
			load();
		} catch (err) {
			toast("error", "Save failed", err instanceof ApiClientError ? err.message : "Could not save product.");
		} finally {
			setSaving(false);
		}
	};

	const handleDelete = async (p: Product) => {
		if (!window.confirm(`Delete product "${p.name}" (${p.productCode})?`)) return;
		try {
			await productsApi.remove(p.id);
			toast("success", "Product deleted");
			load();
		} catch (err) {
			toast("error", "Delete failed", err instanceof ApiClientError ? err.message : "Could not delete product.");
		}
	};

	const columns: DataTableColumn<Product>[] = [
		{
			key: "productCode",
			header: "Product ID",
			render: (p) => <span className="font-mono font-bold text-[#1D4ED8]">{p.productCode}</span>,
		},
		{
			key: "name",
			header: "Product Name",
			render: (p) => (
				<div>
					<p className="font-semibold text-[#172554]">{p.name}</p>
					{p.description && <p className="text-xs text-slate-500 max-w-xs truncate">{p.description}</p>}
				</div>
			),
		},
		{
			key: "unitOfMeasurement",
			header: "UoM",
			render: (p) => <Badge variant="blue">{p.unitOfMeasurement}</Badge>,
		},
		{
			key: "productionCost",
			header: "Prod. Cost",
			align: "right",
			render: (p) => (p.productionCost !== null && p.productionCost !== undefined ? formatCurrencyCode(p.productionCost, p.currency) : "—"),
		},
		{
			key: "basePrice",
			header: "Base Price",
			align: "right",
			render: (p) => <span className="font-bold text-[#172554]">{formatCurrencyCode(p.basePrice, p.currency)}</span>,
		},
		{
			key: "defaultTaxRate",
			header: "Tax %",
			align: "right",
			render: (p) => `${p.defaultTaxRate ?? 0}%`,
		},
		{
			key: "otherInformation",
			header: "Additional Info",
			sortable: false,
			render: (p) => {
				const entries = Object.entries(p.otherInformation ?? {});
				if (entries.length === 0) return <span className="text-slate-400">—</span>;
				return (
					<div className="flex flex-wrap gap-1 max-w-[180px]">
						{entries.slice(0, 2).map(([k, v]) => (
							<Badge key={k} variant="blue" className="text-[10px]">
								{k}: {v}
							</Badge>
						))}
						{entries.length > 2 && (
							<Badge variant="slate" className="text-[10px]">
								+{entries.length - 2} more
							</Badge>
						)}
					</div>
				);
			},
		},
		{
			key: "createdAt",
			header: "Created",
			render: (p) => new Date(p.createdAt).toLocaleDateString(),
		},
		{
			key: "actions",
			header: "Actions",
			sortable: false,
			align: "right",
			render: (p) => (
				<div className="inline-flex items-center gap-1">
					<Button variant="ghost" size="sm" onClick={() => openEdit(p)} aria-label={`Edit ${p.name}`}>
						<Pencil className="h-3.5 w-3.5" />
					</Button>
					<Button
						variant="ghost"
						size="sm"
						onClick={() => handleDelete(p)}
						className="text-rose-600 hover:bg-rose-50"
						aria-label={`Delete ${p.name}`}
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
					<h1 className="text-2xl font-extrabold text-[#172554]">Master Product</h1>
					<p className="text-sm text-slate-600 mt-0.5">Maintain products and services with unit pricing, production cost, and dynamic attributes.</p>
				</div>
				<Button onClick={openCreate}>
					<Plus className="h-4 w-4" /> Add Product
				</Button>
			</div>

			<DataTable
				columns={columns}
				rows={rows}
				rowKey={(p) => p.id}
				isLoading={loading}
				error={error}
				onRetry={load}
				search={search}
				onSearchChange={setSearch}
				searchPlaceholder="Search by Product ID, name, description, UoM..."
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
						icon={<Package className="h-7 w-7" />}
						title="No products yet"
						description="Create reusable products or services to speed up invoice line-item entry."
						action={
							<Button onClick={openCreate}>
								<Plus className="h-4 w-4" /> Add Product
							</Button>
						}
					/>
				}
			/>

			<Modal
				open={modalOpen}
				onClose={() => setModalOpen(false)}
				title={editing ? "Edit Product" : "Add New Product"}
				subtitle="Products are private to your account."
				size="lg"
			>
				<form onSubmit={handleSubmit} className="space-y-4">
					<div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
						<Input
							label="Product ID"
							hint="Unique SKU or code used on invoice line items"
							required
							placeholder="PROD-001"
							value={form.productCode}
							onChange={(e) => setForm({ ...form, productCode: e.target.value })}
						/>
						<Input
							label="Product Name"
							required
							placeholder="UI/UX Design Retainer"
							value={form.name}
							onChange={(e) => setForm({ ...form, name: e.target.value })}
						/>
						<Input
							label="Unit of Measurement (UoM)"
							hint="How this item is billed (e.g. pcs, hr, box)"
							required
							placeholder="pcs, hr, kg, box, month"
							value={form.unitOfMeasurement}
							onChange={(e) => setForm({ ...form, unitOfMeasurement: e.target.value })}
						/>
						<Select label="Currency" value={form.currency || "USD"} onChange={(e) => setForm({ ...form, currency: e.target.value.toUpperCase() })}>
							{DEFAULT_CURRENCIES.map((c) => (
								<option key={c.code} value={c.code}>
									{c.code} — {c.name} ({c.symbol})
								</option>
							))}
						</Select>
						<Input
							label="Base Price"
							hint="Default selling price per unit"
							type="number"
							step="0.01"
							min="0"
							required
							value={form.basePrice}
							onChange={(e) => setForm({ ...form, basePrice: Number(e.target.value) })}
						/>
						<Input
							label="Production Cost (Optional)"
							hint="Internal cost used to estimate gross profit on Dashboard"
							type="number"
							step="0.01"
							min="0"
							value={form.productionCost ?? ""}
							onChange={(e) => setForm({ ...form, productionCost: e.target.value === "" ? undefined : Number(e.target.value) })}
						/>
						<Input
							label="Default Tax Rate %"
							hint="Pre-filled tax percentage when picked on an invoice"
							type="number"
							step="0.01"
							min="0"
							max="100"
							value={form.defaultTaxRate ?? 0}
							onChange={(e) => setForm({ ...form, defaultTaxRate: Number(e.target.value) })}
						/>
					</div>

					<Textarea
						label="Product Description (Optional)"
						rows={2}
						value={form.description || ""}
						onChange={(e) => setForm({ ...form, description: e.target.value })}
					/>

					<DynamicKeyValueEditor value={form.otherInformation} onChange={(next) => setForm((prev) => ({ ...prev, otherInformation: next }))} />

					<div className="flex justify-end gap-2 pt-2">
						<Button type="button" variant="outline" onClick={() => setModalOpen(false)}>
							Cancel
						</Button>
						<Button type="submit" loading={saving}>
							{editing ? "Save Changes" : "Create Product"}
						</Button>
					</div>
				</form>
			</Modal>
		</div>
	);
};
