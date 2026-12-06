import React, { useState } from "react";
import {
	ArrowDown,
	ArrowRight,
	ArrowUp,
	Badge,
	Circle,
	Copy,
	Diamond,
	Eraser,
	Eye,
	EyeOff,
	FileText,
	Grid3X3,
	Hexagon,
	Image as ImageIcon,
	ImagePlus,
	Layers,
	LayoutTemplate,
	Lock,
	MessageSquare,
	Minus,
	Palette,
	Pentagon,
	Search,
	Shapes,
	Sparkles,
	Square,
	Star,
	Table2,
	Trash2,
	Triangle,
	Type,
	Unlock,
} from "lucide-react";
import type { CanvasElement, PageMargins, PageOrientation, PageSizePreset, TemplateLayoutSchema } from "../../types/api";
import { ELEMENT_PALETTE, PAPER_SIZE_PRESETS, type PaletteItem } from "./templateDefaults";
import { Input, Select } from "../ui/Primitives";

export type LeftStudioTab = "elements" | "layers" | "page" | "presets";

interface StudioLeftPanelProps {
	activeTab: LeftStudioTab;
	onTabChange: (tab: LeftStudioTab) => void;
	layout: TemplateLayoutSchema;
	selectedId: string | null;
	onSelect: (id: string | null) => void;
	onAddElement: (item: PaletteItem) => void;
	onUpdateElement: (id: string, patch: Partial<CanvasElement>, commit?: boolean) => void;
	onDeleteElement: (id: string) => void;
	onDuplicateElement: (el: CanvasElement) => void;
	onUpdateLayout: (patch: Partial<TemplateLayoutSchema>, commit?: boolean) => void;
	preset: PageSizePreset;
	onPresetChange: (p: PageSizePreset) => void;
	customWidthMm: number;
	customHeightMm: number;
	onCustomWidthChange: (w: number) => void;
	onCustomHeightChange: (h: number) => void;
	orientation: PageOrientation;
	onOrientationChange: (o: PageOrientation) => void;
	margins: PageMargins;
	onMarginsChange: (m: PageMargins) => void;
	isDefault: boolean;
	onIsDefaultChange: (v: boolean) => void;
	onApplyStarter: (kind: "blank" | "modern" | "executive" | "sidebar") => void;
}

const CANVAS_BG_SWATCHES = ["#FFFFFF", "#EEF6FF", "#DBEAFE", "#F8FAFC", "#FFFBEB", "#FEF2F2", "#ECFDF5", "#172554"];

const renderPaletteIcon = (item: PaletteItem) => {
	if (item.type === "shape_rect") return <Square className="h-4 w-4 text-[#2563EB]" />;
	if (item.type === "shape_badge_pill") return <Badge className="h-4 w-4 text-[#2563EB]" />;
	if (item.type === "shape_circle") return <Circle className="h-4 w-4 text-[#2563EB]" />;
	if (item.type === "shape_triangle") return <Triangle className="h-4 w-4 text-[#2563EB]" />;
	if (item.type === "shape_diamond") return <Diamond className="h-4 w-4 text-[#2563EB]" />;
	if (item.type === "shape_pentagon") return <Pentagon className="h-4 w-4 text-[#2563EB]" />;
	if (item.type === "shape_hexagon") return <Hexagon className="h-4 w-4 text-[#2563EB]" />;
	if (item.type === "shape_star") return <Star className="h-4 w-4 text-[#2563EB]" />;
	if (item.type === "shape_parallelogram") return <Shapes className="h-4 w-4 text-[#2563EB]" />;
	if (item.type === "shape_arrow_right") return <ArrowRight className="h-4 w-4 text-[#2563EB]" />;
	if (item.type === "shape_callout") return <MessageSquare className="h-4 w-4 text-[#2563EB]" />;
	if (item.type === "shape_line") return <Minus className="h-4 w-4 text-[#2563EB]" />;
	if (item.type === "image") return <ImagePlus className="h-4 w-4 text-[#1D4ED8]" />;
	if (item.type === "logo") return <ImageIcon className="h-4 w-4 text-[#1D4ED8]" />;
	if (item.type === "line_items_table") return <Table2 className="h-4 w-4 text-[#1D4ED8]" />;
	if (item.type === "custom_table") return <Grid3X3 className="h-4 w-4 text-[#1D4ED8]" />;
	if (item.type === "custom_text" || item.type === "dynamic_field") return <Type className="h-4 w-4 text-[#1D4ED8]" />;
	return <FileText className="h-4 w-4 text-[#2563EB]" />;
};

