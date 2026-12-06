import React, { useRef, useState } from "react";
import { ArrowDownToLine, ArrowUpToLine, Copy, ImagePlus, Lock, RotateCw, Trash2, Unlock } from "lucide-react";
import type { CanvasElement, PageMargins, ProductTableColumnConfig, TableLayoutVariant, TemplateLayoutSchema } from "../../types/api";
import { DEFAULT_PRODUCT_COLUMNS, isClosedShape } from "./templateDefaults";
import { formatCurrencyCode } from "../../utils/currency";

const PX_PER_MM_BASE = 3.2;

export interface InvoicePreviewData {
	companyName?: string;
	companyAddress?: string;
	companyPhone?: string;
	companyEmail?: string;
	companyTaxId?: string;
	companyLogoUrl?: string | null;
	invoiceNumber?: string;
	issueDate?: string;
	dueDate?: string;
	status?: string;
	currency?: string;
	customerCode?: string;
	customerName?: string;
	customerEmail?: string;
	customerPhone?: string;
	customerAddress?: string;
	customerTaxId?: string;
	customerOtherInfo?: Record<string, string>;
	subtotal?: number;
	discount?: number;
	tax?: number;
	total?: number;
	notes?: string;
	terms?: string;
	customFields?: Record<string, string>;
	customFieldLabels?: Record<string, string>;
	items?: Array<{
		code: string;
		name: string;
		description?: string;
		uom: string;
		qty: number;
		unitPrice: number;
		discount?: number;
		taxRate?: number;
		total: number;
	}>;
}

interface FreeformCanvasProps {
	widthMm: number;
	heightMm: number;
	margins?: PageMargins;
	layout: TemplateLayoutSchema;
	selectedId: string | null;
	selectedIds?: string[];
	onSelect: (id: string | null, additive?: boolean) => void;
	onUpdateElement: (id: string, patch: Partial<CanvasElement>, commitHistory?: boolean) => void;
	onDeleteElement?: (id: string) => void;
	onDuplicateElement?: (el: CanvasElement) => void;
	onDropPaletteItem?: (paletteId: string, xMm: number, yMm: number) => void;
	zoom: number;
	showGrid: boolean;
	showRulers?: boolean;
	showMargins?: boolean;
	snapToGrid?: boolean;
	readOnly?: boolean;
	previewData?: InvoicePreviewData;
}

type HandleMode = "move" | "rotate" | "resize-nw" | "resize-n" | "resize-ne" | "resize-e" | "resize-se" | "resize-s" | "resize-sw" | "resize-w";

interface SnapGuides {
	verticalMm: number[];
	horizontalMm: number[];
}

const SHAPE_POLYGONS: Record<string, string> = {
	shape_triangle: "50,3 97,97 3,97",
	shape_diamond: "50,3 97,50 50,97 3,50",
	shape_pentagon: "50,3 97,38 79,97 21,97 3,38",
	shape_hexagon: "25,3 75,3 97,50 75,97 25,97 3,50",
	shape_star: "50,3 62,36 97,36 69,58 79,95 50,72 21,95 31,58 3,36 38,36",
	shape_parallelogram: "16,4 97,4 84,96 3,96",
	shape_arrow_right: "3,25 65,25 65,4 97,50 65,96 65,75 3,75",
	shape_callout: "3,4 97,4 97,78 34,78 18,96 20,78 3,78",
};

