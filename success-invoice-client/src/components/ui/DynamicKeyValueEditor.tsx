import React, { useEffect, useRef, useState } from "react";
import { Plus, Trash2 } from "lucide-react";
import { Button } from "./Primitives";

interface EditableRow {
	id: string;
	key: string;
	value: string;
}

interface Props {
	label?: string;
	value: Record<string, string>;
	onChange: (next: Record<string, string>) => void;
}

const makeId = () => `kv_${Date.now().toString(36)}_${Math.random().toString(36).slice(2, 6)}`;

const toRecord = (rows: EditableRow[]): Record<string, string> => {
	const result: Record<string, string> = {};
	for (const row of rows) {
		const k = row.key.trim();
		if (k) {
			result[k] = row.value.trim();
		}
	}
	return result;
};

const recordsEqual = (a: Record<string, string>, b: Record<string, string>) => {
	const aKeys = Object.keys(a);
	const bKeys = Object.keys(b);
	if (aKeys.length !== bKeys.length) return false;
	return aKeys.every((k) => b[k] === a[k]);
};

export const DynamicKeyValueEditor: React.FC<Props> = ({ label = "Other Information (Dynamic Fields)", value, onChange }) => {
	const safeValue = value ?? {};
	const [rows, setRows] = useState<EditableRow[]>(() => {
		const initial = Object.entries(safeValue).map(([k, v]) => ({ id: makeId(), key: k, value: v }));
		return initial.length > 0 ? initial : [{ id: makeId(), key: "", value: "" }];
	});

	const lastEmittedRef = useRef<Record<string, string>>(safeValue);

	// Sync only when parent replaces `value` externally (e.g. switching between Create / Edit records)
	useEffect(() => {
		const nextSafe = value ?? {};
		if (!recordsEqual(nextSafe, lastEmittedRef.current)) {
			lastEmittedRef.current = nextSafe;
			const rebuilt = Object.entries(nextSafe).map(([k, v]) => ({ id: makeId(), key: k, value: v }));
			setRows(rebuilt.length > 0 ? rebuilt : [{ id: makeId(), key: "", value: "" }]);
		}
	}, [value]);

	const commit = (nextRows: EditableRow[]) => {
		setRows(nextRows);
		const nextRecord = toRecord(nextRows);
		lastEmittedRef.current = nextRecord;
		onChange(nextRecord);
	};

	const handleRowChange = (id: string, field: "key" | "value", nextVal: string) => {
		const nextRows = rows.map((r) => (r.id === id ? { ...r, [field]: nextVal } : r));
		commit(nextRows);
	};

	const handleAddRow = () => {
		if (rows.length >= 30) return;
		setRows((prev) => [...prev, { id: makeId(), key: "", value: "" }]);
	};

	const handleRemoveRow = (id: string) => {
		const filtered = rows.filter((r) => r.id !== id);
		const nextRows = filtered.length > 0 ? filtered : [{ id: makeId(), key: "", value: "" }];
		commit(nextRows);
	};

	const populatedCount = Object.keys(toRecord(rows)).length;
	const seenKeys = new Set<string>();
	let hasDuplicateKeys = false;
	for (const row of rows) {
		const normalized = row.key.trim().toLowerCase();
		if (!normalized) continue;
		if (seenKeys.has(normalized)) {
			hasDuplicateKeys = true;
			break;
		}
		seenKeys.add(normalized);
	}

	return (
		<div className="space-y-2.5 rounded-xl border border-[#DBEAFE] bg-[#EEF6FF]/50 p-3.5">
			<div className="flex items-center justify-between gap-2">
				<div>
					<span className="text-xs font-bold text-[#172554]">{label}</span>
					<p className="text-[11px] text-slate-500">Fields are saved automatically as you type.</p>
				</div>
				<div className="flex items-center gap-2">
					<span className="text-[11px] text-slate-500">{populatedCount} / 30</span>
					<Button type="button" variant="secondary" size="sm" onClick={handleAddRow} disabled={rows.length >= 30}>
						<Plus className="h-3.5 w-3.5" /> Add Field
					</Button>
				</div>
			</div>

			{hasDuplicateKeys && (
				<p className="text-[11px] font-medium text-amber-700 bg-amber-50 border border-amber-200 rounded-lg px-2.5 py-1.5">
					Duplicate field names detected — only the last value for a repeated name will be saved.
				</p>
			)}

			<div className="space-y-2">
				{rows.map((row, idx) => (
					<div key={row.id} className="grid grid-cols-12 gap-2 items-center">
						<input
							type="text"
							value={row.key}
							onChange={(e) => handleRowChange(row.id, "key", e.target.value)}
							onKeyDown={(e) => {
								if (e.key === "Enter") {
									e.preventDefault();
								}
							}}
							placeholder="Field name (e.g., Branch, NPWP)"
							aria-label={`Field name ${idx + 1}`}
							className="col-span-5 rounded-lg border border-[#BFDBFE] bg-white px-2.5 py-1.5 text-xs font-medium text-[#172554] focus:outline-none focus:ring-2 focus:ring-[#93C5FD]"
						/>
						<input
							type="text"
							value={row.value}
							onChange={(e) => handleRowChange(row.id, "value", e.target.value)}
							placeholder="Value"
							aria-label={row.key ? `Value for ${row.key}` : `Field value ${idx + 1}`}
							onKeyDown={(e) => {
								if (e.key === "Enter") {
									e.preventDefault();
									handleAddRow();
								}
							}}
							className="col-span-6 rounded-lg border border-[#BFDBFE] bg-white px-2.5 py-1.5 text-xs text-[#172554] focus:outline-none focus:ring-2 focus:ring-[#93C5FD]"
						/>
						<button
							type="button"
							onClick={() => handleRemoveRow(row.id)}
							aria-label={row.key ? `Remove ${row.key}` : `Remove field ${idx + 1}`}
							className="col-span-1 flex justify-center text-rose-500 hover:text-rose-700 cursor-pointer"
						>
							<Trash2 className="h-4 w-4" />
						</button>
					</div>
				))}
			</div>
		</div>
	);
};
