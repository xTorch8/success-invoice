import React, { useCallback, useEffect, useRef, useState } from "react";
import { useNavigate, useParams } from "react-router-dom";
import { ArrowLeft, Eye, EyeOff, Frame, Grid, Magnet, Plus, Redo2, Ruler, Save, Sliders, Trash2, Undo2, ZoomIn, ZoomOut } from "lucide-react";
import { templatesApi } from "../../api/endpoints";
import { DEFAULT_CURRENCIES } from "../../utils/currency";
import { ApiClientError } from "../../api/client";
import { useAuth } from "../../contexts/AuthContext";
import { useToast } from "../../contexts/ToastContext";
import type {
	CanvasElement,
	CustomFieldDefinition,
	PageOrientation,
	PageSizePreset,
	SequenceResetFrequency,
	TemplateLayoutSchema,
	TemplateRules,
} from "../../types/api";
import {
	createBlankLayout,
	createDefaultLayout,
	createDefaultRules,
	createExecutiveBannerLayout,
	createMinimalSidebarLayout,
	ELEMENT_PALETTE,
	previewNumberingLocally,
	resolvePaperDimensions,
	type PaletteItem,
} from "../../components/invoices/templateDefaults";
import { FreeformCanvas } from "../../components/invoices/FreeformCanvas";
import { StudioLeftPanel, type LeftStudioTab } from "../../components/invoices/StudioLeftPanel";
import { StudioRightInspector } from "../../components/invoices/StudioRightInspector";
import { Button, Card, Input, Select } from "../../components/ui/Primitives";

const NUMBERING_TOKENS = ["{YYYY}", "{YY}", "{MM}", "{DD}", "{CUST_CODE}", "{SEQ:4}", "{SEQ:5}", "{RAND:4}"];

