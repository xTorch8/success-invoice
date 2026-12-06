import React, { useRef, useState } from "react";
import {
	AlignCenter,
	AlignCenterHorizontal,
	AlignCenterVertical,
	AlignEndHorizontal,
	AlignEndVertical,
	AlignLeft,
	AlignRight,
	AlignStartHorizontal,
	AlignStartVertical,
	ArrowDown,
	ArrowUp,
	Bold,
	Copy,
	Italic,
	Lock,
	Minus,
	Plus,
	RotateCcw,
	Trash2,
	Underline,
	Unlock,
	Upload,
	X,
} from "lucide-react";
import type {
	CanvasElement,
	CustomFieldDefinition,
	ProductTableColumnConfig,
	ProductTableColumnKey,
	TableLayoutVariant,
	TemplateLayoutSchema,
} from "../../types/api";
import { AVAILABLE_PRODUCT_COLUMNS, DEFAULT_PRODUCT_COLUMNS, DYNAMIC_TOKEN_OPTIONS, isClosedShape } from "./templateDefaults";
import { templatesApi } from "../../api/endpoints";
import { Button, Input, Select, Textarea } from "../ui/Primitives";

interface StudioRightInspectorProps {
	templateId?: string;
	widthMm: number;
	heightMm: number;
	layout: TemplateLayoutSchema;
	selectedEl: CanvasElement | null;
	customFieldDefs?: CustomFieldDefinition[];
	description: string;
	onDescriptionChange: (val: string) => void;
	onUpdateElement: (id: string, patch: Partial<CanvasElement>, commit?: boolean) => void;
	onDeleteElement: (id: string) => void;
	onDuplicateElement: (el: CanvasElement) => void;
	onUpdateLayout: (patch: Partial<TemplateLayoutSchema>, commit?: boolean) => void;
}

const COLOR_SWATCHES = [
	"#172554",
	"#1D4ED8",
	"#2563EB",
	"#3B82F6",
	"#93C5FD",
	"#DBEAFE",
	"#EEF6FF",
	"#FFFFFF",
	"#0F172A",
	"#64748B",
	"#10B981",
	"#F59E0B",
	"#E11D48",
];

const TABLE_VARIANTS: Array<{ id: TableLayoutVariant; label: string }> = [
	{ id: "striped", label: "Striped (Zebra)" },
	{ id: "grid", label: "Full Grid Borders" },
	{ id: "minimal", label: "Minimal Lines" },
	{ id: "boxed", label: "Boxed Frame" },
	{ id: "compact", label: "Compact Receipt" },
];

