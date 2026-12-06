import React, { useEffect, useMemo, useState } from "react";
import { useNavigate, useParams } from "react-router-dom";
import { ArrowLeft, Plus, Save, Trash2 } from "lucide-react";
import { currenciesApi, customersApi, invoicesApi, productsApi, templatesApi } from "../../api/endpoints";
import { ApiClientError } from "../../api/client";
import { useAuth } from "../../contexts/AuthContext";
import { useToast } from "../../contexts/ToastContext";
import type { CurrencyInfo, Customer, ExchangeRateSnapshot, InvoiceItemPayload, InvoiceTemplate, Product } from "../../types/api";
import { createDefaultLayout, previewNumberingLocally } from "../../components/invoices/templateDefaults";
import { FreeformCanvas } from "../../components/invoices/FreeformCanvas";
import { Badge, Button, Card, Input, Select, Textarea } from "../../components/ui/Primitives";
import { convertCurrency, DEFAULT_CURRENCIES, formatCurrencyCode, getCurrencyDecimals, normalizeCurrency } from "../../utils/currency";

const todayStr = () => new Date().toISOString().slice(0, 10);

export const InvoiceEditorPage: React.FC = () => {
	const { id } = useParams();
	const isEdit = Boolean(id);
	const navigate = useNavigate();
	const { toast } = useToast();
	const { user, companyLogoObjectUrl } = useAuth();

	const [templates, setTemplates] = useState<InvoiceTemplate[]>([]);
	const [customers, setCustomers] = useState<Customer[]>([]);
	const [products, setProducts] = useState<Product[]>([]);
	const [currencies, setCurrencies] = useState<CurrencyInfo[]>(DEFAULT_CURRENCIES);
	const [rateSnapshot, setRateSnapshot] = useState<ExchangeRateSnapshot | null>(null);
	const [loadingDeps, setLoadingDeps] = useState(true);

	const [templateId, setTemplateId] = useState("");
	const [customerId, setCustomerId] = useState("");
	const [invoiceCurrency, setInvoiceCurrency] = useState(normalizeCurrency(user?.defaultCurrency, "USD"));
	const [manualNumber, setManualNumber] = useState("");
	const [issueDate, setIssueDate] = useState(todayStr());
	const [dueDate, setDueDate] = useState(todayStr());
	const [discountAmount, setDiscountAmount] = useState(0);
	const [notes, setNotes] = useState("");
	const [terms, setTerms] = useState("");
	const [customFields, setCustomFields] = useState<Record<string, string>>({});
	const [items, setItems] = useState<InvoiceItemPayload[]>([
		{
			productId: null,
			productCode: "ITEM-1",
			productName: "",
			description: "",
			unitOfMeasurement: "pcs",
			quantity: 1,
			unitPrice: 0,
			discountAmount: 0,
			taxRate: 0,
		},
	]);
	const [existingNumber, setExistingNumber] = useState<string | null>(null);
	const [existingStatus, setExistingStatus] = useState<string>("Draft");
	const [saving, setSaving] = useState(false);

	useEffect(() => {
		setLoadingDeps(true);
		Promise.all([
			templatesApi.list({ pageSize: 100 }),
			customersApi.list({ pageSize: 100 }),
			productsApi.list({ pageSize: 100 }),
			currenciesApi.list().catch(() => DEFAULT_CURRENCIES),
			currenciesApi.getRates("USD").catch(() => null),
		])
			.then(([tRes, cRes, pRes, currRes, ratesRes]) => {
				setTemplates(tRes.templates.items);
				setCustomers(cRes.items);
				setProducts(pRes.items);
				if (currRes.length > 0) setCurrencies(currRes);
				if (ratesRes) setRateSnapshot(ratesRes);

				if (!isEdit && tRes.templates.items.length > 0) {
					const def = tRes.templates.items.find((t) => t.isDefault) || tRes.templates.items[0];
					setTemplateId(def.id);
					setInvoiceCurrency(normalizeCurrency(def.rules.financials.currency, user?.defaultCurrency || "USD"));
					setNotes(def.rules.defaults.notes || "");
					setTerms(def.rules.defaults.terms || "");
				}
				if (!isEdit && cRes.items.length > 0) {
					setCustomerId(cRes.items[0].id);
				}
			})
			.finally(() => setLoadingDeps(false));
	}, [isEdit, user?.defaultCurrency]);

	useEffect(() => {
		if (!id) return;
		invoicesApi.getById(id).then((inv) => {
			setTemplateId(inv.templateId);
			setCustomerId(inv.customerId);
			setInvoiceCurrency(normalizeCurrency(inv.currency, "USD"));
			setExistingNumber(inv.invoiceNumber);
			setExistingStatus(inv.status);
			setManualNumber(inv.invoiceNumber);
			setIssueDate(inv.issueDate);
			setDueDate(inv.dueDate);
			setDiscountAmount(inv.discountAmount);
			setNotes(inv.notes || "");
			setTerms(inv.terms || "");
			setCustomFields(inv.customFields || {});
			setItems(
				inv.items.map((x) => ({
					productId: x.productId,
					productCode: x.productCode,
					productName: x.productName,
					description: x.description,
					unitOfMeasurement: x.unitOfMeasurement,
					quantity: x.quantity,
					unitPrice: x.unitPrice,
					discountAmount: x.discountAmount,
					taxRate: x.taxRate,
					sourceCurrency: x.sourceCurrency,
					sourceUnitPrice: x.sourceUnitPrice,
					exchangeRateApplied: x.exchangeRateApplied,
				})),
			);
		});
	}, [id]);

	const selectedTemplate = templates.find((t) => t.id === templateId) || null;
	const selectedCustomer = customers.find((c) => c.id === customerId) || null;
	const rules = selectedTemplate?.rules;

	const totals = useMemo(() => {
		const enableTax = rules?.financials.enableTax ?? true;
		const isInclusive = rules?.financials.taxMode === "inclusive";
		let subtotal = 0;
		let tax = 0;

		for (const item of items) {
			const gross = item.quantity * item.unitPrice;
			const itemDiscPct = rules?.financials.allowItemDiscount !== false ? Math.min(100, Math.max(0, item.discountAmount)) : 0;
			const itemDisc = gross * (itemDiscPct / 100);
			const net = Math.max(0, gross - itemDisc);
			const rate = enableTax ? Math.max(0, item.taxRate) : 0;
			const itemTax = rate <= 0 ? 0 : isInclusive ? net - net / (1 + rate / 100) : net * (rate / 100);
			subtotal += net;
			tax += itemTax;
		}

		const invDisc = rules?.financials.allowInvoiceDiscount ? Math.min(subtotal, Math.max(0, discountAmount)) : 0;
		const total = isInclusive ? Math.max(0, subtotal - invDisc) : Math.max(0, subtotal - invDisc + tax);
		return { subtotal, invDisc, tax, total };
	}, [items, discountAmount, rules]);

	const reconvertItemsForCurrency = (nextCurrency: string, prevCurrency: string, snapshot: ExchangeRateSnapshot | null) => {
		const target = normalizeCurrency(nextCurrency);
		const prev = normalizeCurrency(prevCurrency);
		if (target === prev) return;

		setItems((current) =>
			current.map((row) => {
				const baseAmount = row.sourceUnitPrice != null ? row.sourceUnitPrice : row.unitPrice;
				const baseCurr = row.sourceCurrency ? normalizeCurrency(row.sourceCurrency) : prev;
				const { converted, rate } = convertCurrency(baseAmount, baseCurr, target, snapshot);
				return {
					...row,
					unitPrice: converted,
					sourceCurrency: row.sourceCurrency ? baseCurr : prev,
					sourceUnitPrice: row.sourceUnitPrice != null ? row.sourceUnitPrice : row.unitPrice,
					exchangeRateApplied: rate,
				};
			}),
		);

		if (discountAmount > 0) {
			const { converted } = convertCurrency(discountAmount, prev, target, snapshot);
			setDiscountAmount(converted);
		}
	};

	const handleInvoiceCurrencyChange = (nextCurrency: string) => {
		const normalized = normalizeCurrency(nextCurrency);
		const prev = invoiceCurrency;
		setInvoiceCurrency(normalized);
		reconvertItemsForCurrency(normalized, prev, rateSnapshot);
	};

	const handleProductPick = (rowIdx: number, prodId: string) => {
		const prod = products.find((p) => p.id === prodId);
		if (!prod) return;
		const prodCurrency = normalizeCurrency(prod.currency);
		const { converted, rate } = convertCurrency(prod.basePrice, prodCurrency, invoiceCurrency, rateSnapshot);
		setItems((prev) =>
			prev.map((row, i) =>
				i === rowIdx
					? {
							...row,
							productId: prod.id,
							productCode: prod.productCode,
							productName: prod.name,
							description: prod.description || "",
							unitOfMeasurement: prod.unitOfMeasurement,
							unitPrice: converted,
							sourceCurrency: prodCurrency,
							sourceUnitPrice: prod.basePrice,
							exchangeRateApplied: rate,
							taxRate: prod.defaultTaxRate ?? rules?.financials.defaultTaxRate ?? 0,
						}
					: row,
			),
		);
	};

	const handleSubmit = async (e: React.FormEvent) => {
		e.preventDefault();
		if (!templateId || !customerId) {
			toast("error", "Missing selection", "Please choose both a Master Invoice Template and a Customer.");
			return;
		}

		setSaving(true);
		try {
			const payload = {
				templateId,
				customerId,
				manualInvoiceNumber: rules?.numbering.allowManualOverride && manualNumber ? manualNumber : null,
				issueDate,
				dueDate: dueDate || null,
				currency: invoiceCurrency,
				discountAmount,
				notes: notes || null,
				terms: terms || null,
				customFields,
				items,
			};

			if (isEdit && id) {
				await invoicesApi.update(id, payload);
				toast("success", "Invoice updated");
			} else {
				const created = await invoicesApi.create(payload);
				toast("success", "Invoice created", `Generated ${created.invoiceNumber}`);
			}
			navigate("/invoices");
		} catch (err) {
			toast("error", "Save failed", err instanceof ApiClientError ? err.message : "Check template rules and try again.");
		} finally {
			setSaving(false);
		}
	};

	const currency = invoiceCurrency || rules?.financials.currency || "USD";
	const priceStep = getCurrencyDecimals(currency) === 0 ? "1" : "0.01";
	const liveInvoiceNumber =
		existingNumber ||
		(rules?.numbering.allowManualOverride && manualNumber
			? manualNumber
			: selectedTemplate
				? previewNumberingLocally(selectedTemplate.rules.numbering, selectedTemplate.nextSequenceNumber, selectedCustomer?.customerCode || "CUST001")
				: "INV-PREVIEW");

	return (
		<form onSubmit={handleSubmit} className="space-y-5">
			<div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
				<div className="flex items-center gap-3">
					<Button type="button" variant="ghost" size="sm" onClick={() => navigate("/invoices")}>
						<ArrowLeft className="h-4 w-4" /> Back
					</Button>
					<div>
						<h1 className="text-2xl font-extrabold text-[#172554]">{isEdit ? `Edit Invoice ${existingNumber ?? ""}` : "Create New Invoice"}</h1>
						<p className="text-xs text-slate-500">Automatically validated against your selected Master Invoice Template rules.</p>
					</div>
				</div>

				<Button type="submit" loading={saving} disabled={!isEdit && !loadingDeps && templates.length === 0}>
					<Save className="h-4 w-4" /> {isEdit ? "Update Invoice" : "Generate Invoice"}
				</Button>
			</div>

			{!isEdit && !loadingDeps && templates.length === 0 && (
				<Card className="p-5 border-amber-200 bg-amber-50/70 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
					<div>
						<h2 className="text-sm font-bold text-amber-900">Master Invoice Template Required</h2>
						<p className="text-xs text-amber-800 mt-0.5">
							You don&apos;t have any Master Invoice Templates yet. Create a template first to define your paper size, layout, numbering rule, and
							tax/discount settings.
						</p>
					</div>
					<Button type="button" onClick={() => navigate("/templates/new")}>
						<Plus className="h-4 w-4" /> Create Template
					</Button>
				</Card>
			)}

			<div className="grid grid-cols-1 xl:grid-cols-12 gap-6">
				{/* Left: Form */}
				<div className="xl:col-span-7 space-y-5">
					<Card className="p-5 space-y-4">
						<h2 className="text-sm font-bold text-[#172554]">Template & Customer</h2>
						<div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
							<Select
								label="Master Invoice Template"
								required
								value={templateId}
								onChange={(e) => {
									const nextTpl = templates.find((t) => t.id === e.target.value);
									setTemplateId(e.target.value);
									if (nextTpl) {
										const nextCurr = normalizeCurrency(nextTpl.rules.financials.currency, currency);
										if (!isEdit && nextCurr !== invoiceCurrency) {
											handleInvoiceCurrencyChange(nextCurr);
										}
										setNotes(nextTpl.rules.defaults.notes || "");
										setTerms(nextTpl.rules.defaults.terms || "");
									}
								}}
							>
								<option value="">Select template...</option>
								{templates.map((t) => (
									<option key={t.id} value={t.id}>
										{t.name} ({t.pageSizePreset})
									</option>
								))}
							</Select>

							<Select label="Master Customer" required value={customerId} onChange={(e) => setCustomerId(e.target.value)}>
								<option value="">Select customer...</option>
								{customers.map((c) => (
									<option key={c.id} value={c.id}>
										{c.customerCode} — {c.fullName}
									</option>
								))}
							</Select>

							<Input label="Issue Date" type="date" required value={issueDate} onChange={(e) => setIssueDate(e.target.value)} />
							<Input label="Due Date" type="date" value={dueDate} onChange={(e) => setDueDate(e.target.value)} />

							<Select label="Invoice Currency" value={invoiceCurrency} onChange={(e) => handleInvoiceCurrencyChange(e.target.value)}>
								{currencies.map((c) => (
									<option key={c.code} value={c.code}>
										{c.code} — {c.name} ({c.symbol})
									</option>
								))}
							</Select>
						</div>

						{rules?.numbering.allowManualOverride ? (
							<Input
								label="Invoice Number (Manual Override Enabled)"
								placeholder={liveInvoiceNumber}
								value={manualNumber}
								onChange={(e) => setManualNumber(e.target.value)}
							/>
						) : (
							<div className="rounded-xl bg-[#EEF6FF] border border-[#DBEAFE] px-3.5 py-2.5 flex items-center justify-between text-xs">
								<span className="text-slate-600">Auto-generated number (per Template Rule):</span>
								<span className="font-mono font-bold text-[#1D4ED8]">{liveInvoiceNumber}</span>
							</div>
						)}
					</Card>

					{/* Dynamic Custom Fields from Template Rules */}
					{rules && rules.customFields.length > 0 && (
						<Card className="p-5 space-y-3">
							<div className="flex items-center justify-between">
								<h2 className="text-sm font-bold text-[#172554]">Template Custom Fields</h2>
								<Badge variant="blue">Governed by Template</Badge>
							</div>
							<div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
								{rules.customFields.map((cf) => (
									<Input
										key={cf.key}
										label={cf.label}
										type={cf.type === "number" ? "number" : cf.type === "date" ? "date" : "text"}
										required={cf.required}
										value={customFields[cf.key] ?? cf.defaultValue ?? ""}
										onChange={(e) => setCustomFields({ ...customFields, [cf.key]: e.target.value })}
									/>
								))}
							</div>
						</Card>
					)}

					{/* Line Items */}
					<Card className="p-5 space-y-3">
						<div className="flex items-center justify-between">
							<h2 className="text-sm font-bold text-[#172554]">Line Items</h2>
							<Button
								type="button"
								variant="secondary"
								size="sm"
								onClick={() =>
									setItems([
										...items,
										{
											productId: null,
											productCode: `ITEM-${items.length + 1}`,
											productName: "",
											description: "",
											unitOfMeasurement: "pcs",
											quantity: 1,
											unitPrice: 0,
											discountAmount: 0,
											taxRate: rules?.financials.defaultTaxRate ?? 0,
										},
									])
								}
							>
								<Plus className="h-3.5 w-3.5" /> Add Row
							</Button>
						</div>

						<div className="space-y-3">
							{items.map((item, idx) => (
								<div key={idx} className="p-3.5 rounded-xl bg-[#EEF6FF]/60 border border-[#DBEAFE] space-y-3">
									<div className="grid grid-cols-1 sm:grid-cols-12 gap-2.5 items-end">
										<div className="sm:col-span-5">
											<Select
												label="Pick Master Product (Optional)"
												value={item.productId || ""}
												onChange={(e) => handleProductPick(idx, e.target.value)}
											>
												<option value="">Custom item...</option>
												{products.map((p) => (
													<option key={p.id} value={p.id}>
														{p.productCode} — {p.name} ({formatCurrencyCode(p.basePrice, p.currency)})
													</option>
												))}
											</Select>
										</div>
										<div className="sm:col-span-5">
											<Input
												label="Item Name"
												required
												value={item.productName}
												onChange={(e) => setItems(items.map((r, i) => (i === idx ? { ...r, productName: e.target.value } : r)))}
											/>
										</div>
										<div className="sm:col-span-2 flex justify-end">
											<Button
												type="button"
												variant="ghost"
												size="sm"
												disabled={items.length <= 1}
												onClick={() => setItems(items.filter((_, i) => i !== idx))}
												className="text-rose-600"
											>
												<Trash2 className="h-4 w-4" />
											</Button>
										</div>
									</div>

									<div className="grid grid-cols-2 sm:grid-cols-5 gap-2.5">
										<Input
											label="UoM"
											required
											value={item.unitOfMeasurement}
											onChange={(e) => setItems(items.map((r, i) => (i === idx ? { ...r, unitOfMeasurement: e.target.value } : r)))}
										/>
										<Input
											label="Qty"
											type="number"
											step="0.01"
											min="0.01"
											required
											value={item.quantity}
											onChange={(e) => setItems(items.map((r, i) => (i === idx ? { ...r, quantity: Number(e.target.value) } : r)))}
										/>
										<Input
											label={`Unit Price (${currency})`}
											type="number"
											step={priceStep}
											min="0"
											required
											value={item.unitPrice}
											onChange={(e) =>
												setItems(
													items.map((r, i) =>
														i === idx
															? {
																	...r,
																	unitPrice: Number(e.target.value),
																	sourceCurrency: currency,
																	sourceUnitPrice: Number(e.target.value),
																	exchangeRateApplied: 1,
																}
															: r,
													),
												)
											}
										/>
										{rules?.financials.allowItemDiscount !== false && (
											<Input
												label="Discount %"
												type="number"
												step="0.01"
												min="0"
												max="100"
												value={item.discountAmount}
												onChange={(e) => setItems(items.map((r, i) => (i === idx ? { ...r, discountAmount: Number(e.target.value) } : r)))}
											/>
										)}
										{rules?.financials.enableTax !== false && (
											<Input
												label="Tax %"
												type="number"
												step="0.01"
												min="0"
												max="100"
												value={item.taxRate}
												onChange={(e) => setItems(items.map((r, i) => (i === idx ? { ...r, taxRate: Number(e.target.value) } : r)))}
											/>
										)}
									</div>
								</div>
							))}
						</div>

						{/* Totals Summary */}
						<div className="pt-3 border-t border-[#DBEAFE] flex flex-col sm:flex-row sm:items-end sm:justify-between gap-4">
							{rules?.financials.allowInvoiceDiscount !== false ? (
								<div className="w-48">
									<Input
										label={`Invoice Discount (${currency})`}
										hint={`Flat ${currency} off subtotal`}
										type="number"
										step="0.01"
										min="0"
										value={discountAmount}
										onChange={(e) => setDiscountAmount(Number(e.target.value))}
									/>
								</div>
							) : (
								<div />
							)}

							<div className="w-full sm:w-64 space-y-1 text-sm">
								<div className="flex justify-between text-slate-600">
									<span>Subtotal</span>
									<span>{formatCurrencyCode(totals.subtotal, currency)}</span>
								</div>
								{totals.invDisc > 0 && (
									<div className="flex justify-between text-rose-600">
										<span>Discount</span>
										<span>-{formatCurrencyCode(totals.invDisc, currency)}</span>
									</div>
								)}
								<div className="flex justify-between text-slate-600">
									<span>Tax ({rules?.financials.taxMode || "exclusive"})</span>
									<span>{formatCurrencyCode(totals.tax, currency)}</span>
								</div>
								<div className="flex justify-between font-extrabold text-base text-[#172554] pt-1.5 border-t border-[#93C5FD]">
									<span>Total</span>
									<span>{formatCurrencyCode(totals.total, currency)}</span>
								</div>
							</div>
						</div>
					</Card>

					<Card className="p-5 grid grid-cols-1 sm:grid-cols-2 gap-4">
						<Textarea label="Notes" required={rules?.validation.requireNotes} rows={3} value={notes} onChange={(e) => setNotes(e.target.value)} />
						<Textarea
							label="Terms & Conditions"
							required={rules?.validation.requireTerms}
							rows={3}
							value={terms}
							onChange={(e) => setTerms(e.target.value)}
						/>
					</Card>
				</div>

				{/* Right: Live 1:1 Template Preview */}
				<Card className="xl:col-span-5 p-4 h-fit sticky top-6">
					<div className="flex items-center justify-between mb-3 pb-2 border-b border-[#EEF6FF]">
						<span className="text-xs font-bold uppercase tracking-wider text-[#172554]">Live Template Preview</span>
						{selectedTemplate && (
							<Badge variant="blue">
								{selectedTemplate.pageSizePreset} ({selectedTemplate.pageWidthMm}×{selectedTemplate.pageHeightMm}mm)
							</Badge>
						)}
					</div>
					<div className="overflow-auto bg-[#EEF6FF]/70 rounded-xl p-4 max-h-[75vh]">
						<FreeformCanvas
							widthMm={selectedTemplate?.pageWidthMm || 210}
							heightMm={selectedTemplate?.pageHeightMm || 297}
							layout={selectedTemplate?.layoutSchema?.elements ? selectedTemplate.layoutSchema : createDefaultLayout()}
							selectedId={null}
							onSelect={() => {}}
							onUpdateElement={() => {}}
							zoom={0.62}
							showGrid={false}
							readOnly
							previewData={{
								companyName: user?.companyName || user?.fullName,
								companyAddress: user?.companyAddress || undefined,
								companyPhone: user?.companyPhone || undefined,
								companyEmail: user?.companyEmail || user?.email,
								companyTaxId: user?.companyTaxId || undefined,
								companyLogoUrl: companyLogoObjectUrl,
								invoiceNumber: liveInvoiceNumber,
								issueDate,
								dueDate,
								status: existingStatus,
								currency,
								customerCode: selectedCustomer?.customerCode,
								customerName: selectedCustomer?.fullName,
								customerEmail: selectedCustomer?.email || undefined,
								customerPhone: selectedCustomer?.phoneNumber || undefined,
								customerAddress: selectedCustomer?.address || undefined,
								customerTaxId: selectedCustomer?.taxId || undefined,
								customerOtherInfo: selectedCustomer?.otherInformation || {},
								subtotal: totals.subtotal,
								discount: totals.invDisc,
								tax: totals.tax,
								total: totals.total,
								notes,
								terms,
								customFields,
								customFieldLabels: Object.fromEntries(
									(rules?.customFields || []).filter((cf) => cf.key.trim().length > 0).map((cf) => [cf.key.trim(), cf.label || cf.key]),
								),
								items: items.map((i) => {
									const gross = i.quantity * i.unitPrice;
									const itemDiscPct = rules?.financials.allowItemDiscount !== false ? Math.min(100, Math.max(0, i.discountAmount)) : 0;
									const itemDisc = gross * (itemDiscPct / 100);
									const net = Math.max(0, gross - itemDisc);
									const rate = rules?.financials.enableTax !== false ? Math.max(0, i.taxRate) : 0;
									const lineTotal = rate > 0 && rules?.financials.taxMode !== "inclusive" ? net + net * (rate / 100) : net;
									return {
										code: i.productCode,
										name: i.productName || "Untitled item",
										description: i.description || undefined,
										uom: i.unitOfMeasurement,
										qty: i.quantity,
										unitPrice: i.unitPrice,
										discount: itemDiscPct,
										taxRate: rate,
										total: lineTotal,
									};
								}),
							}}
						/>
					</div>
				</Card>
			</div>
		</form>
	);
};