export const TemplateBuilderPage: React.FC = () => {
	const { id } = useParams();
	const isEdit = Boolean(id);
	const navigate = useNavigate();
	const { toast } = useToast();
	const { user, companyLogoObjectUrl, refreshProfile } = useAuth();

	const [tab, setTab] = useState<"canvas" | "rules">("canvas");
	const [leftTab, setLeftTab] = useState<LeftStudioTab>("elements");
	const [name, setName] = useState("Custom Invoice Template");
	const [description, setDescription] = useState("");
	const [isDefault, setIsDefault] = useState(true);
	const [preset, setPreset] = useState<PageSizePreset>("A4");
	const [customWidthMm, setCustomWidthMm] = useState(160);
	const [customHeightMm, setCustomHeightMm] = useState(220);
	const [orientation, setOrientation] = useState<PageOrientation>("Portrait");
	const [margins, setMargins] = useState({ top: 12, right: 12, bottom: 12, left: 12 });

	// Layout + Undo/Redo History Stack
	const [layout, setLayout] = useState<TemplateLayoutSchema>(() => createDefaultLayout(210, 297));
	const [past, setPast] = useState<TemplateLayoutSchema[]>([]);
	const [future, setFuture] = useState<TemplateLayoutSchema[]>([]);
	const [rules, setRules] = useState<TemplateRules>(() => createDefaultRules());

	const [selectedIds, setSelectedIds] = useState<string[]>([]);
	const clipboardRef = useRef<CanvasElement[]>([]);
	const [zoom, setZoom] = useState(0.85);
	const [showGrid, setShowGrid] = useState(true);
	const [snapToGrid, setSnapToGrid] = useState(true);
	const [showRulers, setShowRulers] = useState(true);
	const [showMargins, setShowMargins] = useState(true);
	const [previewMode, setPreviewMode] = useState(false);

	const [saving, setSaving] = useState(false);
	const [loading, setLoading] = useState(isEdit);

	const selectedId = selectedIds.length > 0 ? selectedIds[selectedIds.length - 1] : null;
	const dims = resolvePaperDimensions(preset, customWidthMm, customHeightMm, orientation);
	const selectedEl = layout.elements.find((e) => e.id === selectedId) || null;

	const commitLayout = useCallback((updater: (prev: TemplateLayoutSchema) => TemplateLayoutSchema) => {
		setLayout((prev) => {
			const next = updater(prev);
			setPast((p) => [...p.slice(-39), prev]);
			setFuture([]);
			return next;
		});
	}, []);

	const undo = useCallback(() => {
		setPast((p) => {
			if (p.length === 0) return p;
			const previous = p[p.length - 1];
			setLayout((current) => {
				setFuture((f) => [current, ...f.slice(0, 39)]);
				return previous;
			});
			return p.slice(0, -1);
		});
	}, []);

	const redo = useCallback(() => {
		setFuture((f) => {
			if (f.length === 0) return f;
			const next = f[0];
			setLayout((current) => {
				setPast((p) => [...p.slice(-39), current]);
				return next;
			});
			return f.slice(1);
		});
	}, []);

	useEffect(() => {
		if (!id) return;
		setLoading(true);
		templatesApi
			.getById(id)
			.then((tpl) => {
				setName(tpl.name);
				setDescription(tpl.description || "");
				setIsDefault(tpl.isDefault);
				setPreset(tpl.pageSizePreset);
				setCustomWidthMm(tpl.pageWidthMm);
				setCustomHeightMm(tpl.pageHeightMm);
				setOrientation(tpl.orientation);
				setMargins(tpl.margins || { top: 12, right: 12, bottom: 12, left: 12 });
				if (tpl.layoutSchema?.elements) {
					setLayout({
						...tpl.layoutSchema,
						canvasBackgroundColor: tpl.layoutSchema.canvasBackgroundColor || "#FFFFFF",
					});
				}
				if (tpl.rules) setRules(tpl.rules);
			})
			.catch(() => toast("error", "Failed to load template"))
			.finally(() => setLoading(false));
	}, [id, toast]);

	const handleSelect = useCallback((elId: string | null, additive = false) => {
		if (!elId) {
			setSelectedIds([]);
			return;
		}
		setSelectedIds((prev) => {
			if (!additive) return [elId];
			return prev.includes(elId) ? prev.filter((x) => x !== elId) : [...prev, elId];
		});
	}, []);

	const updateElement = useCallback(
		(elId: string, patch: Partial<CanvasElement>, recordHistory = false) => {
			if (recordHistory) {
				commitLayout((prev) => ({
					...prev,
					elements: prev.elements.map((e) => (e.id === elId ? { ...e, ...patch } : e)),
				}));
			} else {
				setLayout((prev) => ({
					...prev,
					elements: prev.elements.map((e) => (e.id === elId ? { ...e, ...patch } : e)),
				}));
			}
		},
		[commitLayout],
	);

	const removeElement = useCallback(
		(elId: string) => {
			commitLayout((prev) => ({
				...prev,
				elements: prev.elements.filter((e) => e.id !== elId),
			}));
			setSelectedIds((prev) => prev.filter((x) => x !== elId));
		},
		[commitLayout],
	);

	const removeSelectedElements = useCallback(() => {
		if (selectedIds.length === 0) return;
		const toRemove = new Set(selectedIds);
		commitLayout((prev) => ({
			...prev,
			elements: prev.elements.filter((e) => !toRemove.has(e.id)),
		}));
		setSelectedIds([]);
	}, [selectedIds, commitLayout]);

	const duplicateElement = useCallback(
		(el: CanvasElement) => {
			const copy: CanvasElement = {
				...el,
				id: `el_${Date.now().toString(36)}_${Math.random().toString(36).slice(2, 5)}`,
				label: `${el.label} (Copy)`,
				xMm: Math.min(dims.widthMm - el.widthMm, el.xMm + 6),
				yMm: Math.min(dims.heightMm - el.heightMm, el.yMm + 6),
				locked: false,
				zIndex: Math.max(0, ...layout.elements.map((x) => x.zIndex)) + 1,
				style: { ...el.style },
				props: { ...el.props },
			};
			commitLayout((prev) => ({ ...prev, elements: [...prev.elements, copy] }));
			setSelectedIds([copy.id]);
		},
		[dims.heightMm, dims.widthMm, layout.elements, commitLayout],
	);

	const addElementAt = useCallback(
		(item: PaletteItem, dropXMm?: number, dropYMm?: number) => {
			const w = Math.min(item.defaultW, Math.max(8, dims.widthMm - 8));
			const h = Math.min(item.defaultH, Math.max(4, dims.heightMm - 8));
			const x =
				dropXMm !== undefined
					? Math.max(0, Math.min(dims.widthMm - w, Math.round(dropXMm - w / 2)))
					: Math.max(0, Math.round((dims.widthMm - w) / 2));
			const y = dropYMm !== undefined ? Math.max(0, Math.min(dims.heightMm - h, Math.round(dropYMm - h / 2))) : 16;

			const newEl: CanvasElement = {
				id: `el_${Date.now().toString(36)}_${Math.random().toString(36).slice(2, 5)}`,
				type: item.type,
				label: item.label,
				xMm: x,
				yMm: y,
				widthMm: w,
				heightMm: h,
				rotationDeg: 0,
				zIndex: Math.max(0, ...layout.elements.map((e) => e.zIndex)) + 1,
				visible: true,
				locked: false,
				flowMode: item.type === "line_items_table" ? "auto_grow" : "fixed",
				style: { ...item.defaultStyle },
				props: { ...item.defaultProps },
			};
			commitLayout((prev) => ({ ...prev, elements: [...prev.elements, newEl] }));
			setSelectedIds([newEl.id]);
		},
		[dims.heightMm, dims.widthMm, layout.elements, commitLayout],
	);

	const handleDropPaletteItem = useCallback(
		(paletteId: string, xMm: number, yMm: number) => {
			const item = ELEMENT_PALETTE.find((i) => i.id === paletteId);
			if (item) addElementAt(item, xMm, yMm);
		},
		[addElementAt],
	);

	// Full studio keyboard shortcuts
	useEffect(() => {
		if (tab !== "canvas") return;

		const handleKeyDown = (e: KeyboardEvent) => {
			const target = e.target as HTMLElement | null;
			const tag = target?.tagName?.toLowerCase();
			if (tag === "input" || tag === "textarea" || tag === "select" || target?.isContentEditable) {
				return;
			}

			// Undo / Redo
			if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "z") {
				e.preventDefault();
				if (e.shiftKey) redo();
				else undo();
				return;
			}
			if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "y") {
				e.preventDefault();
				redo();
				return;
			}

			// Copy / Paste selected canvas elements (Ctrl+C / Ctrl+V)
			if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "c" && selectedIds.length > 0) {
				e.preventDefault();
				const selectedSet = new Set(selectedIds);
				clipboardRef.current = layout.elements
					.filter((el) => selectedSet.has(el.id))
					.map((el) => ({
						...el,
						style: { ...el.style },
						props: JSON.parse(JSON.stringify(el.props)) as Record<string, unknown>,
					}));
				return;
			}
			if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "v" && clipboardRef.current.length > 0) {
				e.preventDefault();
				const baseZ = Math.max(0, ...layout.elements.map((x) => x.zIndex));
				const pasted = clipboardRef.current.map((el, idx) => ({
					...el,
					id: `el_${Date.now().toString(36)}_${idx}_${Math.random().toString(36).slice(2, 5)}`,
					label: el.label.endsWith("(Copy)") ? el.label : `${el.label} (Copy)`,
					xMm: Math.min(Math.max(0, dims.widthMm - el.widthMm), el.xMm + 6),
					yMm: Math.min(Math.max(0, dims.heightMm - el.heightMm), el.yMm + 6),
					locked: false,
					zIndex: baseZ + idx + 1,
					style: { ...el.style },
					props: JSON.parse(JSON.stringify(el.props)) as Record<string, unknown>,
				}));
				// Offset clipboard so repeated Ctrl+V cascades neatly
				clipboardRef.current = pasted.map((el) => ({
					...el,
					style: { ...el.style },
					props: JSON.parse(JSON.stringify(el.props)) as Record<string, unknown>,
				}));
				commitLayout((prev) => ({ ...prev, elements: [...prev.elements, ...pasted] }));
				setSelectedIds(pasted.map((p) => p.id));
				return;
			}

			if (selectedIds.length === 0) return;

			if (e.key === "Delete" || e.key === "Backspace") {
				e.preventDefault();
				removeSelectedElements();
				return;
			}

			if (e.key === "Escape") {
				setSelectedIds([]);
				return;
			}

			if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "d" && selectedEl) {
				e.preventDefault();
				duplicateElement(selectedEl);
				return;
			}

			const step = e.shiftKey ? 5 : 1;
			if (["ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown"].includes(e.key)) {
				e.preventDefault();
				const selSet = new Set(selectedIds);
				commitLayout((prev) => ({
					...prev,
					elements: prev.elements.map((el) => {
						if (!selSet.has(el.id) || el.locked) return el;
						if (e.key === "ArrowLeft") return { ...el, xMm: Math.max(0, el.xMm - step) };
						if (e.key === "ArrowRight") return { ...el, xMm: Math.min(dims.widthMm - el.widthMm, el.xMm + step) };
						if (e.key === "ArrowUp") return { ...el, yMm: Math.max(0, el.yMm - step) };
						return { ...el, yMm: Math.min(dims.heightMm - el.heightMm, el.yMm + step) };
					}),
				}));
			}
		};

		window.addEventListener("keydown", handleKeyDown);
		return () => window.removeEventListener("keydown", handleKeyDown);
	}, [
		tab,
		selectedIds,
		selectedEl,
		layout.elements,
		dims.widthMm,
		dims.heightMm,
		undo,
		redo,
		removeSelectedElements,
		duplicateElement,
		commitLayout,
	]);

	const handleApplyStarter = (kind: "blank" | "modern" | "executive" | "sidebar") => {
		if (layout.elements.length > 0 && !window.confirm("Replace current canvas elements with this layout?")) {
			return;
		}
		commitLayout(() => {
			if (kind === "blank") return createBlankLayout(dims.widthMm);
			if (kind === "executive") return createExecutiveBannerLayout(dims.widthMm, dims.heightMm);
			if (kind === "sidebar") return createMinimalSidebarLayout(dims.widthMm, dims.heightMm);
			return createDefaultLayout(dims.widthMm, dims.heightMm);
		});
		setSelectedIds([]);
	};

	const handlePresetChange = (nextPreset: PageSizePreset) => {
		setPreset(nextPreset);
		const nextDims = resolvePaperDimensions(nextPreset, customWidthMm, customHeightMm, orientation);
		if (!isEdit && layout.elements.length > 0) {
			commitLayout(() => createDefaultLayout(nextDims.widthMm, nextDims.heightMm));
		}
	};

	const handleSave = async () => {
		setSaving(true);
		try {
			const payload = {
				name,
				description: description || null,
				isDefault,
				pageSizePreset: preset,
				pageWidthMm: dims.widthMm,
				pageHeightMm: dims.heightMm,
				orientation,
				margins,
				layoutSchema: layout,
				rules,
			};
			if (isEdit && id) {
				await templatesApi.update(id, payload);
				toast("success", "Template saved", `"${name}" updated successfully.`);
			} else {
				await templatesApi.create(payload);
				toast("success", "Template created", `"${name}" is ready for invoicing.`);
				await refreshProfile();
			}
			navigate("/templates");
		} catch (err) {
			toast("error", "Could not save template", err instanceof ApiClientError ? err.message : "Save failed.");
		} finally {
			setSaving(false);
		}
	};

	const addCustomField = () => {
		const next: CustomFieldDefinition = {
			key: `field_${rules.customFields.length + 1}`,
			label: `Custom Field ${rules.customFields.length + 1}`,
			type: "text",
			required: false,
			defaultValue: "",
			options: [],
		};
		setRules((prev) => ({ ...prev, customFields: [...prev.customFields, next] }));

		// Automatically add a Custom Fields box to the canvas if none exists yet so users see it immediately
		const hasCustomFieldsBox = layout.elements.some((e) => e.type === "custom_fields");
		if (!hasCustomFieldsBox) {
			const marginX = dims.widthMm <= 110 ? 5 : 12;
			const maxBottom = layout.elements.length > 0 ? Math.max(...layout.elements.map((e) => e.yMm + e.heightMm)) : 20;
			const maxZ = layout.elements.length > 0 ? Math.max(...layout.elements.map((e) => e.zIndex)) : 0;
			const boxH = 22;
			const yMm = Math.min(maxBottom + 4, Math.max(marginX, dims.heightMm - boxH - 8));
			commitLayout((prev) => ({
				...prev,
				elements: [
					...prev.elements,
					{
						id: `el_${Date.now()}_${Math.random().toString(36).slice(2, 6)}`,
						type: "custom_fields",
						label: "Custom Fields",
						xMm: marginX,
						yMm,
						widthMm: Math.max(40, dims.widthMm - marginX * 2),
						heightMm: boxH,
						zIndex: maxZ + 1,
						visible: true,
						locked: false,
						flowMode: "auto_grow",
						style: { paddingMm: 2.5 },
						props: {},
					},
				],
			}));
		}
	};

	const previewNum = previewNumberingLocally(rules.numbering, rules.numbering.sequenceStart, "CUST001");

	if (loading) {
		return (
			<div className="h-screen flex items-center justify-center bg-[#EEF6FF] text-sm font-semibold text-[#172554]">Loading 2D Invoice Studio...</div>
		);
	}

	return (
		<div className="h-screen w-screen flex flex-col overflow-hidden bg-[#E8F1FC]">
			{/* Top Canva / draw.io Studio Toolbar */}
			<header className="h-14 bg-white border-b border-[#BFDBFE] px-3 sm:px-4 flex items-center justify-between gap-3 shrink-0 z-30">
				<div className="flex items-center gap-2.5 min-w-0">
					<Button type="button" variant="ghost" size="sm" onClick={() => navigate("/templates")}>
						<ArrowLeft className="h-4 w-4" /> Templates
					</Button>
					<div className="h-5 w-px bg-[#DBEAFE]" />
					<input
						type="text"
						value={name}
						onChange={(e) => setName(e.target.value)}
						aria-label="Template Name"
						className="text-sm sm:text-base font-extrabold text-[#172554] bg-transparent border-b border-transparent hover:border-[#BFDBFE] focus:border-[#2563EB] focus:outline-none w-40 sm:w-64 truncate"
					/>
					<span className="hidden md:inline-flex items-center px-2 py-0.5 rounded-md bg-[#EEF6FF] border border-[#DBEAFE] text-[11px] font-semibold text-[#1E40AF]">
						{preset} • {dims.widthMm}×{dims.heightMm}mm
					</span>
				</div>

				{/* Center Canvas Tools */}
				{tab === "canvas" && (
					<div className="hidden lg:flex items-center gap-1 bg-[#EEF6FF]/80 px-2 py-1 rounded-xl border border-[#DBEAFE]">
						<button
							type="button"
							onClick={undo}
							disabled={past.length === 0}
							title="Undo (Ctrl+Z)"
							aria-label="Undo"
							className="p-1.5 rounded-lg text-[#172554] hover:bg-white disabled:opacity-35 cursor-pointer"
						>
							<Undo2 className="h-4 w-4" />
						</button>
						<button
							type="button"
							onClick={redo}
							disabled={future.length === 0}
							title="Redo (Ctrl+Y)"
							aria-label="Redo"
							className="p-1.5 rounded-lg text-[#172554] hover:bg-white disabled:opacity-35 cursor-pointer"
						>
							<Redo2 className="h-4 w-4" />
						</button>

						<div className="h-4 w-px bg-[#BFDBFE] mx-1" />

						<button
							type="button"
							onClick={() => setShowGrid((v) => !v)}
							title="Toggle Grid"
							className={`p-1.5 rounded-lg cursor-pointer ${showGrid ? "bg-[#2563EB] text-white" : "text-[#172554] hover:bg-white"}`}
						>
							<Grid className="h-3.5 w-3.5" />
						</button>
						<button
							type="button"
							onClick={() => setSnapToGrid((v) => !v)}
							title="Toggle Snap to Grid"
							className={`p-1.5 rounded-lg cursor-pointer ${snapToGrid ? "bg-[#2563EB] text-white" : "text-[#172554] hover:bg-white"}`}
						>
							<Magnet className="h-3.5 w-3.5" />
						</button>
						<button
							type="button"
							onClick={() => setShowRulers((v) => !v)}
							title="Toggle Rulers"
							className={`p-1.5 rounded-lg cursor-pointer ${showRulers ? "bg-[#2563EB] text-white" : "text-[#172554] hover:bg-white"}`}
						>
							<Ruler className="h-3.5 w-3.5" />
						</button>
						<button
							type="button"
							onClick={() => setShowMargins((v) => !v)}
							title="Toggle Margin Guides"
							className={`p-1.5 rounded-lg cursor-pointer ${showMargins ? "bg-[#2563EB] text-white" : "text-[#172554] hover:bg-white"}`}
						>
							<Frame className="h-3.5 w-3.5" />
						</button>

						<div className="h-4 w-px bg-[#BFDBFE] mx-1" />

						<button
							type="button"
							onClick={() => setZoom((z) => Math.max(0.4, Number((z - 0.1).toFixed(2))))}
							title="Zoom Out"
							className="p-1.5 rounded-lg text-[#172554] hover:bg-white cursor-pointer"
						>
							<ZoomOut className="h-3.5 w-3.5" />
						</button>
						<button
							type="button"
							onClick={() => setZoom(0.85)}
							title="Reset Zoom"
							className="px-1.5 text-xs font-bold text-[#172554] hover:bg-white rounded cursor-pointer"
						>
							{Math.round(zoom * 100)}%
						</button>
						<button
							type="button"
							onClick={() => setZoom((z) => Math.min(1.6, Number((z + 0.1).toFixed(2))))}
							title="Zoom In"
							className="p-1.5 rounded-lg text-[#172554] hover:bg-white cursor-pointer"
						>
							<ZoomIn className="h-3.5 w-3.5" />
						</button>

						<div className="h-4 w-px bg-[#BFDBFE] mx-1" />

						<button
							type="button"
							onClick={() => {
								setPreviewMode((v) => !v);
								setSelectedIds([]);
							}}
							className={`px-2.5 py-1 rounded-lg text-xs font-semibold inline-flex items-center gap-1 cursor-pointer ${
								previewMode ? "bg-[#172554] text-white" : "text-[#172554] hover:bg-white"
							}`}
						>
							{previewMode ? <EyeOff className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
							{previewMode ? "Edit" : "Preview"}
						</button>
					</div>
				)}

				{/* Right Controls: Mode Switch + Save */}
				<div className="flex items-center gap-2 shrink-0">
					<div className="inline-flex rounded-xl bg-[#EEF6FF] p-0.5 border border-[#DBEAFE]">
						<button
							type="button"
							onClick={() => setTab("canvas")}
							className={`px-2.5 py-1.5 rounded-lg text-xs font-semibold cursor-pointer ${
								tab === "canvas" ? "bg-[#2563EB] text-white" : "text-[#172554]"
							}`}
						>
							Studio
						</button>
						<button
							type="button"
							onClick={() => setTab("rules")}
							className={`px-2.5 py-1.5 rounded-lg text-xs font-semibold cursor-pointer inline-flex items-center gap-1 ${
								tab === "rules" ? "bg-[#2563EB] text-white" : "text-[#172554]"
							}`}
						>
							<Sliders className="h-3.5 w-3.5" /> Rules
						</button>
					</div>

					<Button type="button" size="sm" onClick={handleSave} loading={saving}>
						<Save className="h-4 w-4" /> Save
					</Button>
				</div>
			</header>

			{/* Main Studio Body */}
			{tab === "canvas" ? (
				<div className="flex-1 flex min-h-0 overflow-hidden">
					{!previewMode && (
						<StudioLeftPanel
							activeTab={leftTab}
							onTabChange={setLeftTab}
							layout={layout}
							selectedId={selectedId}
							onSelect={(elId) => handleSelect(elId)}
							onAddElement={(item) => addElementAt(item)}
							onUpdateElement={updateElement}
							onDeleteElement={removeElement}
							onDuplicateElement={duplicateElement}
							onUpdateLayout={(patch, commit = true) =>
								commit ? commitLayout((prev) => ({ ...prev, ...patch })) : setLayout((prev) => ({ ...prev, ...patch }))
							}
							preset={preset}
							onPresetChange={handlePresetChange}
							customWidthMm={customWidthMm}
							customHeightMm={customHeightMm}
							onCustomWidthChange={setCustomWidthMm}
							onCustomHeightChange={setCustomHeightMm}
							orientation={orientation}
							onOrientationChange={setOrientation}
							margins={margins}
							onMarginsChange={setMargins}
							isDefault={isDefault}
							onIsDefaultChange={setIsDefault}
							onApplyStarter={handleApplyStarter}
						/>
					)}

					{/* Center Desk Stage (draw.io dotted drafting board) */}
					<div
						onClick={() => setSelectedIds([])}
						className="flex-1 overflow-auto p-10 flex items-start justify-center"
						style={{
							backgroundColor: "#E8F1FC",
							backgroundImage: "radial-gradient(#93C5FD 1px, transparent 1px)",
							backgroundSize: "18px 18px",
						}}
					>
						<FreeformCanvas
							widthMm={dims.widthMm}
							heightMm={dims.heightMm}
							margins={margins}
							layout={layout}
							selectedId={selectedId}
							selectedIds={selectedIds}
							onSelect={handleSelect}
							onUpdateElement={updateElement}
							onDeleteElement={removeElement}
							onDuplicateElement={duplicateElement}
							onDropPaletteItem={handleDropPaletteItem}
							zoom={zoom}
							showGrid={showGrid}
							showRulers={showRulers}
							showMargins={showMargins}
							snapToGrid={snapToGrid}
							readOnly={previewMode}
							previewData={{
								companyName: user?.companyName || user?.fullName,
								companyAddress: user?.companyAddress || undefined,
								companyPhone: user?.companyPhone || undefined,
								companyEmail: user?.companyEmail || user?.email,
								companyTaxId: user?.companyTaxId || undefined,
								companyLogoUrl: companyLogoObjectUrl,
								invoiceNumber: previewNum,
								currency: rules.financials.currency,
								customFields: Object.fromEntries(
									rules.customFields
										.filter((cf) => cf.key.trim().length > 0)
										.map((cf) => [cf.key.trim(), cf.defaultValue || `[${cf.label || cf.key}]`]),
								),
								customFieldLabels: Object.fromEntries(
									rules.customFields.filter((cf) => cf.key.trim().length > 0).map((cf) => [cf.key.trim(), cf.label || cf.key]),
								),
							}}
						/>
					</div>

					{!previewMode && (
						<StudioRightInspector
							templateId={id}
							widthMm={dims.widthMm}
							heightMm={dims.heightMm}
							layout={layout}
							selectedEl={selectedEl}
							customFieldDefs={rules.customFields}
							description={description}
							onDescriptionChange={setDescription}
							onUpdateElement={updateElement}
							onDeleteElement={removeElement}
							onDuplicateElement={duplicateElement}
							onUpdateLayout={(patch, commit = true) =>
								commit ? commitLayout((prev) => ({ ...prev, ...patch })) : setLayout((prev) => ({ ...prev, ...patch }))
							}
						/>
					)}
				</div>
			) : (
				/* Rules & Customizable Numbering Tab */
				<div className="flex-1 overflow-y-auto p-6">
					<div className="max-w-6xl mx-auto grid grid-cols-1 lg:grid-cols-2 gap-6">
						<Card className="p-6 space-y-4">
							<div>
								<h2 className="text-base font-bold text-[#172554]">Custom Invoice Numbering Rule</h2>
								<p className="text-xs text-slate-500 mt-0.5">
									Define your own invoice number format using clickable tokens and automatic sequence resets.
								</p>
							</div>

							<Input
								label="Numbering Pattern"
								hint="Must include at least one dynamic token like {SEQ:4} or {RAND:4} (unless manual override is enabled)."
								required
								value={rules.numbering.pattern}
								onChange={(e) => setRules({ ...rules, numbering: { ...rules.numbering, pattern: e.target.value } })}
							/>

							<div className="flex flex-wrap gap-1.5">
								{NUMBERING_TOKENS.map((tok) => (
									<button
										key={tok}
										type="button"
										onClick={() =>
											setRules({
												...rules,
												numbering: { ...rules.numbering, pattern: `${rules.numbering.pattern}${tok}` },
											})
										}
										className="px-2.5 py-1 rounded-lg bg-[#DBEAFE] hover:bg-[#93C5FD]/60 text-[#172554] font-mono text-xs font-semibold cursor-pointer"
									>
										+ {tok}
									</button>
								))}
							</div>

							<div className="rounded-xl bg-[#EEF6FF] border border-[#BFDBFE] p-3.5">
								<p className="text-[11px] uppercase font-bold text-slate-500">Live Number Preview</p>
								<p className="font-mono text-lg font-extrabold text-[#1D4ED8] mt-1">{previewNum}</p>
							</div>

							<div className="grid grid-cols-3 gap-3">
								<Input
									label="Start Seq"
									hint="First counter value (e.g. 1 → 0001)"
									type="number"
									min={1}
									value={rules.numbering.sequenceStart}
									onChange={(e) =>
										setRules({
											...rules,
											numbering: { ...rules.numbering, sequenceStart: Math.max(1, Number(e.target.value)) },
										})
									}
								/>
								<Input
									label="Step"
									hint="Increment per invoice (usually 1)"
									type="number"
									min={1}
									value={rules.numbering.sequenceStep}
									onChange={(e) =>
										setRules({
											...rules,
											numbering: { ...rules.numbering, sequenceStep: Math.max(1, Number(e.target.value)) },
										})
									}
								/>
								<Select
									label="Reset Sequence"
									hint="When counter resets back to Start Seq"
									value={rules.numbering.resetFrequency}
									onChange={(e) =>
										setRules({
											...rules,
											numbering: { ...rules.numbering, resetFrequency: e.target.value as SequenceResetFrequency },
										})
									}
								>
									<option value="Never">Never</option>
									<option value="Yearly">Yearly</option>
									<option value="Monthly">Monthly</option>
									<option value="Daily">Daily</option>
								</Select>
							</div>

							<label className="flex items-start gap-2 text-xs font-semibold text-[#172554]">
								<input
									type="checkbox"
									className="mt-0.5"
									checked={rules.numbering.allowManualOverride}
									onChange={(e) => setRules({ ...rules, numbering: { ...rules.numbering, allowManualOverride: e.target.checked } })}
								/>
								<span>
									Allow manual invoice number override on individual invoices
									<span className="block text-[11px] font-normal text-slate-500">
										Lets you type a custom invoice number instead of using the auto-generated pattern.
									</span>
								</span>
							</label>
						</Card>

						<Card className="p-6 space-y-4">
							<div>
								<h2 className="text-base font-bold text-[#172554]">Financial & Validation Rules</h2>
								<p className="text-xs text-slate-500 mt-0.5">
									Controls currency, due dates, tax calculation, discounts, and required fields for invoices using this template.
								</p>
							</div>

							<div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
								<Select
									label="Default Currency"
									value={rules.financials.currency}
									onChange={(e) => setRules({ ...rules, financials: { ...rules.financials, currency: e.target.value.toUpperCase() } })}
								>
									{DEFAULT_CURRENCIES.map((c) => (
										<option key={c.code} value={c.code}>
											{c.code} — {c.name} ({c.symbol})
										</option>
									))}
								</Select>
								<Input
									label="Due Days"
									hint="Default days after Issue Date"
									type="number"
									min={0}
									value={rules.financials.defaultDueDays}
									onChange={(e) => setRules({ ...rules, financials: { ...rules.financials, defaultDueDays: Number(e.target.value) } })}
								/>
								<Input
									label="Default Tax %"
									hint="Pre-filled tax rate on new items"
									type="number"
									min={0}
									max={100}
									value={rules.financials.defaultTaxRate}
									onChange={(e) => setRules({ ...rules, financials: { ...rules.financials, defaultTaxRate: Number(e.target.value) } })}
								/>
								<Select
									label="Tax Mode"
									hint="Exclusive adds tax on top; Inclusive extracts tax from price"
									value={rules.financials.taxMode}
									onChange={(e) =>
										setRules({
											...rules,
											financials: { ...rules.financials, taxMode: e.target.value as "exclusive" | "inclusive" },
										})
									}
								>
									<option value="exclusive">Exclusive (added on top)</option>
									<option value="inclusive">Inclusive (included in price)</option>
								</Select>
							</div>

							<div className="grid grid-cols-1 sm:grid-cols-2 gap-3 text-xs font-semibold text-[#172554]">
								<label className="flex items-start gap-2">
									<input
										type="checkbox"
										className="mt-0.5"
										checked={rules.financials.enableTax}
										onChange={(e) => setRules({ ...rules, financials: { ...rules.financials, enableTax: e.target.checked } })}
									/>
									<span>
										Enable tax calculations
										<span className="block text-[11px] font-normal text-slate-500">Show Tax % on line items and calculate tax totals.</span>
									</span>
								</label>
								<label className="flex items-start gap-2">
									<input
										type="checkbox"
										className="mt-0.5"
										checked={rules.financials.allowItemDiscount}
										onChange={(e) => setRules({ ...rules, financials: { ...rules.financials, allowItemDiscount: e.target.checked } })}
									/>
									<span>
										Allow item-level discount
										<span className="block text-[11px] font-normal text-slate-500">Allow percentage (%) discounts per line item.</span>
									</span>
								</label>
								<label className="flex items-start gap-2">
									<input
										type="checkbox"
										className="mt-0.5"
										checked={rules.financials.allowInvoiceDiscount}
										onChange={(e) => setRules({ ...rules, financials: { ...rules.financials, allowInvoiceDiscount: e.target.checked } })}
									/>
									<span>
										Allow invoice-level discount
										<span className="block text-[11px] font-normal text-slate-500">Allow an overall flat discount off the subtotal.</span>
									</span>
								</label>
								<label className="flex items-start gap-2">
									<input
										type="checkbox"
										className="mt-0.5"
										checked={rules.validation.requireCustomerEmail}
										onChange={(e) => setRules({ ...rules, validation: { ...rules.validation, requireCustomerEmail: e.target.checked } })}
									/>
									<span>
										Require customer email
										<span className="block text-[11px] font-normal text-slate-500">Block invoice creation if selected customer has no email.</span>
									</span>
								</label>
								<label className="flex items-start gap-2">
									<input
										type="checkbox"
										className="mt-0.5"
										checked={rules.validation.requireCustomerAddress}
										onChange={(e) =>
											setRules({
												...rules,
												validation: { ...rules.validation, requireCustomerAddress: e.target.checked },
											})
										}
									/>
									<span>
										Require customer address
										<span className="block text-[11px] font-normal text-slate-500">Block invoice creation if selected customer has no address.</span>
									</span>
								</label>
							</div>

							<div className="border-t border-[#EEF6FF] pt-3 space-y-2.5">
								<div className="flex items-center justify-between">
									<div>
										<h3 className="text-xs font-bold uppercase text-[#172554]">Custom Invoice Fields</h3>
										<p className="text-[11px] text-slate-500">
											Extra inputs shown when creating an invoice (e.g. PO Number, Project Code). Reference on canvas as {"{{custom.key}}"}.
										</p>
									</div>
									<Button type="button" variant="secondary" size="sm" onClick={addCustomField}>
										<Plus className="h-3.5 w-3.5" /> Add Field
									</Button>
								</div>
								{rules.customFields.map((cf, idx) => (
									<div key={idx} className="grid grid-cols-12 gap-2 items-center bg-[#EEF6FF]/60 p-2 rounded-xl">
										<input
											className="col-span-3 rounded-lg border border-[#BFDBFE] bg-white px-2 py-1 text-xs"
											placeholder="key"
											value={cf.key}
											onChange={(e) => {
												const copy = [...rules.customFields];
												copy[idx] = { ...cf, key: e.target.value };
												setRules({ ...rules, customFields: copy });
											}}
										/>
										<input
											className="col-span-4 rounded-lg border border-[#BFDBFE] bg-white px-2 py-1 text-xs"
											placeholder="Label"
											value={cf.label}
											onChange={(e) => {
												const copy = [...rules.customFields];
												copy[idx] = { ...cf, label: e.target.value };
												setRules({ ...rules, customFields: copy });
											}}
										/>
										<select
											className="col-span-2 rounded-lg border border-[#BFDBFE] bg-white px-1.5 py-1 text-xs"
											value={cf.type}
											onChange={(e) => {
												const copy = [...rules.customFields];
												copy[idx] = { ...cf, type: e.target.value as CustomFieldDefinition["type"] };
												setRules({ ...rules, customFields: copy });
											}}
										>
											<option value="text">Text</option>
											<option value="number">Number</option>
											<option value="date">Date</option>
										</select>
										<label className="col-span-2 text-[11px] flex items-center gap-1">
											<input
												type="checkbox"
												checked={cf.required}
												onChange={(e) => {
													const copy = [...rules.customFields];
													copy[idx] = { ...cf, required: e.target.checked };
													setRules({ ...rules, customFields: copy });
												}}
											/>
											Req
										</label>
										<button
											type="button"
											onClick={() => setRules({ ...rules, customFields: rules.customFields.filter((_, i) => i !== idx) })}
											className="col-span-1 text-rose-500 hover:text-rose-700 cursor-pointer"
											aria-label="Remove custom field"
										>
											<Trash2 className="h-3.5 w-3.5" />
										</button>
									</div>
								))}
							</div>
						</Card>
					</div>
				</div>
			)}
		</div>
	);
};