export const StudioLeftPanel: React.FC<StudioLeftPanelProps> = ({
	activeTab,
	onTabChange,
	layout,
	selectedId,
	onSelect,
	onAddElement,
	onUpdateElement,
	onDeleteElement,
	onDuplicateElement,
	onUpdateLayout,
	preset,
	onPresetChange,
	customWidthMm,
	customHeightMm,
	onCustomWidthChange,
	onCustomHeightChange,
	orientation,
	onOrientationChange,
	margins,
	onMarginsChange,
	isDefault,
	onIsDefaultChange,
	onApplyStarter,
}) => {
	const [search, setSearch] = useState("");

	const railButtons: Array<{ id: LeftStudioTab; label: string; icon: React.ComponentType<{ className?: string }> }> = [
		{ id: "elements", label: "Elements", icon: Shapes },
		{ id: "layers", label: "Layers", icon: Layers },
		{ id: "page", label: "Page", icon: Palette },
		{ id: "presets", label: "Templates", icon: Sparkles },
	];

	const term = search.trim().toLowerCase();
	const filteredPalette = term
		? ELEMENT_PALETTE.filter((i) => i.label.toLowerCase().includes(term) || i.description.toLowerCase().includes(term))
		: ELEMENT_PALETTE;

	const shapesList = filteredPalette.filter((i) => i.category === "shapes");
	const mediaTextList = filteredPalette.filter((i) => i.category === "media_text");
	const tablesDataList = filteredPalette.filter((i) => i.category === "tables_data");

	const sortedLayers = [...layout.elements].sort((a, b) => b.zIndex - a.zIndex);

	const renderPaletteCard = (item: PaletteItem) => (
		<button
			key={item.id}
			type="button"
			draggable
			onDragStart={(e) => {
				e.dataTransfer.setData("application/x-si-palette-id", item.id);
				e.dataTransfer.effectAllowed = "copy";
			}}
			onClick={() => onAddElement(item)}
			title={`Click or drag "${item.label}" onto canvas`}
			className="flex flex-col items-start gap-1 p-2.5 rounded-xl border border-[#DBEAFE] bg-white hover:border-[#3B82F6] hover:bg-[#EEF6FF]/70 hover:shadow-xs transition-all text-left cursor-grab active:cursor-grabbing"
		>
			<div className="h-7 w-7 rounded-lg bg-[#EEF6FF] flex items-center justify-center">{renderPaletteIcon(item)}</div>
			<span className="text-[11px] font-bold text-[#172554] leading-tight">{item.label}</span>
			<span className="text-[10px] text-slate-500 leading-tight line-clamp-1">{item.description}</span>
		</button>
	);

	return (
		<div className="flex h-full bg-white border-r border-[#DBEAFE] shrink-0">
			{/* Canva-style Vertical Icon Rail */}
			<div className="w-16 bg-[#172554] text-white flex flex-col items-center py-3 gap-1.5 shrink-0">
				{railButtons.map(({ id, label, icon: Icon }) => {
					const active = activeTab === id;
					return (
						<button
							key={id}
							type="button"
							onClick={() => onTabChange(id)}
							className={`w-13 py-2.5 rounded-xl flex flex-col items-center gap-1 transition-all cursor-pointer ${
								active ? "bg-[#2563EB] text-white shadow-sm" : "text-[#BFDBFE] hover:bg-white/10 hover:text-white"
							}`}
						>
							<Icon className="h-4 w-4" />
							<span className="text-[10px] font-semibold">{label}</span>
						</button>
					);
				})}
			</div>

			{/* Tool Drawer */}
			<div className="w-68 flex flex-col h-full overflow-hidden">
				{activeTab === "elements" && (
					<>
						<div className="p-3 border-b border-[#EEF6FF]">
							<div className="relative">
								<Search className="h-3.5 w-3.5 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
								<input
									type="search"
									value={search}
									onChange={(e) => setSearch(e.target.value)}
									placeholder="Search shapes, text, blocks..."
									className="w-full pl-8 pr-3 py-1.5 rounded-xl border border-[#BFDBFE] bg-[#EEF6FF]/50 text-xs text-[#172554] focus:outline-none focus:bg-white focus:ring-2 focus:ring-[#93C5FD]"
								/>
							</div>
							<p className="text-[10px] text-slate-500 mt-1.5">Drag onto canvas or click to add.</p>
						</div>

						<div className="flex-1 overflow-y-auto p-3 space-y-4">
							{shapesList.length > 0 && (
								<div className="space-y-2">
									<p className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Shapes & Lines (Double-click to type inside)</p>
									<div className="grid grid-cols-2 gap-2">{shapesList.map(renderPaletteCard)}</div>
								</div>
							)}

							{mediaTextList.length > 0 && (
								<div className="space-y-2">
									<p className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Images, Text & Tokens</p>
									<div className="grid grid-cols-2 gap-2">{mediaTextList.map(renderPaletteCard)}</div>
								</div>
							)}

							{tablesDataList.length > 0 && (
								<div className="space-y-2">
									<p className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Tables & Invoice Data</p>
									<div className="grid grid-cols-2 gap-2">{tablesDataList.map(renderPaletteCard)}</div>
								</div>
							)}
						</div>
					</>
				)}

				{activeTab === "layers" && (
					<div className="flex flex-col h-full">
						<div className="px-3.5 py-3 border-b border-[#EEF6FF] flex items-center justify-between">
							<span className="text-xs font-extrabold uppercase tracking-wider text-[#172554]">Layers ({layout.elements.length})</span>
							<span className="text-[10px] text-slate-400">Front → Back</span>
						</div>
						<div className="flex-1 overflow-y-auto p-2.5 space-y-1.5">
							{sortedLayers.length === 0 ? (
								<p className="text-xs text-slate-500 text-center py-8">No elements yet. Add shapes or blocks from the Elements tab.</p>
							) : (
								sortedLayers.map((el) => {
									const isSel = selectedId === el.id;
									return (
										<div
											key={el.id}
											onClick={() => onSelect(el.id)}
											className={`group flex items-center gap-1.5 px-2.5 py-2 rounded-xl border text-xs cursor-pointer transition-all ${
												isSel
													? "bg-[#DBEAFE] border-[#3B82F6] text-[#172554] font-semibold"
													: "bg-white border-[#EEF6FF] hover:bg-[#EEF6FF]/60 text-slate-700"
											}`}
										>
											<span className="text-[10px] font-mono text-slate-400 w-4">z{el.zIndex}</span>
											<span className="flex-1 truncate">{el.label}</span>

											<div className="flex items-center gap-0.5" onClick={(e) => e.stopPropagation()}>
												<button
													type="button"
													title="Bring Forward"
													onClick={() => onUpdateElement(el.id, { zIndex: el.zIndex + 1 }, true)}
													className="p-1 rounded hover:bg-white text-slate-500 cursor-pointer"
												>
													<ArrowUp className="h-3 w-3" />
												</button>
												<button
													type="button"
													title="Send Backward"
													onClick={() => onUpdateElement(el.id, { zIndex: Math.max(1, el.zIndex - 1) }, true)}
													className="p-1 rounded hover:bg-white text-slate-500 cursor-pointer"
												>
													<ArrowDown className="h-3 w-3" />
												</button>
												<button
													type="button"
													title={el.visible ? "Hide" : "Show"}
													onClick={() => onUpdateElement(el.id, { visible: !el.visible }, true)}
													className="p-1 rounded hover:bg-white text-slate-500 cursor-pointer"
												>
													{el.visible ? <Eye className="h-3 w-3" /> : <EyeOff className="h-3 w-3 text-slate-400" />}
												</button>
												<button
													type="button"
													title={el.locked ? "Unlock" : "Lock"}
													onClick={() => onUpdateElement(el.id, { locked: !el.locked }, true)}
													className="p-1 rounded hover:bg-white text-slate-500 cursor-pointer"
												>
													{el.locked ? <Lock className="h-3 w-3 text-amber-600" /> : <Unlock className="h-3 w-3" />}
												</button>
												<button
													type="button"
													title="Duplicate"
													onClick={() => onDuplicateElement(el)}
													className="p-1 rounded hover:bg-white text-slate-500 cursor-pointer"
												>
													<Copy className="h-3 w-3" />
												</button>
												<button
													type="button"
													title="Delete"
													onClick={() => onDeleteElement(el.id)}
													className="p-1 rounded hover:bg-rose-50 text-rose-500 cursor-pointer"
												>
													<Trash2 className="h-3 w-3" />
												</button>
											</div>
										</div>
									);
								})
							)}
						</div>
					</div>
				)}

				{activeTab === "page" && (
					<div className="flex-1 overflow-y-auto p-3.5 space-y-4">
						<div className="space-y-2.5">
							<p className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Paper Size & Orientation</p>
							<Select label="Paper Preset" value={preset} onChange={(e) => onPresetChange(e.target.value as PageSizePreset)}>
								{(Object.keys(PAPER_SIZE_PRESETS) as PageSizePreset[]).map((p) => (
									<option key={p} value={p}>
										{PAPER_SIZE_PRESETS[p].label}
									</option>
								))}
							</Select>

							{preset === "Custom" && (
								<div className="grid grid-cols-2 gap-2">
									<Input
										label="Width (mm)"
										type="number"
										min={50}
										max={420}
										value={customWidthMm}
										onChange={(e) => onCustomWidthChange(Number(e.target.value))}
									/>
									<Input
										label="Height (mm)"
										type="number"
										min={50}
										max={600}
										value={customHeightMm}
										onChange={(e) => onCustomHeightChange(Number(e.target.value))}
									/>
								</div>
							)}

							<div className="grid grid-cols-2 gap-2">
								{(["Portrait", "Landscape"] as PageOrientation[]).map((ori) => (
									<button
										key={ori}
										type="button"
										onClick={() => onOrientationChange(ori)}
										className={`py-2 rounded-xl text-xs font-semibold border cursor-pointer transition-all ${
											orientation === ori
												? "bg-[#DBEAFE] border-[#2563EB] text-[#172554]"
												: "bg-white border-[#DBEAFE] text-slate-600 hover:bg-[#EEF6FF]"
										}`}
									>
										{ori}
									</button>
								))}
							</div>
						</div>

						{/* Canvas Background Settings */}
						<div className="border-t border-[#EEF6FF] pt-3 space-y-2.5">
							<p className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Canvas Background</p>

							<div className="grid grid-cols-2 gap-2">
								{(["solid", "gradient"] as const).map((bgType) => (
									<button
										key={bgType}
										type="button"
										onClick={() => onUpdateLayout({ canvasBackgroundType: bgType }, true)}
										className={`py-1.5 rounded-xl text-xs font-semibold capitalize border cursor-pointer ${
											(layout.canvasBackgroundType || "solid") === bgType
												? "bg-[#DBEAFE] border-[#2563EB] text-[#172554]"
												: "bg-white border-[#DBEAFE] text-slate-600"
										}`}
									>
										{bgType}
									</button>
								))}
							</div>

							<div className="flex items-center gap-2">
								<input
									type="color"
									aria-label="Invoice Paper Background Color"
									value={layout.canvasBackgroundColor || "#FFFFFF"}
									onChange={(e) => onUpdateLayout({ canvasBackgroundColor: e.target.value }, true)}
									className="h-9 w-12 rounded-lg border border-[#BFDBFE] cursor-pointer"
								/>
								<input
									type="text"
									value={layout.canvasBackgroundColor || "#FFFFFF"}
									onChange={(e) => onUpdateLayout({ canvasBackgroundColor: e.target.value }, true)}
									className="flex-1 rounded-xl border border-[#BFDBFE] px-2.5 py-1.5 font-mono text-xs text-[#172554]"
								/>
							</div>

							<div className="flex flex-wrap gap-1.5">
								{CANVAS_BG_SWATCHES.map((hex) => (
									<button
										key={hex}
										type="button"
										title={hex}
										onClick={() => onUpdateLayout({ canvasBackgroundColor: hex }, true)}
										className={`h-6 w-6 rounded-full border cursor-pointer ${
											(layout.canvasBackgroundColor || "#FFFFFF").toUpperCase() === hex
												? "ring-2 ring-[#2563EB] border-[#2563EB]"
												: "border-slate-300"
										}`}
										style={{ backgroundColor: hex }}
									/>
								))}
							</div>

							{layout.canvasBackgroundType === "gradient" && (
								<div className="space-y-2 pt-1">
									<div className="flex items-center gap-2">
										<span className="text-[11px] font-semibold text-[#172554] w-16">End Color</span>
										<input
											type="color"
											value={layout.canvasGradientEndColor || "#DBEAFE"}
											onChange={(e) => onUpdateLayout({ canvasGradientEndColor: e.target.value }, true)}
											className="h-8 w-12 rounded-lg border border-[#BFDBFE] cursor-pointer"
										/>
									</div>
									<div className="space-y-1">
										<div className="flex justify-between text-[11px] text-slate-600">
											<span>Gradient Angle</span>
											<span className="font-mono">{layout.canvasGradientAngle ?? 135}°</span>
										</div>
										<input
											type="range"
											min={0}
											max={360}
											value={layout.canvasGradientAngle ?? 135}
											onChange={(e) => onUpdateLayout({ canvasGradientAngle: Number(e.target.value) }, true)}
											className="w-full accent-[#2563EB]"
										/>
									</div>
								</div>
							)}
						</div>

						{/* Page Border & Margins */}
						<div className="border-t border-[#EEF6FF] pt-3 space-y-2.5">
							<p className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Page Frame & Margin Guides (mm)</p>
							<div className="grid grid-cols-2 gap-2 items-end">
								<label className="text-[11px] font-semibold text-[#172554]">
									Page Border Color
									<input
										type="color"
										value={layout.canvasBorderColor && layout.canvasBorderColor !== "transparent" ? layout.canvasBorderColor : "#93C5FD"}
										onChange={(e) => onUpdateLayout({ canvasBorderColor: e.target.value }, true)}
										className="mt-1 w-full h-8 rounded-lg border border-[#BFDBFE] cursor-pointer"
									/>
								</label>
								<Input
									label="Frame Width (pt)"
									type="number"
									min={0}
									max={10}
									value={layout.canvasBorderWidthPt ?? 0}
									onChange={(e) => onUpdateLayout({ canvasBorderWidthPt: Number(e.target.value) }, true)}
								/>
							</div>

							<div className="grid grid-cols-4 gap-1.5">
								{(["top", "right", "bottom", "left"] as const).map((side) => (
									<Input
										key={side}
										label={side[0].toUpperCase()}
										type="number"
										min={0}
										max={40}
										value={margins[side]}
										onChange={(e) => onMarginsChange({ ...margins, [side]: Number(e.target.value) })}
									/>
								))}
							</div>

							<label className="flex items-center gap-2 text-xs font-semibold text-[#172554] pt-1">
								<input type="checkbox" checked={isDefault} onChange={(e) => onIsDefaultChange(e.target.checked)} />
								Set as default invoice template
							</label>
						</div>
					</div>
				)}

				{activeTab === "presets" && (
					<div className="flex-1 overflow-y-auto p-3.5 space-y-2.5">
						<p className="text-[10px] font-extrabold uppercase tracking-wider text-slate-500">Starting Layouts</p>
						<p className="text-[11px] text-slate-500">
							Start completely blank or pick a design foundation and customize every shape and color freely.
						</p>

						{(
							[
								{
									id: "blank",
									title: "Blank Canvas (From Scratch)",
									desc: "Empty paper sheet — build freely using shapes, lines, logos, and fields.",
									icon: Eraser,
									swatch: "from-white to-[#F8FAFC]",
								},
								{
									id: "modern",
									title: "Modern Baby Blue",
									desc: "Balanced two-column header with soft Baby Blue highlight cards.",
									icon: LayoutTemplate,
									swatch: "from-[#EEF6FF] to-[#BFDBFE]",
								},
								{
									id: "executive",
									title: "Executive Navy Banner",
									desc: "Full-width dark navy top header bar with crisp Baby Blue accent stripe.",
									icon: Sparkles,
									swatch: "from-[#172554] to-[#2563EB]",
								},
								{
									id: "sidebar",
									title: "Minimalist Left Sidebar",
									desc: "Left vertical Baby Blue branding rail with spacious right invoice body.",
									icon: Layers,
									swatch: "from-[#DBEAFE] to-[#FFFFFF]",
								},
							] as const
						).map((card) => {
							const Icon = card.icon;
							return (
								<button
									key={card.id}
									type="button"
									onClick={() => onApplyStarter(card.id)}
									className="w-full p-3 rounded-xl border border-[#DBEAFE] hover:border-[#2563EB] hover:shadow-sm bg-white text-left transition-all cursor-pointer space-y-1.5"
								>
									<div className={`h-8 w-full rounded-lg bg-gradient-to-r ${card.swatch} border border-[#DBEAFE] flex items-center px-2.5`}>
										<Icon className={`h-4 w-4 ${card.id === "executive" ? "text-white" : "text-[#172554]"}`} />
									</div>
									<p className="text-xs font-bold text-[#172554]">{card.title}</p>
									<p className="text-[10px] text-slate-500 leading-snug">{card.desc}</p>
								</button>
							);
						})}
					</div>
				)}
			</div>
		</div>
	);
};