export const StudioRightInspector: React.FC<StudioRightInspectorProps> = ({
	templateId,
	widthMm,
	heightMm,
	layout,
	selectedEl,
	customFieldDefs = [],
	description,
	onDescriptionChange,
	onUpdateElement,
	onDeleteElement,
	onDuplicateElement,
	onUpdateLayout,
}) => {
	const fileInputRef = useRef<HTMLInputElement | null>(null);
	const [uploadingImage, setUploadingImage] = useState(false);
	const [uploadError, setUploadError] = useState<string | null>(null);

	if (!selectedEl) {
		return (
			<div className="w-76 bg-white border-l border-[#DBEAFE] h-full overflow-y-auto p-4 space-y-5 shrink-0">
				<div>
					<h2 className="text-xs font-extrabold uppercase tracking-wider text-[#172554]">Document Properties</h2>
					<p className="text-[11px] text-slate-500 mt-1">
						Select any shape, image, or table on the canvas to customize colors, typography, columns, cells, borders, and alignment.
					</p>
				</div>

				<div className="space-y-2.5 border-t border-[#EEF6FF] pt-3">
					<p className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Default Theme Palette</p>
					<div className="grid grid-cols-3 gap-2">
						<label className="text-[11px] font-semibold text-[#172554]">
							Primary
							<input
								type="color"
								value={layout.theme.primaryColor}
								onChange={(e) => onUpdateLayout({ theme: { ...layout.theme, primaryColor: e.target.value } }, true)}
								className="mt-1 w-full h-9 rounded-lg border border-[#BFDBFE] cursor-pointer"
							/>
						</label>
						<label className="text-[11px] font-semibold text-[#172554]">
							Accent
							<input
								type="color"
								value={layout.theme.accentColor}
								onChange={(e) => onUpdateLayout({ theme: { ...layout.theme, accentColor: e.target.value } }, true)}
								className="mt-1 w-full h-9 rounded-lg border border-[#BFDBFE] cursor-pointer"
							/>
						</label>
						<label className="text-[11px] font-semibold text-[#172554]">
							Surface
							<input
								type="color"
								value={layout.theme.surfaceColor}
								onChange={(e) => onUpdateLayout({ theme: { ...layout.theme, surfaceColor: e.target.value } }, true)}
								className="mt-1 w-full h-9 rounded-lg border border-[#BFDBFE] cursor-pointer"
							/>
						</label>
					</div>
				</div>

				<Textarea
					label="Template Description"
					rows={3}
					placeholder="e.g. Compact A5 retail receipt with custom header"
					value={description}
					onChange={(e) => onDescriptionChange(e.target.value)}
				/>

				<div className="rounded-xl bg-[#EEF6FF] border border-[#DBEAFE] p-3.5 text-[11px] text-slate-600 space-y-1.5">
					<p className="font-bold text-[#172554]">Keyboard Shortcuts</p>
					<div className="flex justify-between">
						<span>Delete selected</span>
						<kbd className="font-mono px-1.5 bg-white rounded border border-[#BFDBFE]">Del / Backspace</kbd>
					</div>
					<div className="flex justify-between">
						<span>Undo / Redo</span>
						<kbd className="font-mono px-1.5 bg-white rounded border border-[#BFDBFE]">Ctrl+Z / Y</kbd>
					</div>
					<div className="flex justify-between">
						<span>Copy / Paste</span>
						<kbd className="font-mono px-1.5 bg-white rounded border border-[#BFDBFE]">Ctrl+C / V</kbd>
					</div>
					<div className="flex justify-between">
						<span>Duplicate</span>
						<kbd className="font-mono px-1.5 bg-white rounded border border-[#BFDBFE]">Ctrl+D</kbd>
					</div>
					<div className="flex justify-between">
						<span>Nudge 1mm / 5mm</span>
						<kbd className="font-mono px-1.5 bg-white rounded border border-[#BFDBFE]">Arrows / Shift</kbd>
					</div>
					<div className="flex justify-between">
						<span>Type in shape / text</span>
						<kbd className="font-mono px-1.5 bg-white rounded border border-[#BFDBFE]">Double-Click</kbd>
					</div>
				</div>
			</div>
		);
	}

	const patchStyle = (stylePatch: Partial<CanvasElement["style"]>) =>
		onUpdateElement(selectedEl.id, { style: { ...selectedEl.style, ...stylePatch } }, true);

	const patchProps = (propsPatch: Record<string, unknown>, commit = true) =>
		onUpdateElement(selectedEl.id, { props: { ...selectedEl.props, ...propsPatch } }, commit);

	const alignToPage = (pos: "left" | "centerH" | "right" | "top" | "middleV" | "bottom") => {
		if (selectedEl.locked) return;
		if (pos === "left") onUpdateElement(selectedEl.id, { xMm: 0 }, true);
		if (pos === "centerH") onUpdateElement(selectedEl.id, { xMm: Math.round((widthMm - selectedEl.widthMm) / 2) }, true);
		if (pos === "right") onUpdateElement(selectedEl.id, { xMm: Math.max(0, widthMm - selectedEl.widthMm) }, true);
		if (pos === "top") onUpdateElement(selectedEl.id, { yMm: 0 }, true);
		if (pos === "middleV") onUpdateElement(selectedEl.id, { yMm: Math.round((heightMm - selectedEl.heightMm) / 2) }, true);
		if (pos === "bottom") onUpdateElement(selectedEl.id, { yMm: Math.max(0, heightMm - selectedEl.heightMm) }, true);
	};

	// Upload handler for Image elements (instant Data URL + Azure Blob Storage when templateId exists)
	const handleImageFileSelect = async (e: React.ChangeEvent<HTMLInputElement>) => {
		const file = e.target.files?.[0];
		e.target.value = "";
		if (!file) return;

		setUploadError(null);
		if (!["image/png", "image/jpeg", "image/webp"].includes(file.type)) {
			setUploadError("Please select a PNG, JPG, or WEBP image.");
			return;
		}
		if (file.size > 2 * 1024 * 1024) {
			setUploadError("Image must be 2 MB or smaller.");
			return;
		}

		const dataUrl = await new Promise<string>((resolve, reject) => {
			const reader = new FileReader();
			reader.onload = () => resolve(String(reader.result || ""));
			reader.onerror = () => reject(new Error("Could not read image file."));
			reader.readAsDataURL(file);
		});

		// Apply immediate preview & fallback Data URL right away
		const basePatch: Record<string, unknown> = {
			dataUrl,
			fileName: file.name,
		};

		if (templateId) {
			setUploadingImage(true);
			try {
				const uploaded = await templatesApi.uploadAsset(templateId, file, "image");
				patchProps({
					...basePatch,
					blobPath: uploaded.blobPath,
					assetUrl: uploaded.assetUrl,
				});
			} catch {
				// Keep embedded Data URL so the user's design and PDF still work seamlessly
				patchProps(basePatch);
				setUploadError("Saved inline (cloud asset upload unavailable).");
			} finally {
				setUploadingImage(false);
			}
		} else {
			patchProps(basePatch);
		}
	};

	const isTableEl = selectedEl.type === "line_items_table" || selectedEl.type === "custom_table";
	const closedShape = isClosedShape(selectedEl.type);
	const supportsTypography =
		selectedEl.type !== "shape_line" && selectedEl.type !== "divider" && selectedEl.type !== "image" && selectedEl.type !== "logo";

	// Product Table Helpers
	const productColumns: ProductTableColumnConfig[] =
		Array.isArray(selectedEl.props.columnConfigs) && selectedEl.props.columnConfigs.length > 0
			? (selectedEl.props.columnConfigs as ProductTableColumnConfig[])
			: DEFAULT_PRODUCT_COLUMNS;

	const unusedProductColumns = AVAILABLE_PRODUCT_COLUMNS.filter((c) => !productColumns.some((active) => active.key === c.key));

	const updateProductColumns = (nextCols: ProductTableColumnConfig[]) => {
		patchProps({ columnConfigs: nextCols }, true);
	};

	const moveProductColumn = (idx: number, delta: -1 | 1) => {
		const target = idx + delta;
		if (target < 0 || target >= productColumns.length) return;
		const copy = [...productColumns];
		[copy[idx], copy[target]] = [copy[target], copy[idx]];
		updateProductColumns(copy);
	};

	const addProductColumn = (key: ProductTableColumnKey) => {
		const def = AVAILABLE_PRODUCT_COLUMNS.find((c) => c.key === key);
		if (!def) return;
		updateProductColumns([
			...productColumns,
			{
				key: def.key,
				label: def.defaultLabel,
				widthWeight: def.defaultWeight,
				align: def.defaultAlign,
			},
		]);
	};

	// Custom Table Helpers
	const customCells: string[][] =
		Array.isArray(selectedEl.props.cells) && selectedEl.props.cells.length > 0
			? (selectedEl.props.cells as string[][])
			: [
					["Column 1", "Column 2", "Column 3"],
					["Value 1", "Value 2", "Value 3"],
				];

	const updateCustomCells = (nextCells: string[][], commit = true) => {
		patchProps({ cells: nextCells }, commit);
	};

	const addCustomRow = () => {
		if (customCells.length >= 12) return;
		const colCount = customCells[0]?.length || 2;
		updateCustomCells([...customCells, Array.from({ length: colCount }, () => "")]);
	};

	const removeCustomRow = () => {
		if (customCells.length <= 1) return;
		updateCustomCells(customCells.slice(0, -1));
	};

	const addCustomCol = () => {
		const colCount = customCells[0]?.length || 2;
		if (colCount >= 8) return;
		updateCustomCells(customCells.map((row, rIdx) => [...row, rIdx === 0 ? `Col ${colCount + 1}` : ""]));
	};

	const removeCustomCol = () => {
		const colCount = customCells[0]?.length || 2;
		if (colCount <= 1) return;
		updateCustomCells(customCells.map((row) => row.slice(0, -1)));
	};

	return (
		<div className="w-76 bg-white border-l border-[#DBEAFE] h-full overflow-y-auto p-4 space-y-4 shrink-0">
			{/* Header + Quick Actions */}
			<div className="flex items-center justify-between gap-2 pb-2 border-b border-[#EEF6FF]">
				<div className="min-w-0">
					<p className="text-[10px] font-extrabold uppercase tracking-wider text-[#3B82F6]">{selectedEl.type.replace(/_/g, " ")}</p>
					<input
						type="text"
						value={selectedEl.label}
						onChange={(e) => onUpdateElement(selectedEl.id, { label: e.target.value }, false)}
						onBlur={() => onUpdateElement(selectedEl.id, { label: selectedEl.label }, true)}
						aria-label="Component label"
						className="text-sm font-bold text-[#172554] bg-transparent border-b border-transparent focus:border-[#3B82F6] focus:outline-none w-full"
					/>
				</div>
				<div className="flex items-center gap-0.5 shrink-0">
					<Button
						type="button"
						variant="ghost"
						size="sm"
						title={selectedEl.locked ? "Unlock" : "Lock"}
						onClick={() => onUpdateElement(selectedEl.id, { locked: !selectedEl.locked }, true)}
					>
						{selectedEl.locked ? <Lock className="h-3.5 w-3.5 text-amber-600" /> : <Unlock className="h-3.5 w-3.5" />}
					</Button>
					<Button type="button" variant="ghost" size="sm" title="Duplicate (Ctrl+D)" onClick={() => onDuplicateElement(selectedEl)}>
						<Copy className="h-3.5 w-3.5" />
					</Button>
					<Button
						type="button"
						variant="ghost"
						size="sm"
						title="Delete (Backspace / Delete)"
						onClick={() => onDeleteElement(selectedEl.id)}
						className="text-rose-600 hover:bg-rose-50"
					>
						<Trash2 className="h-3.5 w-3.5" />
					</Button>
				</div>
			</div>

			{/* Direct Image Uploader Section (prominent at top when Image is selected) */}
			{selectedEl.type === "image" && (
				<div className="space-y-2.5 rounded-xl bg-[#EEF6FF]/70 border border-[#DBEAFE] p-3">
					<p className="text-[10px] font-extrabold uppercase tracking-wider text-[#172554]">Image Source</p>
					<input
						ref={fileInputRef}
						type="file"
						accept="image/png,image/jpeg,image/webp"
						aria-label="Upload Image File"
						onChange={handleImageFileSelect}
						className="hidden"
					/>
					<div className="flex items-center gap-2">
						<Button type="button" size="sm" loading={uploadingImage} onClick={() => fileInputRef.current?.click()} className="flex-1">
							<Upload className="h-3.5 w-3.5" />
							{selectedEl.props.dataUrl || selectedEl.props.assetUrl ? "Replace Image" : "Upload Image"}
						</Button>
						{Boolean(selectedEl.props.dataUrl || selectedEl.props.assetUrl) && (
							<Button
								type="button"
								variant="outline"
								size="sm"
								title="Remove Image"
								onClick={() => patchProps({ dataUrl: "", assetUrl: "", blobPath: "", fileName: "" })}
							>
								<X className="h-3.5 w-3.5 text-rose-500" />
							</Button>
						)}
					</div>

					{Boolean(selectedEl.props.fileName) && <p className="text-[10px] text-slate-500 truncate">File: {String(selectedEl.props.fileName)}</p>}
					{uploadError && <p className="text-[10px] font-semibold text-rose-600">{uploadError}</p>}

					<Select
						label="Image Fit"
						value={String(selectedEl.props.objectFit || "contain")}
						onChange={(e) => patchProps({ objectFit: e.target.value })}
					>
						<option value="contain">Contain (Preserve Aspect)</option>
						<option value="cover">Cover (Crop to Fill)</option>
						<option value="fill">Stretch to Fill</option>
					</Select>
				</div>
			)}

			{/* Direct Shape Text Editor (prominent when any closed shape is selected) */}
			{closedShape && (
				<div className="space-y-1.5 rounded-xl bg-[#EEF6FF]/70 border border-[#DBEAFE] p-3">
					<Textarea
						label="Shape Text (or double-click shape)"
						rows={2}
						placeholder="Type text or {{invoice.number}} directly inside this shape..."
						value={String(selectedEl.props.text || "")}
						onChange={(e) => patchProps({ text: e.target.value }, true)}
					/>
					<p className="text-[10px] text-slate-500">
						Supports tokens like {"{{invoice.number}}"}, {"{{company.name}}"}, {"{{customer.fullName}}"}.
					</p>
				</div>
			)}

			{/* Customizable Product Table Designer */}
			{selectedEl.type === "line_items_table" && (
				<div className="space-y-3 rounded-xl bg-[#EEF6FF]/70 border border-[#DBEAFE] p-3">
					<p className="text-[10px] font-extrabold uppercase tracking-wider text-[#172554]">Product Table Layout & Columns</p>

					<Select
						label="Table Layout Style"
						value={String(selectedEl.props.layoutVariant || "striped")}
						onChange={(e) => patchProps({ layoutVariant: e.target.value as TableLayoutVariant })}
					>
						{TABLE_VARIANTS.map((v) => (
							<option key={v.id} value={v.id}>
								{v.label}
							</option>
						))}
					</Select>

					<label className="flex items-center gap-2 text-xs font-semibold text-[#172554]">
						<input type="checkbox" checked={selectedEl.props.showHeader !== false} onChange={(e) => patchProps({ showHeader: e.target.checked })} />
						Show column header row
					</label>

					<div className="space-y-1.5">
						<div className="flex items-center justify-between">
							<span className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Columns ({productColumns.length})</span>
							<button
								type="button"
								onClick={() => updateProductColumns(DEFAULT_PRODUCT_COLUMNS)}
								className="text-[10px] font-semibold text-[#2563EB] hover:underline cursor-pointer"
							>
								Reset Defaults
							</button>
						</div>

						<div className="space-y-1.5 max-h-56 overflow-y-auto pr-0.5">
							{productColumns.map((col, idx) => (
								<div key={col.key} className="rounded-lg bg-white border border-[#DBEAFE] p-2 space-y-1.5">
									<div className="flex items-center justify-between gap-1">
										<span className="text-[10px] font-mono font-bold text-[#2563EB] bg-[#EEF6FF] px-1.5 py-0.5 rounded">{col.key}</span>
										<div className="flex items-center gap-0.5">
											<button
												type="button"
												title="Move column up"
												disabled={idx === 0}
												onClick={() => moveProductColumn(idx, -1)}
												className="p-1 rounded hover:bg-[#EEF6FF] text-slate-500 disabled:opacity-30 cursor-pointer"
											>
												<ArrowUp className="h-3 w-3" />
											</button>
											<button
												type="button"
												title="Move column down"
												disabled={idx === productColumns.length - 1}
												onClick={() => moveProductColumn(idx, 1)}
												className="p-1 rounded hover:bg-[#EEF6FF] text-slate-500 disabled:opacity-30 cursor-pointer"
											>
												<ArrowDown className="h-3 w-3" />
											</button>
											<button
												type="button"
												title="Remove column"
												disabled={productColumns.length <= 1}
												onClick={() => updateProductColumns(productColumns.filter((_, i) => i !== idx))}
												className="p-1 rounded hover:bg-rose-50 text-rose-500 disabled:opacity-30 cursor-pointer"
											>
												<X className="h-3 w-3" />
											</button>
										</div>
									</div>

									<div className="grid grid-cols-12 gap-1.5 items-center">
										<input
											type="text"
											aria-label={`${col.key} column header`}
											value={col.label}
											onChange={(e) => {
												const next = [...productColumns];
												next[idx] = { ...col, label: e.target.value };
												updateProductColumns(next);
											}}
											className="col-span-6 rounded-md border border-[#BFDBFE] px-1.5 py-1 text-[11px] text-[#172554]"
											placeholder="Header"
										/>
										<input
											type="number"
											step="0.2"
											min={0.5}
											max={8}
											title="Width Weight"
											aria-label={`${col.key} column width`}
											value={col.widthWeight}
											onChange={(e) => {
												const next = [...productColumns];
												next[idx] = { ...col, widthWeight: Math.max(0.5, Number(e.target.value) || 1) };
												updateProductColumns(next);
											}}
											className="col-span-3 rounded-md border border-[#BFDBFE] px-1.5 py-1 text-[11px] font-mono text-[#172554]"
										/>
										<select
											aria-label={`${col.key} column align`}
											value={col.align}
											onChange={(e) => {
												const next = [...productColumns];
												next[idx] = { ...col, align: e.target.value as "left" | "center" | "right" };
												updateProductColumns(next);
											}}
											className="col-span-3 rounded-md border border-[#BFDBFE] px-1 py-1 text-[10px] text-[#172554] bg-white"
										>
											<option value="left">L</option>
											<option value="center">C</option>
											<option value="right">R</option>
										</select>
									</div>
								</div>
							))}
						</div>

						{unusedProductColumns.length > 0 && (
							<select
								aria-label="Add Product Column"
								value=""
								onChange={(e) => {
									if (e.target.value) addProductColumn(e.target.value as ProductTableColumnKey);
								}}
								className="w-full rounded-xl border border-[#3B82F6] bg-white px-2.5 py-1.5 text-xs font-semibold text-[#1D4ED8] cursor-pointer"
							>
								<option value="">+ Add Column...</option>
								{unusedProductColumns.map((col) => (
									<option key={col.key} value={col.key}>
										+ {col.defaultLabel} ({col.key})
									</option>
								))}
							</select>
						)}
					</div>
				</div>
			)}

			{/* From-Scratch Custom Table Designer */}
			{selectedEl.type === "custom_table" && (
				<div className="space-y-3 rounded-xl bg-[#EEF6FF]/70 border border-[#DBEAFE] p-3">
					<div className="flex items-center justify-between">
						<p className="text-[10px] font-extrabold uppercase tracking-wider text-[#172554]">
							Custom Table ({customCells.length}×{customCells[0]?.length || 0})
						</p>
						<label className="flex items-center gap-1.5 text-[11px] font-semibold text-[#172554]">
							<input
								type="checkbox"
								checked={selectedEl.props.hasHeaderRow !== false}
								onChange={(e) => patchProps({ hasHeaderRow: e.target.checked })}
							/>
							Header Row
						</label>
					</div>

					<div className="grid grid-cols-2 gap-1.5">
						<div className="flex items-center gap-1">
							<Button type="button" variant="outline" size="sm" onClick={addCustomRow} className="flex-1 text-[11px] px-2">
								<Plus className="h-3 w-3" /> Row
							</Button>
							<Button
								type="button"
								variant="outline"
								size="sm"
								onClick={removeCustomRow}
								disabled={customCells.length <= 1}
								title="Remove last row"
								className="px-2"
							>
								<Minus className="h-3 w-3" />
							</Button>
						</div>
						<div className="flex items-center gap-1">
							<Button type="button" variant="outline" size="sm" onClick={addCustomCol} className="flex-1 text-[11px] px-2">
								<Plus className="h-3 w-3" /> Col
							</Button>
							<Button
								type="button"
								variant="outline"
								size="sm"
								onClick={removeCustomCol}
								disabled={(customCells[0]?.length || 1) <= 1}
								title="Remove last column"
								className="px-2"
							>
								<Minus className="h-3 w-3" />
							</Button>
						</div>
					</div>

					<div className="space-y-1.5 max-h-56 overflow-y-auto">
						{customCells.map((row, rIdx) => (
							<div key={rIdx} className="flex gap-1">
								{row.map((cell, cIdx) => (
									<input
										key={`${rIdx}-${cIdx}`}
										type="text"
										aria-label={`Row ${rIdx + 1} Col ${cIdx + 1}`}
										value={cell}
										onChange={(e) => {
											const next = customCells.map((r, ri) => (ri === rIdx ? r.map((v, ci) => (ci === cIdx ? e.target.value : v)) : r));
											updateCustomCells(next, true);
										}}
										placeholder={`R${rIdx + 1}C${cIdx + 1}`}
										className={`min-w-0 flex-1 rounded-md border px-1.5 py-1 text-[11px] ${
											selectedEl.props.hasHeaderRow !== false && rIdx === 0
												? "border-[#3B82F6] bg-[#DBEAFE]/50 font-bold text-[#172554]"
												: "border-[#BFDBFE] bg-white text-slate-700"
										}`}
									/>
								))}
							</div>
						))}
					</div>
					<p className="text-[10px] text-slate-500">
						Cells support live tokens like {"{{invoice.number}}"} or {"{{customer.fullName}}"}.
					</p>
				</div>
			)}

			{/* Align to Page (draw.io / Canva style) */}
			<div className="space-y-1.5">
				<p className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Align to Page</p>
				<div className="grid grid-cols-6 gap-1">
					{[
						{ id: "left", icon: AlignStartVertical, title: "Align Left" },
						{ id: "centerH", icon: AlignCenterVertical, title: "Center Horizontally" },
						{ id: "right", icon: AlignEndVertical, title: "Align Right" },
						{ id: "top", icon: AlignStartHorizontal, title: "Align Top" },
						{ id: "middleV", icon: AlignCenterHorizontal, title: "Center Vertically" },
						{ id: "bottom", icon: AlignEndHorizontal, title: "Align Bottom" },
					].map(({ id, icon: Icon, title }) => (
						<button
							key={id}
							type="button"
							title={title}
							onClick={() => alignToPage(id as "left" | "centerH" | "right" | "top" | "middleV" | "bottom")}
							className="p-1.5 rounded-lg border border-[#DBEAFE] bg-[#EEF6FF]/50 hover:bg-[#DBEAFE] text-[#172554] flex items-center justify-center cursor-pointer"
						>
							<Icon className="h-3.5 w-3.5" />
						</button>
					))}
				</div>
			</div>

			{/* Position, Size & Rotation */}
			<div className="space-y-2 border-t border-[#EEF6FF] pt-3">
				<p className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Transform (mm)</p>
				<div className="grid grid-cols-2 gap-2">
					<Input
						label="X"
						type="number"
						value={selectedEl.xMm}
						onChange={(e) => onUpdateElement(selectedEl.id, { xMm: Number(e.target.value) }, true)}
					/>
					<Input
						label="Y"
						type="number"
						value={selectedEl.yMm}
						onChange={(e) => onUpdateElement(selectedEl.id, { yMm: Number(e.target.value) }, true)}
					/>
					<Input
						label="Width"
						type="number"
						min={2}
						value={selectedEl.widthMm}
						onChange={(e) => onUpdateElement(selectedEl.id, { widthMm: Math.max(2, Number(e.target.value)) }, true)}
					/>
					<Input
						label="Height"
						type="number"
						min={2}
						value={selectedEl.heightMm}
						onChange={(e) => onUpdateElement(selectedEl.id, { heightMm: Math.max(2, Number(e.target.value)) }, true)}
					/>
				</div>
				<div className="flex items-end gap-2">
					<div className="flex-1">
						<Input
							label="Rotation (°)"
							type="number"
							min={0}
							max={359}
							value={selectedEl.rotationDeg ?? 0}
							onChange={(e) => onUpdateElement(selectedEl.id, { rotationDeg: ((Number(e.target.value) % 360) + 360) % 360 }, true)}
						/>
					</div>
					<Button
						type="button"
						variant="outline"
						size="sm"
						title="Reset rotation"
						onClick={() => onUpdateElement(selectedEl.id, { rotationDeg: 0 }, true)}
					>
						<RotateCcw className="h-3.5 w-3.5" />
					</Button>
				</div>
			</div>

			{/* Colors, Border & Effects */}
			<div className="space-y-2.5 border-t border-[#EEF6FF] pt-3">
				<p className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Fill, Border & Effects</p>

				{isTableEl ? (
					<div className="grid grid-cols-2 gap-2">
						<label className="text-[10px] font-semibold text-[#172554]">
							Header Bg
							<input
								type="color"
								value={selectedEl.style.headerBgColor || layout.theme.primaryColor}
								onChange={(e) => patchStyle({ headerBgColor: e.target.value })}
								className="mt-1 w-full h-8 rounded-lg border border-[#BFDBFE] cursor-pointer"
							/>
						</label>
						<label className="text-[10px] font-semibold text-[#172554]">
							Header Text
							<input
								type="color"
								value={selectedEl.style.headerTextColor || "#FFFFFF"}
								onChange={(e) => patchStyle({ headerTextColor: e.target.value })}
								className="mt-1 w-full h-8 rounded-lg border border-[#BFDBFE] cursor-pointer"
							/>
						</label>
						<label className="text-[10px] font-semibold text-[#172554]">
							Row Tint
							<input
								type="color"
								value={selectedEl.style.zebraBgColor || layout.theme.surfaceColor}
								onChange={(e) => patchStyle({ zebraBgColor: e.target.value })}
								className="mt-1 w-full h-8 rounded-lg border border-[#BFDBFE] cursor-pointer"
							/>
						</label>
						<label className="text-[10px] font-semibold text-[#172554]">
							Grid / Border
							<input
								type="color"
								value={selectedEl.style.borderColor && selectedEl.style.borderColor !== "transparent" ? selectedEl.style.borderColor : "#DBEAFE"}
								onChange={(e) => patchStyle({ borderColor: e.target.value })}
								className="mt-1 w-full h-8 rounded-lg border border-[#BFDBFE] cursor-pointer"
							/>
						</label>
					</div>
				) : (
					<>
						<div className="grid grid-cols-3 gap-2">
							<label className="text-[10px] font-semibold text-[#172554]">
								Fill
								<input
									type="color"
									value={
										selectedEl.style.backgroundColor && selectedEl.style.backgroundColor !== "transparent"
											? selectedEl.style.backgroundColor
											: "#EEF6FF"
									}
									onChange={(e) => patchStyle({ backgroundColor: e.target.value })}
									className="mt-1 w-full h-8 rounded-lg border border-[#BFDBFE] cursor-pointer"
								/>
							</label>
							<label className="text-[10px] font-semibold text-[#172554]">
								Border
								<input
									type="color"
									value={selectedEl.style.borderColor && selectedEl.style.borderColor !== "transparent" ? selectedEl.style.borderColor : "#3B82F6"}
									onChange={(e) => patchStyle({ borderColor: e.target.value })}
									className="mt-1 w-full h-8 rounded-lg border border-[#BFDBFE] cursor-pointer"
								/>
							</label>
							<label className="text-[10px] font-semibold text-[#172554]">
								Text
								<input
									type="color"
									value={selectedEl.style.fontColor || layout.theme.primaryColor}
									onChange={(e) => patchStyle({ fontColor: e.target.value })}
									className="mt-1 w-full h-8 rounded-lg border border-[#BFDBFE] cursor-pointer"
								/>
							</label>
						</div>

						{/* Quick Fill Swatches */}
						<div className="flex flex-wrap gap-1">
							{COLOR_SWATCHES.map((hex) => (
								<button
									key={hex}
									type="button"
									title={`Set fill ${hex}`}
									onClick={() => patchStyle({ backgroundColor: hex })}
									className="h-5 w-5 rounded-full border border-slate-300 cursor-pointer hover:scale-110 transition-transform"
									style={{ backgroundColor: hex }}
								/>
							))}
						</div>

						<div className="flex items-center justify-between text-xs">
							<label className="flex items-center gap-1.5 text-slate-600">
								<input
									type="checkbox"
									checked={!selectedEl.style.backgroundColor || selectedEl.style.backgroundColor === "transparent"}
									onChange={(e) => patchStyle({ backgroundColor: e.target.checked ? "transparent" : "#EEF6FF" })}
								/>
								No fill
							</label>
							<label className="flex items-center gap-1.5 text-slate-600">
								<input type="checkbox" checked={Boolean(selectedEl.style.shadow)} onChange={(e) => patchStyle({ shadow: e.target.checked })} />
								Shadow
							</label>
						</div>
					</>
				)}

				<div className="grid grid-cols-3 gap-2">
					<Input
						label="Border pt"
						type="number"
						step="0.5"
						min={0}
						max={10}
						value={selectedEl.style.borderWidthPt ?? 0}
						onChange={(e) => patchStyle({ borderWidthPt: Number(e.target.value) })}
					/>
					<Select
						label="Style"
						value={selectedEl.style.borderStyle || "solid"}
						onChange={(e) => patchStyle({ borderStyle: e.target.value as "solid" | "dashed" | "dotted" })}
					>
						<option value="solid">Solid</option>
						<option value="dashed">Dashed</option>
						<option value="dotted">Dotted</option>
					</Select>
					<Input
						label="Radius mm"
						type="number"
						min={0}
						max={50}
						value={selectedEl.style.borderRadiusMm ?? 0}
						onChange={(e) => patchStyle({ borderRadiusMm: Number(e.target.value) })}
					/>
				</div>

				<div className="space-y-1">
					<div className="flex justify-between text-[11px] text-slate-600">
						<span>Opacity</span>
						<span className="font-mono">{selectedEl.style.opacity ?? 100}%</span>
					</div>
					<input
						type="range"
						min={5}
						max={100}
						value={selectedEl.style.opacity ?? 100}
						onChange={(e) => patchStyle({ opacity: Number(e.target.value) })}
						className="w-full accent-[#2563EB]"
					/>
				</div>
			</div>

			{/* Typography (now enabled for ALL closed shapes + text + tables + data blocks!) */}
			{supportsTypography && (
				<div className="space-y-2.5 border-t border-[#EEF6FF] pt-3">
					<p className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Typography</p>

					<div className="grid grid-cols-2 gap-2">
						<Select label="Font" value={selectedEl.style.fontFamily || "Inter"} onChange={(e) => patchStyle({ fontFamily: e.target.value })}>
							<option value="Inter">Inter (Sans)</option>
							<option value="Georgia, serif">Georgia (Serif)</option>
							<option value="'Courier New', monospace">Courier (Mono)</option>
							<option value="Arial, sans-serif">Arial</option>
						</Select>
						<Input
							label="Size (pt)"
							type="number"
							min={6}
							max={48}
							value={selectedEl.style.fontSizePt ?? 9.5}
							onChange={(e) => patchStyle({ fontSizePt: Number(e.target.value) })}
						/>
					</div>

					<div className="flex items-center justify-between gap-1">
						<div className="inline-flex rounded-lg border border-[#DBEAFE] overflow-hidden">
							<button
								type="button"
								title="Bold"
								onClick={() => patchStyle({ fontWeight: selectedEl.style.fontWeight === "bold" ? "normal" : "bold" })}
								className={`p-1.5 cursor-pointer ${selectedEl.style.fontWeight === "bold" ? "bg-[#2563EB] text-white" : "bg-white text-[#172554] hover:bg-[#EEF6FF]"}`}
							>
								<Bold className="h-3.5 w-3.5" />
							</button>
							<button
								type="button"
								title="Italic"
								onClick={() => patchStyle({ fontStyle: selectedEl.style.fontStyle === "italic" ? "normal" : "italic" })}
								className={`p-1.5 cursor-pointer ${selectedEl.style.fontStyle === "italic" ? "bg-[#2563EB] text-white" : "bg-white text-[#172554] hover:bg-[#EEF6FF]"}`}
							>
								<Italic className="h-3.5 w-3.5" />
							</button>
							<button
								type="button"
								title="Underline"
								onClick={() => patchStyle({ textDecoration: selectedEl.style.textDecoration === "underline" ? "none" : "underline" })}
								className={`p-1.5 cursor-pointer ${selectedEl.style.textDecoration === "underline" ? "bg-[#2563EB] text-white" : "bg-white text-[#172554] hover:bg-[#EEF6FF]"}`}
							>
								<Underline className="h-3.5 w-3.5" />
							</button>
						</div>

						<div className="inline-flex rounded-lg border border-[#DBEAFE] overflow-hidden">
							{(
								[
									["left", AlignLeft],
									["center", AlignCenter],
									["right", AlignRight],
								] as const
							).map(([align, Icon]) => (
								<button
									key={align}
									type="button"
									title={`Align ${align}`}
									onClick={() => patchStyle({ textAlign: align })}
									className={`p-1.5 cursor-pointer ${
										(selectedEl.style.textAlign || (closedShape ? "center" : "left")) === align
											? "bg-[#2563EB] text-white"
											: "bg-white text-[#172554] hover:bg-[#EEF6FF]"
									}`}
								>
									<Icon className="h-3.5 w-3.5" />
								</button>
							))}
						</div>
					</div>
				</div>
			)}

			{/* Other Element-Specific Content */}
			<div className="space-y-2.5 border-t border-[#EEF6FF] pt-3">
				{selectedEl.type === "shape_line" && (
					<div className="grid grid-cols-2 gap-2">
						<Select
							label="Direction"
							value={String(selectedEl.props.orientation || "horizontal")}
							onChange={(e) => {
								const nextOri = e.target.value;
								onUpdateElement(
									selectedEl.id,
									{
										widthMm: nextOri === "vertical" ? 4 : Math.max(40, selectedEl.heightMm),
										heightMm: nextOri === "vertical" ? Math.max(40, selectedEl.widthMm) : 4,
										props: { ...selectedEl.props, orientation: nextOri },
									},
									true,
								);
							}}
						>
							<option value="horizontal">Horizontal</option>
							<option value="vertical">Vertical</option>
						</Select>
						<Select
							label="Line Style"
							value={String(selectedEl.props.lineStyle || "solid")}
							onChange={(e) => patchProps({ lineStyle: e.target.value })}
						>
							<option value="solid">Solid</option>
							<option value="dashed">Dashed</option>
						</Select>
					</div>
				)}

				{selectedEl.type === "customer_info" && (
					<Input
						label="Section Heading"
						value={String(selectedEl.props.heading || "Bill To")}
						onChange={(e) => patchProps({ heading: e.target.value })}
					/>
				)}

				{selectedEl.type === "invoice_meta" && (
					<Input label="Header Title" value={String(selectedEl.props.title || "INVOICE")} onChange={(e) => patchProps({ title: e.target.value })} />
				)}

				{selectedEl.type === "payment_info" && (
					<Textarea
						label="Payment Instructions"
						rows={3}
						value={String(selectedEl.props.text || "")}
						onChange={(e) => patchProps({ text: e.target.value })}
					/>
				)}

				{selectedEl.type === "signature" && (
					<Input
						label="Signature Caption"
						value={String(selectedEl.props.label || "Authorized Signature")}
						onChange={(e) => patchProps({ label: e.target.value })}
					/>
				)}

				{selectedEl.type === "custom_text" && (
					<Textarea
						label="Text Content (double-click on canvas)"
						rows={3}
						value={String(selectedEl.props.text || "")}
						onChange={(e) => patchProps({ text: e.target.value })}
					/>
				)}

				{selectedEl.type === "dynamic_field" && (
					<>
						<Input
							label="Field Label"
							hint="Optional small heading displayed above the live value"
							value={String(selectedEl.props.label || "")}
							onChange={(e) => patchProps({ label: e.target.value })}
						/>
						<Select
							label="Live Data Token"
							hint="Automatically replaced with real customer, company, custom field, or invoice data when generating PDFs"
							value={String(selectedEl.props.token || "{{customer.fullName}}")}
							onChange={(e) => patchProps({ token: e.target.value })}
						>
							<optgroup label="Standard Fields">
								{DYNAMIC_TOKEN_OPTIONS.map((opt) => (
									<option key={opt.token} value={opt.token}>
										{opt.label}
									</option>
								))}
							</optgroup>
							{customFieldDefs.length > 0 && (
								<optgroup label="Template Custom Fields">
									{customFieldDefs
										.filter((cf) => cf.key.trim().length > 0)
										.map((cf) => (
											<option key={`custom.${cf.key}`} value={`{{custom.${cf.key.trim()}}}`}>
												Custom: {cf.label || cf.key}
											</option>
										))}
								</optgroup>
							)}
						</Select>
					</>
				)}
			</div>
		</div>
	);
};