export const FreeformCanvas: React.FC<FreeformCanvasProps> = ({
	widthMm,
	heightMm,
	margins,
	layout,
	selectedId,
	selectedIds,
	onSelect,
	onUpdateElement,
	onDeleteElement,
	onDuplicateElement,
	onDropPaletteItem,
	zoom,
	showGrid,
	showRulers = false,
	showMargins = false,
	snapToGrid = true,
	readOnly = false,
	previewData,
}) => {
	const pxPerMm = PX_PER_MM_BASE * zoom;
	const gridStep = layout.gridSnapMm || 2;
	const isCompact = widthMm <= 110;
	const paperRef = useRef<HTMLDivElement | null>(null);

	const activeSelection = selectedIds && selectedIds.length > 0 ? selectedIds : selectedId ? [selectedId] : [];
	const primarySelectedEl = layout.elements.find((e) => e.id === selectedId) || null;

	const [dragState, setDragState] = useState<{
		id: string;
		mode: HandleMode;
		startX: number;
		startY: number;
		origX: number;
		origY: number;
		origW: number;
		origH: number;
		centerPxX: number;
		centerPxY: number;
	} | null>(null);

	const [guides, setGuides] = useState<SnapGuides>({ verticalMm: [], horizontalMm: [] });
	const [editingTextId, setEditingTextId] = useState<string | null>(null);
	const [contextMenu, setContextMenu] = useState<{ x: number; y: number; elementId: string } | null>(null);
	const [isDragOver, setIsDragOver] = useState(false);

	const data = {
		companyName: previewData?.companyName || "Success Studio LLC",
		companyAddress: previewData?.companyAddress || "",
		companyPhone: previewData?.companyPhone || "",
		companyEmail: previewData?.companyEmail || "billing@successstudio.com",
		companyTaxId: previewData?.companyTaxId || "",
		companyLogoUrl: previewData?.companyLogoUrl || null,
		invoiceNumber: previewData?.invoiceNumber || "INV/2026/12/0001",
		issueDate: previewData?.issueDate || "2026-12-01",
		dueDate: previewData?.dueDate || "2026-12-15",
		status: previewData?.status || "Draft",
		currency: previewData?.currency || "USD",
		customerCode: previewData?.customerCode || "CUST-001",
		customerName: previewData?.customerName || "Acme Corporation",
		customerEmail: previewData?.customerEmail || "ap@acme.com",
		customerPhone: previewData?.customerPhone || "+1 555-0192",
		customerAddress: previewData?.customerAddress || "450 Market St, Suite 200",
		customerTaxId: previewData?.customerTaxId || "",
		customerOtherInfo: previewData?.customerOtherInfo || {},
		subtotal: previewData?.subtotal ?? 1200,
		discount: previewData?.discount ?? 0,
		tax: previewData?.tax ?? 120,
		total: previewData?.total ?? 1320,
		notes: previewData?.notes ?? "Thank you for your business!",
		terms: previewData?.terms ?? "Payment due within 14 days.",
		customFields: previewData?.customFields || {},
		customFieldLabels: previewData?.customFieldLabels || {},
		items: previewData?.items || [
			{
				code: "PRD-01",
				name: "UI/UX Design Package",
				description: "Brand & responsive UI kit",
				uom: "pkg",
				qty: 1,
				unitPrice: 800,
				discount: 0,
				taxRate: 10,
				total: 880,
			},
			{
				code: "PRD-02",
				name: "Frontend Implementation",
				description: "React + TypeScript build",
				uom: "hr",
				qty: 4,
				unitPrice: 100,
				discount: 0,
				taxRate: 10,
				total: 440,
			},
		],
	};

	const snapScalar = (v: number) => (snapToGrid ? Math.round(v / gridStep) * gridStep : Math.round(v * 2) / 2);

	const computeMagneticMove = (movingId: string, rawX: number, rawY: number, w: number, h: number) => {
		const threshold = 2.0;
		const vTargets = [0, widthMm / 2, widthMm];
		const hTargets = [0, heightMm / 2, heightMm];
		if (margins) {
			vTargets.push(margins.left, widthMm - margins.right);
			hTargets.push(margins.top, heightMm - margins.bottom);
		}

		for (const other of layout.elements) {
			if (other.id === movingId || !other.visible) continue;
			vTargets.push(other.xMm, other.xMm + other.widthMm / 2, other.xMm + other.widthMm);
			hTargets.push(other.yMm, other.yMm + other.heightMm / 2, other.yMm + other.heightMm);
		}

		let bestX = snapScalar(rawX);
		let bestY = snapScalar(rawY);
		const vGuides: number[] = [];
		const hGuides: number[] = [];

		const xChecks = [0, w / 2, w];
		let minDx = threshold + 1;
		for (const edgeOffset of xChecks) {
			const candidateEdge = rawX + edgeOffset;
			for (const target of vTargets) {
				const diff = Math.abs(candidateEdge - target);
				if (diff <= threshold && diff < minDx) {
					minDx = diff;
					bestX = target - edgeOffset;
					vGuides.length = 0;
					vGuides.push(target);
				}
			}
		}

		const yChecks = [0, h / 2, h];
		let minDy = threshold + 1;
		for (const edgeOffset of yChecks) {
			const candidateEdge = rawY + edgeOffset;
			for (const target of hTargets) {
				const diff = Math.abs(candidateEdge - target);
				if (diff <= threshold && diff < minDy) {
					minDy = diff;
					bestY = target - edgeOffset;
					hGuides.length = 0;
					hGuides.push(target);
				}
			}
		}

		return {
			x: Math.max(0, Math.min(widthMm - w, Math.round(bestX * 10) / 10)),
			y: Math.max(0, Math.min(heightMm - h, Math.round(bestY * 10) / 10)),
			vGuides,
			hGuides,
		};
	};

	const handlePointerDown = (e: React.PointerEvent, el: CanvasElement, mode: HandleMode) => {
		if (readOnly || e.button !== 0) return;
		if (editingTextId === el.id) return;
		e.stopPropagation();
		setContextMenu(null);
		onSelect(el.id, e.shiftKey);

		if (el.locked) return;

		const rect = paperRef.current?.getBoundingClientRect();
		const centerPxX = rect ? rect.left + (el.xMm + el.widthMm / 2) * pxPerMm : 0;
		const centerPxY = rect ? rect.top + (el.yMm + el.heightMm / 2) * pxPerMm : 0;

		(e.currentTarget as HTMLElement).setPointerCapture?.(e.pointerId);
		setDragState({
			id: el.id,
			mode,
			startX: e.clientX,
			startY: e.clientY,
			origX: el.xMm,
			origY: el.yMm,
			origW: el.widthMm,
			origH: el.heightMm,
			centerPxX,
			centerPxY,
		});
	};

	const handlePointerMove = (e: React.PointerEvent) => {
		if (!dragState || readOnly) return;

		if (dragState.mode === "rotate") {
			const angleRad = Math.atan2(e.clientY - dragState.centerPxY, e.clientX - dragState.centerPxX);
			let deg = Math.round((angleRad * 180) / Math.PI + 90);
			if (deg < 0) deg += 360;
			if (e.shiftKey) deg = Math.round(deg / 15) * 15;
			else if (deg % 90 < 4 || deg % 90 > 86) deg = Math.round(deg / 90) * 90;
			onUpdateElement(dragState.id, { rotationDeg: deg % 360 }, false);
			return;
		}

		const dxMm = (e.clientX - dragState.startX) / pxPerMm;
		const dyMm = (e.clientY - dragState.startY) / pxPerMm;

		if (dragState.mode === "move") {
			const snapped = computeMagneticMove(dragState.id, dragState.origX + dxMm, dragState.origY + dyMm, dragState.origW, dragState.origH);
			setGuides({ verticalMm: snapped.vGuides, horizontalMm: snapped.hGuides });
			onUpdateElement(dragState.id, { xMm: snapped.x, yMm: snapped.y }, false);
			return;
		}

		let nextX = dragState.origX;
		let nextY = dragState.origY;
		let nextW = dragState.origW;
		let nextH = dragState.origH;
		const minW = 4;
		const minH = 2;

		if (dragState.mode.includes("e")) {
			nextW = Math.max(minW, Math.min(widthMm - dragState.origX, snapScalar(dragState.origW + dxMm)));
		}
		if (dragState.mode.includes("s")) {
			nextH = Math.max(minH, Math.min(heightMm - dragState.origY, snapScalar(dragState.origH + dyMm)));
		}
		if (dragState.mode.includes("w")) {
			const proposedX = Math.max(0, Math.min(dragState.origX + dragState.origW - minW, snapScalar(dragState.origX + dxMm)));
			nextW = dragState.origW + (dragState.origX - proposedX);
			nextX = proposedX;
		}
		if (dragState.mode.includes("n")) {
			const proposedY = Math.max(0, Math.min(dragState.origY + dragState.origH - minH, snapScalar(dragState.origY + dyMm)));
			nextH = dragState.origH + (dragState.origY - proposedY);
			nextY = proposedY;
		}

		onUpdateElement(dragState.id, { xMm: nextX, yMm: nextY, widthMm: nextW, heightMm: nextH }, false);
	};

	const handlePointerUp = () => {
		if (dragState) {
			const el = layout.elements.find((x) => x.id === dragState.id);
			if (el) {
				onUpdateElement(el.id, { xMm: el.xMm, yMm: el.yMm, widthMm: el.widthMm, heightMm: el.heightMm, rotationDeg: el.rotationDeg }, true);
			}
			setDragState(null);
			setGuides({ verticalMm: [], horizontalMm: [] });
		}
	};

	const handleDrop = (e: React.DragEvent) => {
		if (readOnly) return;
		e.preventDefault();
		setIsDragOver(false);
		const paletteId = e.dataTransfer.getData("application/x-si-palette-id");
		if (!paletteId || !onDropPaletteItem || !paperRef.current) return;

		const rect = paperRef.current.getBoundingClientRect();
		const xMm = Math.max(0, Math.round((e.clientX - rect.left) / pxPerMm));
		const yMm = Math.max(0, Math.round((e.clientY - rect.top) / pxPerMm));
		onDropPaletteItem(paletteId, xMm, yMm);
	};

	const resolveTokens = (raw: string, resolveCustomValues = true): string => {
		if (!raw) return "";
		const map = new Map<string, string>([
			["invoice.number", data.invoiceNumber],
			["invoice.issuedate", data.issueDate],
			["invoice.date", data.issueDate],
			["invoice.duedate", data.dueDate],
			["invoice.status", data.status],
			["invoice.subtotal", formatCurrencyCode(data.subtotal, data.currency)],
			["invoice.discount", formatCurrencyCode(data.discount, data.currency)],
			["invoice.tax", formatCurrencyCode(data.tax, data.currency)],
			["invoice.total", formatCurrencyCode(data.total, data.currency)],
			["company.name", data.companyName],
			["company.address", data.companyAddress],
			["company.phone", data.companyPhone],
			["company.email", data.companyEmail],
			["company.taxid", data.companyTaxId],
			["user.name", data.companyName],
			["user.fullname", data.companyName],
			["user.address", data.companyAddress],
			["user.phone", data.companyPhone],
			["user.email", data.companyEmail],
			["customer.fullname", data.customerName],
			["customer.name", data.customerName],
			["customer.customercode", data.customerCode],
			["customer.code", data.customerCode],
			["customer.email", data.customerEmail],
			["customer.phonenumber", data.customerPhone],
			["customer.phone", data.customerPhone],
			["customer.address", data.customerAddress],
			["customer.taxid", data.customerTaxId],
		]);

		for (const [k, v] of Object.entries(data.customerOtherInfo)) {
			map.set(`customer.other.${k.trim().toLowerCase()}`, v);
		}
		if (resolveCustomValues) {
			for (const [k, v] of Object.entries(data.customFields)) {
				const resolvedVal = resolveTokens(v, false);
				map.set(`custom.${k.trim().toLowerCase()}`, resolvedVal);
				const lbl = data.customFieldLabels[k];
				if (lbl && lbl.trim()) {
					map.set(`custom.${lbl.trim().toLowerCase()}`, resolvedVal);
				}
			}
		}

		return raw.replace(/\{\{\s*([^{}]+?)\s*\}\}/g, (match, tokenName: string) => {
			const key = tokenName.trim().toLowerCase();
			return map.has(key) ? map.get(key)! : match;
		});
	};

	const getEditablePropKey = (type: CanvasElement["type"]): string | null => {
		if (isClosedShape(type) || type === "custom_text" || type === "payment_info") return "text";
		if (type === "invoice_meta") return "title";
		if (type === "customer_info") return "heading";
		if (type === "signature") return "label";
		return null;
	};

	const renderShapeTextOverlay = (el: CanvasElement, fontSizePx: number | undefined, fontWeight: number | undefined) => {
		const primary = layout.theme.primaryColor || "#172554";
		const textVal = String(el.props.text ?? "");
		const isEditing = !readOnly && editingTextId === el.id;

		if (isEditing) {
			return (
				<div className="absolute inset-0 flex items-center justify-center p-1.5 z-10">
					<textarea
						autoFocus
						placeholder="Type shape text..."
						value={textVal}
						onChange={(e) => onUpdateElement(el.id, { props: { ...el.props, text: e.target.value } }, false)}
						onBlur={() => {
							onUpdateElement(el.id, { props: { ...el.props } }, true);
							setEditingTextId(null);
						}}
						onKeyDown={(e) => {
							if (e.key === "Escape") setEditingTextId(null);
						}}
						onClick={(e) => e.stopPropagation()}
						className="w-full h-full resize-none bg-white/90 text-[#172554] text-center p-1 rounded border border-[#2563EB] focus:outline-none"
						style={{
							fontSize: fontSizePx ? `${fontSizePx}px` : `${9.5 * zoom}px`,
							fontWeight,
							textAlign: el.style.textAlign || "center",
						}}
					/>
				</div>
			);
		}

		if (!textVal.trim()) return null;

		return (
			<div
				className="absolute inset-0 flex items-center justify-center p-1.5 pointer-events-none overflow-hidden"
				style={{
					color: el.style.fontColor || primary,
					fontFamily: el.style.fontFamily || layout.theme.fontFamily || "Inter, sans-serif",
					fontSize: fontSizePx ? `${fontSizePx}px` : `${9.5 * zoom}px`,
					fontWeight,
					fontStyle: el.style.fontStyle || undefined,
					textDecoration: el.style.textDecoration || undefined,
					textAlign: el.style.textAlign || "center",
				}}
			>
				<span className="w-full whitespace-pre-wrap break-words leading-tight">{resolveTokens(textVal)}</span>
			</div>
		);
	};

	const renderInnerElement = (el: CanvasElement) => {
		const primary = layout.theme.primaryColor || "#172554";
		const accent = layout.theme.accentColor || "#3B82F6";
		const surface = layout.theme.surfaceColor || "#EEF6FF";

		const bg = el.style.backgroundColor && el.style.backgroundColor !== "transparent" ? el.style.backgroundColor : undefined;
		const borderW = el.style.borderWidthPt ?? 0;
		const borderC = el.style.borderColor && el.style.borderColor !== "transparent" ? el.style.borderColor : undefined;
		const borderStyle = el.style.borderStyle || "solid";
		const paddingPx = (el.style.paddingMm ?? 0) * pxPerMm;
		const fontSizePx = el.style.fontSizePt ? el.style.fontSizePt * 1.15 * zoom : undefined;
		const fontWeight = el.style.fontWeight === "bold" ? 700 : el.style.fontWeight === "semibold" ? 600 : undefined;
		const opacity = (el.style.opacity ?? 100) / 100;

		const baseBoxStyle: React.CSSProperties = {
			backgroundColor: bg,
			border: borderW > 0 && borderC ? `${borderW * zoom}px ${borderStyle} ${borderC}` : undefined,
			borderRadius: el.style.borderRadiusMm ? `${el.style.borderRadiusMm * pxPerMm}px` : undefined,
			padding: paddingPx > 0 ? `${paddingPx}px` : undefined,
			boxShadow: el.style.shadow ? "0 4px 12px rgba(23,37,84,0.10)" : undefined,
			textAlign: el.style.textAlign || undefined,
			fontFamily: el.style.fontFamily || layout.theme.fontFamily || "Inter, sans-serif",
			color: el.style.fontColor || undefined,
			fontSize: fontSizePx ? `${fontSizePx}px` : undefined,
			fontWeight,
			fontStyle: el.style.fontStyle || undefined,
			textDecoration: el.style.textDecoration || undefined,
			opacity,
		};

		// Closed shapes with direct inline text support!
		if (el.type === "shape_rect" || el.type === "shape_badge_pill") {
			return (
				<div className="relative h-full w-full">
					<div
						className="h-full w-full"
						style={{
							backgroundColor: bg ?? "transparent",
							border: borderW > 0 ? `${Math.max(1, borderW * zoom)}px ${borderStyle} ${borderC || accent}` : undefined,
							borderRadius: el.type === "shape_badge_pill" ? "9999px" : `${(el.style.borderRadiusMm ?? 0) * pxPerMm}px`,
							boxShadow: el.style.shadow ? "0 6px 16px rgba(23,37,84,0.12)" : undefined,
							opacity,
						}}
					/>
					{renderShapeTextOverlay(el, fontSizePx, fontWeight)}
				</div>
			);
		}

		if (el.type === "shape_circle") {
			return (
				<div className="relative h-full w-full">
					<div
						className="h-full w-full rounded-full"
						style={{
							backgroundColor: bg ?? "transparent",
							border: borderW > 0 ? `${Math.max(1, borderW * zoom)}px ${borderStyle} ${borderC || accent}` : undefined,
							boxShadow: el.style.shadow ? "0 6px 16px rgba(23,37,84,0.12)" : undefined,
							opacity,
						}}
					/>
					{renderShapeTextOverlay(el, fontSizePx, fontWeight)}
				</div>
			);
		}

		if (el.type in SHAPE_POLYGONS) {
			return (
				<div className="relative h-full w-full">
					<svg viewBox="0 0 100 100" preserveAspectRatio="none" className="h-full w-full" style={{ opacity }}>
						<polygon
							points={SHAPE_POLYGONS[el.type]}
							fill={bg ?? "none"}
							stroke={borderW > 0 ? borderC || accent : "none"}
							strokeWidth={borderW > 0 ? Math.max(2, borderW * 2) : 0}
							strokeDasharray={borderStyle === "dashed" ? "6,4" : borderStyle === "dotted" ? "2,3" : undefined}
						/>
					</svg>
					{renderShapeTextOverlay(el, fontSizePx, fontWeight)}
				</div>
			);
		}

		// Inline editor for non-shape text elements
		const editProp = getEditablePropKey(el.type);
		if (!readOnly && editingTextId === el.id && editProp) {
			return (
				<textarea
					autoFocus
					value={String(el.props[editProp] ?? "")}
					onChange={(e) => onUpdateElement(el.id, { props: { ...el.props, [editProp]: e.target.value } }, false)}
					onBlur={() => {
						onUpdateElement(el.id, { props: { ...el.props } }, true);
						setEditingTextId(null);
					}}
					onKeyDown={(e) => {
						if (e.key === "Escape") setEditingTextId(null);
					}}
					onClick={(e) => e.stopPropagation()}
					className="h-full w-full resize-none bg-white/95 text-[#172554] p-1 focus:outline-none border border-[#2563EB] rounded"
					style={{
						fontSize: fontSizePx ? `${fontSizePx}px` : `${10 * zoom}px`,
						textAlign: el.style.textAlign || "left",
						fontWeight,
					}}
				/>
			);
		}

		switch (el.type) {
			case "shape_line": {
				const isVertical = el.props.orientation === "vertical";
				const isDashed = el.props.lineStyle === "dashed";
				const strokeColor = borderC || el.style.fontColor || primary;
				const thickness = Math.max(1, (borderW || 1.5) * zoom);
				return (
					<div className="h-full w-full flex items-center justify-center" style={{ opacity }}>
						{isVertical ? (
							<div style={{ height: "100%", borderLeft: `${thickness}px ${isDashed ? "dashed" : "solid"} ${strokeColor}` }} />
						) : (
							<div style={{ width: "100%", borderTop: `${thickness}px ${isDashed ? "dashed" : "solid"} ${strokeColor}` }} />
						)}
					</div>
				);
			}

			case "image": {
				const rawSrc = String(el.props.dataUrl || el.props.assetUrl || "").trim();
				const isSafeImgSrc = /^data:image\/(png|jpeg|jpg|webp);base64,/i.test(rawSrc) || rawSrc.startsWith("/api/v1/") || rawSrc.startsWith("blob:");
				const imgSrc = isSafeImgSrc ? rawSrc : "";
				const fit = String(el.props.objectFit || "contain") as "contain" | "cover" | "fill";
				return (
					<div className="h-full w-full overflow-hidden flex items-center justify-center" style={baseBoxStyle}>
						{imgSrc ? (
							<img src={imgSrc} alt={el.label} className="h-full w-full pointer-events-none" style={{ objectFit: fit }} />
						) : (
							<div className="h-full w-full flex flex-col items-center justify-center gap-1 rounded border-2 border-dashed border-[#93C5FD] bg-[#EEF6FF]/70 text-[9px] font-bold text-[#1D4ED8] px-2 text-center">
								<ImagePlus className="h-4 w-4 text-[#3B82F6]" />
								<span>{readOnly ? "" : "Upload Image (Right Panel)"}</span>
							</div>
						)}
					</div>
				);
			}

			case "logo": {
				const justify = el.style.textAlign === "center" ? "justify-center" : el.style.textAlign === "right" ? "justify-end" : "justify-start";
				return (
					<div className={`h-full w-full flex items-center ${justify}`} style={baseBoxStyle}>
						{data.companyLogoUrl ? (
							<img src={data.companyLogoUrl} alt="Company Logo" className="max-h-full max-w-full object-contain pointer-events-none" />
						) : (
							<div className="h-full w-full flex items-center justify-center rounded border border-dashed border-[#93C5FD] bg-[#EEF6FF]/70 text-[9px] font-bold text-[#1D4ED8] px-1 text-center">
								{readOnly ? data.companyName : "LOGO (Upload in Settings)"}
							</div>
						)}
					</div>
				);
			}

			case "company_info":
				return (
					<div className="h-full w-full leading-tight space-y-0.5" style={{ ...baseBoxStyle, textAlign: el.style.textAlign || "left" }}>
						<p
							className="font-extrabold"
							style={{ color: el.style.fontColor || primary, fontSize: fontSizePx ? `${fontSizePx + 2}px` : `${11 * zoom}px` }}
						>
							{data.companyName}
						</p>
						{data.companyAddress && (
							<p className="text-slate-600 whitespace-pre-line" style={{ fontSize: `${8.5 * zoom}px` }}>
								{data.companyAddress}
							</p>
						)}
						{data.companyPhone && (
							<p className="text-slate-600" style={{ fontSize: `${8.5 * zoom}px` }}>
								{data.companyPhone}
							</p>
						)}
						<p className="text-slate-500" style={{ fontSize: `${8.5 * zoom}px` }}>
							{data.companyEmail}
						</p>
						{data.companyTaxId && (
							<p className="text-slate-500" style={{ fontSize: `${7.5 * zoom}px` }}>
								Tax ID: {data.companyTaxId}
							</p>
						)}
					</div>
				);

			case "invoice_meta":
				return (
					<div className="h-full w-full leading-tight space-y-0.5" style={{ ...baseBoxStyle, textAlign: el.style.textAlign || "right" }}>
						<p
							className="font-extrabold tracking-wide"
							style={{ color: el.style.fontColor || accent, fontSize: `${(isCompact ? 11.5 : 14.5) * zoom}px` }}
						>
							{String(el.props.title || "INVOICE")}
						</p>
						<p className="font-bold" style={{ color: primary, fontSize: `${10 * zoom}px` }}>
							{data.invoiceNumber}
						</p>
						<p className="text-slate-600" style={{ fontSize: `${8.5 * zoom}px` }}>
							Issued: {data.issueDate} • Due: {data.dueDate}
						</p>
						<p className="font-semibold" style={{ color: accent, fontSize: `${8.5 * zoom}px` }}>
							Status: {data.status}
						</p>
					</div>
				);

			case "customer_info":
				return (
					<div
						className="h-full w-full leading-tight space-y-0.5"
						style={{
							backgroundColor: bg || surface,
							border: `${Math.max(0.75, borderW) * zoom}px ${borderStyle} ${borderC || "#BFDBFE"}`,
							borderRadius: `${(el.style.borderRadiusMm ?? 2) * pxPerMm}px`,
							padding: `${(el.style.paddingMm ?? 2.5) * pxPerMm}px`,
							textAlign: el.style.textAlign || "left",
							boxShadow: el.style.shadow ? "0 4px 12px rgba(23,37,84,0.08)" : undefined,
							opacity,
						}}
					>
						<p className="font-bold uppercase tracking-wider" style={{ color: accent, fontSize: `${8 * zoom}px` }}>
							{String(el.props.heading || "Bill To")}
						</p>
						<p className="font-bold" style={{ color: el.style.fontColor || primary, fontSize: `${9.8 * zoom}px` }}>
							{data.customerName} ({data.customerCode})
						</p>
						{data.customerEmail && (
							<p className="text-slate-600" style={{ fontSize: `${8.5 * zoom}px` }}>
								{data.customerEmail}
							</p>
						)}
						{data.customerPhone && (
							<p className="text-slate-600" style={{ fontSize: `${8.5 * zoom}px` }}>
								{data.customerPhone}
							</p>
						)}
						{data.customerAddress && (
							<p className="text-slate-600" style={{ fontSize: `${8.5 * zoom}px` }}>
								{data.customerAddress}
							</p>
						)}
					</div>
				);

			case "line_items_table": {
				const cols: ProductTableColumnConfig[] =
					Array.isArray(el.props.columnConfigs) && el.props.columnConfigs.length > 0
						? (el.props.columnConfigs as ProductTableColumnConfig[])
						: isCompact
							? [
									{ key: "name", label: "Item", widthWeight: 3, align: "left" },
									{ key: "qty", label: "Qty", widthWeight: 1, align: "right" },
									{ key: "total", label: "Total", widthWeight: 1.8, align: "right" },
								]
							: DEFAULT_PRODUCT_COLUMNS;

				const variant = (el.props.layoutVariant as TableLayoutVariant) || "striped";
				const showHeader = el.props.showHeader !== false;
				const hdrBg = el.style.headerBgColor || primary;
				const hdrTxt = el.style.headerTextColor || "#FFFFFF";
				const zebra = el.style.zebraBgColor || surface;
				const tblBorder = borderC || "#DBEAFE";
				const totalWeight = cols.reduce((s, c) => s + Math.max(0.5, c.widthWeight), 0);
				const padClass = variant === "compact" ? "px-1 py-0.5" : "px-1.5 py-1";

				return (
					<div
						className="w-full h-full overflow-hidden"
						style={{
							fontSize: `${(el.style.fontSizePt ? el.style.fontSizePt * 1.05 : 8.5) * zoom}px`,
							opacity,
							border: variant === "boxed" ? `1px solid ${tblBorder}` : undefined,
							borderRadius: variant === "boxed" ? `${(el.style.borderRadiusMm ?? 2) * pxPerMm}px` : undefined,
						}}
					>
						<table className="w-full border-collapse table-fixed">
							{showHeader && (
								<thead>
									<tr
										style={{
											backgroundColor: variant === "minimal" ? "transparent" : hdrBg,
											color: variant === "minimal" ? hdrBg : hdrTxt,
											borderBottom: variant === "minimal" ? `1.5px solid ${hdrBg}` : undefined,
										}}
									>
										{cols.map((col) => (
											<th
												key={col.key}
												className={`${padClass} font-bold truncate`}
												style={{
													width: `${(Math.max(0.5, col.widthWeight) / totalWeight) * 100}%`,
													textAlign: col.align,
													border: variant === "grid" ? `1px solid ${tblBorder}` : undefined,
												}}
											>
												{col.label}
											</th>
										))}
									</tr>
								</thead>
							)}
							<tbody>
								{data.items.map((item, rIdx) => (
									<tr
										key={`${item.code}-${rIdx}`}
										style={{
											backgroundColor: (variant === "striped" || variant === "boxed") && rIdx % 2 === 1 ? zebra : "#FFFFFF",
											borderBottom: variant === "minimal" ? `1px solid ${tblBorder}` : undefined,
										}}
									>
										{cols.map((col) => {
											const val =
												col.key === "rowNumber"
													? String(rIdx + 1)
													: col.key === "code"
														? item.code
														: col.key === "name"
															? item.name
															: col.key === "description"
																? item.description || "-"
																: col.key === "uom"
																	? item.uom
																	: col.key === "qty"
																		? String(item.qty)
																		: col.key === "unitPrice"
																			? formatCurrencyCode(item.unitPrice, data.currency)
																			: col.key === "discount"
																				? item.discount
																					? `${item.discount}%`
																					: "-"
																				: col.key === "taxRate"
																					? `${item.taxRate ?? 0}%`
																					: formatCurrencyCode(item.total, data.currency);
											return (
												<td
													key={col.key}
													className={`${padClass} truncate ${col.key === "name" || col.key === "total" ? "font-semibold" : ""}`}
													style={{
														textAlign: col.align,
														border: variant === "grid" ? `1px solid ${tblBorder}` : undefined,
													}}
												>
													{val}
												</td>
											);
										})}
									</tr>
								))}
							</tbody>
						</table>
					</div>
				);
			}

			case "custom_table": {
				const cells = Array.isArray(el.props.cells)
					? (el.props.cells as string[][])
					: [
							["Col 1", "Col 2"],
							["", ""],
						];
				const hasHeader = el.props.hasHeaderRow !== false;
				const hdrBg = el.style.headerBgColor || accent;
				const hdrTxt = el.style.headerTextColor || "#FFFFFF";
				const zebra = el.style.zebraBgColor || surface;
				const tblBorder = borderC || "#BFDBFE";

				return (
					<div className="w-full h-full overflow-hidden" style={{ fontSize: `${8.5 * zoom}px`, opacity }}>
						<table className="w-full h-full border-collapse table-fixed">
							<tbody>
								{cells.map((row, rIdx) => {
									const isHdr = hasHeader && rIdx === 0;
									return (
										<tr
											key={rIdx}
											style={{
												backgroundColor: isHdr ? hdrBg : rIdx % 2 === 0 ? zebra : "#FFFFFF",
												color: isHdr ? hdrTxt : el.style.fontColor || primary,
											}}
										>
											{row.map((cellText, cIdx) => (
												<td key={cIdx} className={`px-1.5 py-1 truncate ${isHdr ? "font-bold" : ""}`} style={{ border: `1px solid ${tblBorder}` }}>
													{resolveTokens(cellText)}
												</td>
											))}
										</tr>
									);
								})}
							</tbody>
						</table>
					</div>
				);
			}

			case "totals_summary":
				return (
					<div
						className="h-full w-full space-y-0.5"
						style={{
							backgroundColor: bg || surface,
							border: `${Math.max(0.75, borderW) * zoom}px ${borderStyle} ${borderC || "#BFDBFE"}`,
							borderRadius: `${(el.style.borderRadiusMm ?? 2) * pxPerMm}px`,
							padding: `${(el.style.paddingMm ?? 2.5) * pxPerMm}px`,
							fontSize: `${9 * zoom}px`,
							opacity,
						}}
					>
						<div className="flex justify-between">
							<span>Subtotal</span>
							<span>{formatCurrencyCode(data.subtotal, data.currency)}</span>
						</div>
						{data.discount > 0 && (
							<div className="flex justify-between text-rose-600">
								<span>Discount</span>
								<span>-{formatCurrencyCode(data.discount, data.currency)}</span>
							</div>
						)}
						<div className="flex justify-between">
							<span>Tax</span>
							<span>{formatCurrencyCode(data.tax, data.currency)}</span>
						</div>
						<div className="flex justify-between font-extrabold pt-1 border-t" style={{ color: el.style.fontColor || primary, borderColor: accent }}>
							<span>Total</span>
							<span>{formatCurrencyCode(data.total, data.currency)}</span>
						</div>
					</div>
				);

			case "custom_fields": {
				const entries = Object.entries(data.customFields).filter(([, v]) => Boolean(v && v.trim()));
				return (
					<div
						className="h-full w-full rounded"
						style={{ backgroundColor: bg || surface, padding: `${(el.style.paddingMm ?? 2) * pxPerMm}px`, fontSize: `${8.5 * zoom}px`, opacity }}
					>
						<p className="font-bold" style={{ color: el.style.fontColor || primary }}>
							Additional Details
						</p>
						{entries.length > 0 ? (
							entries.map(([k, v]) => (
								<p key={k} className="truncate">
									<strong>{data.customFieldLabels[k] || k}:</strong> {resolveTokens(v, false)}
								</p>
							))
						) : (
							<p className="text-slate-500">Custom template fields</p>
						)}
					</div>
				);
			}

			case "payment_info":
				return (
					<div
						className="h-full w-full rounded"
						style={{ backgroundColor: bg || surface, padding: `${(el.style.paddingMm ?? 2) * pxPerMm}px`, fontSize: `${8.5 * zoom}px`, opacity }}
					>
						<p className="font-bold" style={{ color: el.style.fontColor || primary }}>
							Payment Information
						</p>
						<p className="text-slate-600 whitespace-pre-line">{resolveTokens(String(el.props.text || "Bank transfer details"))}</p>
					</div>
				);

			case "notes_terms":
				return (
					<div className="h-full w-full space-y-1" style={{ ...baseBoxStyle, fontSize: `${8.5 * zoom}px` }}>
						{data.notes && (
							<div>
								<p className="font-bold" style={{ color: el.style.fontColor || primary }}>
									Notes
								</p>
								<p className="text-slate-600">{data.notes}</p>
							</div>
						)}
						{data.terms && (
							<div>
								<p className="font-bold" style={{ color: el.style.fontColor || primary }}>
									Terms & Conditions
								</p>
								<p className="text-slate-500">{data.terms}</p>
							</div>
						)}
					</div>
				);

			case "signature":
				return (
					<div className="h-full flex flex-col justify-end text-center" style={{ opacity }}>
						<div className="border-t pt-1 text-slate-600" style={{ borderColor: el.style.fontColor || primary, fontSize: `${8 * zoom}px` }}>
							{String(el.props.label || "Authorized Signature")}
						</div>
					</div>
				);

			case "custom_text":
				return (
					<div
						className="h-full w-full whitespace-pre-wrap"
						style={{ ...baseBoxStyle, color: el.style.fontColor || primary, fontSize: fontSizePx ? `${fontSizePx}px` : `${10 * zoom}px` }}
					>
						{resolveTokens(String(el.props.text || "Double-click to edit text"))}
					</div>
				);

			case "dynamic_field":
				return (
					<div className="h-full w-full leading-tight" style={baseBoxStyle}>
						{Boolean(el.props.label) && (
							<p className="font-bold uppercase text-slate-500" style={{ fontSize: `${7.5 * zoom}px` }}>
								{String(el.props.label)}
							</p>
						)}
						<p
							className="font-semibold"
							style={{ color: el.style.fontColor || primary, fontSize: fontSizePx ? `${fontSizePx}px` : `${9.5 * zoom}px` }}
						>
							{resolveTokens(String(el.props.token || ""))}
						</p>
					</div>
				);

			case "divider":
				return (
					<div className="w-full h-full flex items-center" style={{ opacity }}>
						<div
							className="w-full"
							style={{ borderTop: `${Math.max(1, (borderW || 1) * zoom)}px ${borderStyle} ${borderC || el.style.fontColor || "#93C5FD"}` }}
						/>
					</div>
				);
		}
	};

	const paperBgColor = layout.canvasBackgroundColor || "#FFFFFF";
	const paperBackground =
		layout.canvasBackgroundType === "gradient"
			? `linear-gradient(${layout.canvasGradientAngle ?? 135}deg, ${paperBgColor}, ${layout.canvasGradientEndColor || "#DBEAFE"})`
			: undefined;

	const gridOverlayBg =
		showGrid && !readOnly
			? `linear-gradient(to right, rgba(59,130,246,0.14) 1px, transparent 1px), linear-gradient(to bottom, rgba(59,130,246,0.14) 1px, transparent 1px)`
			: undefined;

	const combinedBgImage = [gridOverlayBg, paperBackground].filter(Boolean).join(", ") || undefined;
	const combinedBgSize = gridOverlayBg ? `${gridStep * pxPerMm * 2}px ${gridStep * pxPerMm * 2}px, 100% 100%` : undefined;

	const rulerSizePx = showRulers && !readOnly ? 20 : 0;
	const xTicks = Array.from({ length: Math.floor(widthMm / 10) + 1 }, (_, i) => i * 10);
	const yTicks = Array.from({ length: Math.floor(heightMm / 10) + 1 }, (_, i) => i * 10);
	const contextEl = contextMenu ? layout.elements.find((e) => e.id === contextMenu.elementId) : null;

	return (
		<div className="relative inline-block mx-auto" style={{ paddingLeft: rulerSizePx, paddingTop: rulerSizePx }} onClick={() => setContextMenu(null)}>
			{showRulers && !readOnly && (
				<>
					<div
						className="absolute top-0 left-0 bg-[#EEF6FF] border-r border-b border-[#BFDBFE] text-[8px] font-bold text-[#1E40AF] flex items-center justify-center"
						style={{ width: rulerSizePx, height: rulerSizePx }}
					>
						mm
					</div>
					<div
						className="absolute top-0 bg-white/95 border-b border-[#BFDBFE] overflow-hidden select-none"
						style={{ left: rulerSizePx, width: widthMm * pxPerMm, height: rulerSizePx }}
					>
						{primarySelectedEl && (
							<div
								className="absolute top-0 bottom-0 bg-[#93C5FD]/45"
								style={{ left: primarySelectedEl.xMm * pxPerMm, width: primarySelectedEl.widthMm * pxPerMm }}
							/>
						)}
						{xTicks.map((mm) => (
							<div
								key={mm}
								className="absolute bottom-0 border-l border-slate-300 text-[8px] text-slate-500 pl-0.5 leading-none"
								style={{ left: mm * pxPerMm, height: mm % 20 === 0 ? 14 : 7 }}
							>
								{mm % 20 === 0 ? mm : ""}
							</div>
						))}
					</div>
					<div
						className="absolute left-0 bg-white/95 border-r border-[#BFDBFE] overflow-hidden select-none"
						style={{ top: rulerSizePx, height: heightMm * pxPerMm, width: rulerSizePx }}
					>
						{primarySelectedEl && (
							<div
								className="absolute left-0 right-0 bg-[#93C5FD]/45"
								style={{ top: primarySelectedEl.yMm * pxPerMm, height: primarySelectedEl.heightMm * pxPerMm }}
							/>
						)}
						{yTicks.map((mm) => (
							<div
								key={mm}
								className="absolute right-0 border-t border-slate-300 text-[7px] text-slate-500 pt-0.5 leading-none"
								style={{ top: mm * pxPerMm, width: mm % 20 === 0 ? 16 : 7 }}
							>
								{mm % 20 === 0 && mm > 0 ? mm : ""}
							</div>
						))}
					</div>
				</>
			)}

			<div
				ref={paperRef}
				data-testid="freeform-canvas-paper"
				onClick={() => {
					if (!readOnly) {
						onSelect(null);
						setEditingTextId(null);
						setContextMenu(null);
					}
				}}
				onPointerMove={handlePointerMove}
				onPointerUp={handlePointerUp}
				onDragOver={(e) => {
					if (!readOnly) {
						e.preventDefault();
						setIsDragOver(true);
					}
				}}
				onDragLeave={() => setIsDragOver(false)}
				onDrop={handleDrop}
				className={`relative shadow-2xl select-none transition-shadow ${isDragOver ? "ring-4 ring-[#3B82F6]/50" : ""}`}
				style={{
					width: `${widthMm * pxPerMm}px`,
					height: `${heightMm * pxPerMm}px`,
					backgroundColor: paperBgColor,
					backgroundImage: combinedBgImage,
					backgroundSize: combinedBgSize,
					border:
						layout.canvasBorderWidthPt && layout.canvasBorderColor && layout.canvasBorderColor !== "transparent"
							? `${layout.canvasBorderWidthPt * zoom}px solid ${layout.canvasBorderColor}`
							: "1px solid #BFDBFE",
				}}
			>
				{showMargins && !readOnly && margins && (
					<div
						className="absolute pointer-events-none border border-dashed border-[#60A5FA]/70"
						style={{
							left: margins.left * pxPerMm,
							top: margins.top * pxPerMm,
							right: margins.right * pxPerMm,
							bottom: margins.bottom * pxPerMm,
						}}
					/>
				)}

				{!readOnly &&
					guides.verticalMm.map((xMm, idx) => (
						<div
							key={`vg-${idx}`}
							className="absolute top-0 bottom-0 w-px bg-fuchsia-500 pointer-events-none z-[999]"
							style={{ left: xMm * pxPerMm }}
						/>
					))}
				{!readOnly &&
					guides.horizontalMm.map((yMm, idx) => (
						<div
							key={`hg-${idx}`}
							className="absolute left-0 right-0 h-px bg-fuchsia-500 pointer-events-none z-[999]"
							style={{ top: yMm * pxPerMm }}
						/>
					))}

				{!readOnly && layout.elements.length === 0 && (
					<div className="absolute inset-0 flex flex-col items-center justify-center text-center p-8 pointer-events-none">
						<div className="rounded-2xl border-2 border-dashed border-[#93C5FD] bg-[#EEF6FF]/70 px-6 py-5 max-w-xs">
							<p className="text-sm font-bold text-[#172554]">Blank Canvas Ready</p>
							<p className="text-xs text-slate-600 mt-1">
								Drag or click shapes, images, custom tables, or invoice blocks from the left panel. Double-click any shape to type directly inside it.
							</p>
						</div>
					</div>
				)}

				{(() => {
					const visibleEls = layout.elements.filter((e) => e.visible).sort((a, b) => a.zIndex - b.zIndex);
					const filledCustomEntries = Object.entries(data.customFields).filter(([, v]) => Boolean(v && v.trim()));
					const hasCustomPlacement = visibleEls.some((e) => e.type === "custom_fields" || /\{\{\s*custom\./i.test(JSON.stringify(e.props || {})));
					if (readOnly && filledCustomEntries.length > 0 && !hasCustomPlacement && visibleEls.length > 0) {
						const marginX = widthMm <= 110 ? 5 : 12;
						const maxBottom = Math.max(...visibleEls.map((e) => e.yMm + e.heightMm));
						const boxHeight = Math.max(16, 8 + filledCustomEntries.length * 5);
						const yPos = Math.min(maxBottom + 4, Math.max(marginX, heightMm - boxHeight - 6));
						const maxZ = Math.max(...visibleEls.map((e) => e.zIndex));
						visibleEls.push({
							id: "__auto_custom_fields",
							type: "custom_fields",
							label: "Additional Details",
							xMm: marginX,
							yMm: yPos,
							widthMm: Math.max(20, widthMm - marginX * 2),
							heightMm: boxHeight,
							zIndex: maxZ + 1,
							visible: true,
							locked: true,
							flowMode: "auto_grow",
							style: {},
							props: {},
						});
					}
					return visibleEls;
				})().map((el) => {
					const isSelected = !readOnly && activeSelection.includes(el.id);
					const isPrimary = !readOnly && selectedId === el.id;
					const rotation = el.rotationDeg ?? 0;

					return (
						<div
							key={el.id}
							data-testid={`canvas-el-${el.id}`}
							onPointerDown={(e) => handlePointerDown(e, el, "move")}
							onClick={(e) => {
								e.stopPropagation();
								if (!readOnly) onSelect(el.id, e.shiftKey);
							}}
							onDoubleClick={(e) => {
								e.stopPropagation();
								if (!readOnly && !el.locked && getEditablePropKey(el.type)) {
									setEditingTextId(el.id);
								}
							}}
							onContextMenu={(e) => {
								if (readOnly) return;
								e.preventDefault();
								e.stopPropagation();
								onSelect(el.id);
								const rect = paperRef.current?.getBoundingClientRect();
								if (rect) setContextMenu({ x: e.clientX - rect.left, y: e.clientY - rect.top, elementId: el.id });
							}}
							style={{
								position: "absolute",
								left: `${el.xMm * pxPerMm}px`,
								top: `${el.yMm * pxPerMm}px`,
								width: `${el.widthMm * pxPerMm}px`,
								height: `${el.heightMm * pxPerMm}px`,
								transform: rotation ? `rotate(${rotation}deg)` : undefined,
								transformOrigin: "center center",
								zIndex: el.zIndex,
							}}
							className={`group ${
								readOnly
									? ""
									: isSelected
										? el.locked
											? "ring-2 ring-amber-500 cursor-not-allowed"
											: "ring-2 ring-[#2563EB] cursor-move"
										: "hover:ring-1 hover:ring-[#60A5FA] cursor-move"
							}`}
						>
							{isPrimary && editingTextId !== el.id && (
								<div
									onPointerDown={(e) => e.stopPropagation()}
									className="absolute -top-9 left-0 flex items-center gap-1 bg-[#172554] text-white px-1.5 py-1 rounded-lg shadow-lg whitespace-nowrap z-50 text-[10px]"
								>
									<span className="font-semibold px-1 text-[#93C5FD]">
										{Math.round(el.xMm)},{Math.round(el.yMm)} • {Math.round(el.widthMm)}×{Math.round(el.heightMm)}mm
									</span>
									<button
										type="button"
										title="Bring Forward"
										onClick={() => onUpdateElement(el.id, { zIndex: el.zIndex + 1 }, true)}
										className="p-0.5 hover:bg-white/15 rounded cursor-pointer"
									>
										<ArrowUpToLine className="h-3 w-3" />
									</button>
									<button
										type="button"
										title="Send Backward"
										onClick={() => onUpdateElement(el.id, { zIndex: Math.max(1, el.zIndex - 1) }, true)}
										className="p-0.5 hover:bg-white/15 rounded cursor-pointer"
									>
										<ArrowDownToLine className="h-3 w-3" />
									</button>
									{onDuplicateElement && (
										<button
											type="button"
											title="Duplicate (Ctrl+D)"
											onClick={() => onDuplicateElement(el)}
											className="p-0.5 hover:bg-white/15 rounded cursor-pointer"
										>
											<Copy className="h-3 w-3" />
										</button>
									)}
									<button
										type="button"
										title={el.locked ? "Unlock" : "Lock"}
										onClick={() => onUpdateElement(el.id, { locked: !el.locked }, true)}
										className="p-0.5 hover:bg-white/15 rounded cursor-pointer"
									>
										{el.locked ? <Lock className="h-3 w-3 text-amber-300" /> : <Unlock className="h-3 w-3" />}
									</button>
									{onDeleteElement && (
										<button
											type="button"
											title="Delete (Backspace / Delete)"
											onClick={() => onDeleteElement(el.id)}
											className="p-0.5 hover:bg-rose-500/80 rounded cursor-pointer text-rose-300 hover:text-white"
										>
											<Trash2 className="h-3 w-3" />
										</button>
									)}
								</div>
							)}

							<div className="h-full w-full overflow-hidden">{renderInnerElement(el)}</div>

							{isPrimary && !el.locked && editingTextId !== el.id && (
								<>
									<div
										title="Drag to rotate (Shift for 15° steps)"
										onPointerDown={(e) => handlePointerDown(e, el, "rotate")}
										className="absolute -bottom-7 left-1/2 -translate-x-1/2 h-5 w-5 rounded-full bg-white border border-[#2563EB] text-[#2563EB] flex items-center justify-center shadow cursor-grab hover:bg-[#DBEAFE]"
									>
										<RotateCw className="h-2.5 w-2.5" />
									</div>
									<div
										onPointerDown={(e) => handlePointerDown(e, el, "resize-nw")}
										className="absolute -left-1.5 -top-1.5 h-3 w-3 rounded-full bg-white border-2 border-[#2563EB] cursor-nwse-resize shadow"
									/>
									<div
										onPointerDown={(e) => handlePointerDown(e, el, "resize-ne")}
										className="absolute -right-1.5 -top-1.5 h-3 w-3 rounded-full bg-white border-2 border-[#2563EB] cursor-nesw-resize shadow"
									/>
									<div
										onPointerDown={(e) => handlePointerDown(e, el, "resize-sw")}
										className="absolute -left-1.5 -bottom-1.5 h-3 w-3 rounded-full bg-white border-2 border-[#2563EB] cursor-nesw-resize shadow"
									/>
									<div
										onPointerDown={(e) => handlePointerDown(e, el, "resize-se")}
										className="absolute -right-1.5 -bottom-1.5 h-3 w-3 rounded-full bg-white border-2 border-[#2563EB] cursor-nwse-resize shadow"
									/>
									<div
										onPointerDown={(e) => handlePointerDown(e, el, "resize-n")}
										className="absolute left-1/2 -top-1 -translate-x-1/2 w-4 h-2 rounded-full bg-white border border-[#2563EB] cursor-ns-resize shadow"
									/>
									<div
										onPointerDown={(e) => handlePointerDown(e, el, "resize-s")}
										className="absolute left-1/2 -bottom-1 -translate-x-1/2 w-4 h-2 rounded-full bg-white border border-[#2563EB] cursor-ns-resize shadow"
									/>
									<div
										onPointerDown={(e) => handlePointerDown(e, el, "resize-w")}
										className="absolute -left-1 top-1/2 -translate-y-1/2 h-4 w-2 rounded-full bg-white border border-[#2563EB] cursor-ew-resize shadow"
									/>
									<div
										onPointerDown={(e) => handlePointerDown(e, el, "resize-e")}
										className="absolute -right-1 top-1/2 -translate-y-1/2 h-4 w-2 rounded-full bg-white border border-[#2563EB] cursor-ew-resize shadow"
									/>
								</>
							)}
						</div>
					);
				})}

				{contextMenu && contextEl && !readOnly && (
					<div
						onClick={(e) => e.stopPropagation()}
						style={{ left: contextMenu.x, top: contextMenu.y }}
						className="absolute z-[1000] w-44 rounded-xl bg-white border border-[#BFDBFE] shadow-xl py-1 text-xs text-[#172554]"
					>
						{getEditablePropKey(contextEl.type) && !contextEl.locked && (
							<button
								type="button"
								onClick={() => {
									setEditingTextId(contextEl.id);
									setContextMenu(null);
								}}
								className="w-full px-3 py-1.5 text-left hover:bg-[#EEF6FF] font-semibold cursor-pointer"
							>
								Edit Text
							</button>
						)}
						{onDuplicateElement && (
							<button
								type="button"
								onClick={() => {
									onDuplicateElement(contextEl);
									setContextMenu(null);
								}}
								className="w-full px-3 py-1.5 text-left hover:bg-[#EEF6FF] flex items-center justify-between cursor-pointer"
							>
								<span>Duplicate</span>
								<span className="text-[10px] text-slate-400">Ctrl+D</span>
							</button>
						)}
						<button
							type="button"
							onClick={() => {
								const maxZ = Math.max(1, ...layout.elements.map((e) => e.zIndex));
								onUpdateElement(contextEl.id, { zIndex: maxZ + 1 }, true);
								setContextMenu(null);
							}}
							className="w-full px-3 py-1.5 text-left hover:bg-[#EEF6FF] cursor-pointer"
						>
							Bring to Front
						</button>
						<button
							type="button"
							onClick={() => {
								onUpdateElement(contextEl.id, { zIndex: 1 }, true);
								setContextMenu(null);
							}}
							className="w-full px-3 py-1.5 text-left hover:bg-[#EEF6FF] cursor-pointer"
						>
							Send to Back
						</button>
						<button
							type="button"
							onClick={() => {
								onUpdateElement(contextEl.id, { xMm: Math.round((widthMm - contextEl.widthMm) / 2) }, true);
								setContextMenu(null);
							}}
							className="w-full px-3 py-1.5 text-left hover:bg-[#EEF6FF] cursor-pointer"
						>
							Center Horizontally
						</button>
						<button
							type="button"
							onClick={() => {
								onUpdateElement(contextEl.id, { locked: !contextEl.locked }, true);
								setContextMenu(null);
							}}
							className="w-full px-3 py-1.5 text-left hover:bg-[#EEF6FF] cursor-pointer"
						>
							{contextEl.locked ? "Unlock Element" : "Lock Element"}
						</button>
						{onDeleteElement && (
							<button
								type="button"
								onClick={() => {
									onDeleteElement(contextEl.id);
									setContextMenu(null);
								}}
								className="w-full px-3 py-1.5 text-left text-rose-600 hover:bg-rose-50 border-t border-[#EEF6FF] mt-1 pt-1.5 cursor-pointer"
							>
								Delete Element
							</button>
						)}
					</div>
				)}
			</div>
		</div>
	);
};
