import React from 'react';
import {
  ArrowDown,
  ArrowUp,
  ArrowUpDown,
  ChevronLeft,
  ChevronRight,
  RefreshCw,
  Search,
  AlertTriangle,
} from 'lucide-react';
import type { SortDirection } from '../../types/api';
import { Button } from './Primitives';

export interface DataTableColumn<T> {
  key: string;
  header: string;
  sortable?: boolean;
  align?: 'left' | 'center' | 'right';
  render: (row: T) => React.ReactNode;
}

interface DataTableProps<T> {
  columns: DataTableColumn<T>[];
  rows: T[];
  rowKey: (row: T) => string;
  isLoading: boolean;
  error?: string | null;
  onRetry?: () => void;
  search: string;
  onSearchChange: (value: string) => void;
  searchPlaceholder?: string;
  filters?: React.ReactNode;
  sortBy: string;
  sortDirection: SortDirection;
  onSortChange: (columnKey: string) => void;
  pageNumber: number;
  pageSize: number;
  totalCount: number;
  onPageChange: (page: number) => void;
  onPageSizeChange: (size: number) => void;
  emptyState: React.ReactNode;
}

const PAGE_SIZE_OPTIONS = [10, 25, 50, 100];

export function DataTable<T>({
  columns,
  rows,
  rowKey,
  isLoading,
  error,
  onRetry,
  search,
  onSearchChange,
  searchPlaceholder = 'Search...',
  filters,
  sortBy,
  sortDirection,
  onSortChange,
  pageNumber,
  pageSize,
  totalCount,
  onPageChange,
  onPageSizeChange,
  emptyState,
}: DataTableProps<T>) {
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize));
  const startIdx = totalCount === 0 ? 0 : (pageNumber - 1) * pageSize + 1;
  const endIdx = Math.min(totalCount, pageNumber * pageSize);

  return (
    <div className="bg-white rounded-2xl border border-[#DBEAFE] shadow-xs overflow-hidden">
      {/* Toolbar: Search + Filters */}
      <div className="p-4 border-b border-[#DBEAFE] bg-[#EEF6FF]/45 flex flex-col lg:flex-row gap-3 lg:items-center lg:justify-between">
        <div className="relative flex-1 max-w-md">
          <Search className="h-4 w-4 text-[#3B82F6] absolute left-3.5 top-1/2 -translate-y-1/2 pointer-events-none" />
          <input
            type="search"
            value={search}
            onChange={(e) => onSearchChange(e.target.value)}
            placeholder={searchPlaceholder}
            aria-label={searchPlaceholder}
            className="w-full pl-10 pr-4 py-2 text-sm rounded-xl border border-[#BFDBFE] bg-white text-[#172554] placeholder:text-slate-400 focus:outline-none focus:ring-2 focus:ring-[#93C5FD] focus:border-[#3B82F6]"
          />
        </div>
        {filters && <div className="flex flex-wrap items-center gap-2">{filters}</div>}
      </div>

      {/* Table Content */}
      {error ? (
        <div className="p-10 flex flex-col items-center text-center">
          <AlertTriangle className="h-10 w-10 text-rose-500 mb-3" />
          <p className="text-sm font-semibold text-[#172554]">Could not load records</p>
          <p className="text-xs text-slate-500 mt-1">{error}</p>
          {onRetry && (
            <Button variant="outline" size="sm" onClick={onRetry} className="mt-4">
              <RefreshCw className="h-3.5 w-3.5" /> Retry
            </Button>
          )}
        </div>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full text-left border-collapse">
            <thead>
              <tr className="bg-[#EEF6FF] border-b border-[#DBEAFE]">
                {columns.map((col) => {
                  const isSortable = col.sortable !== false;
                  const isActive = sortBy.toLowerCase() === col.key.toLowerCase();
                  const alignClass =
                    col.align === 'right'
                      ? 'text-right justify-end'
                      : col.align === 'center'
                        ? 'text-center justify-center'
                        : 'text-left justify-start';

                  return (
                    <th
                      key={col.key}
                      scope="col"
                      aria-sort={
                        isActive ? (sortDirection === 'asc' ? 'ascending' : 'descending') : 'none'
                      }
                      className="px-4 py-3 text-xs font-bold uppercase tracking-wider text-[#172554] whitespace-nowrap"
                    >
                      {isSortable ? (
                        <button
                          type="button"
                          onClick={() => onSortChange(col.key)}
                          className={`inline-flex items-center gap-1.5 hover:text-[#2563EB] transition-colors cursor-pointer w-full ${alignClass}`}
                        >
                          <span>{col.header}</span>
                          {isActive ? (
                            sortDirection === 'asc' ? (
                              <ArrowUp className="h-3.5 w-3.5 text-[#2563EB]" />
                            ) : (
                              <ArrowDown className="h-3.5 w-3.5 text-[#2563EB]" />
                            )
                          ) : (
                            <ArrowUpDown className="h-3.5 w-3.5 text-[#93C5FD]" />
                          )}
                        </button>
                      ) : (
                        <div className={`inline-flex items-center w-full ${alignClass}`}>{col.header}</div>
                      )}
                    </th>
                  );
                })}
              </tr>
            </thead>
            <tbody className="divide-y divide-[#EEF6FF] text-sm">
              {isLoading ? (
                Array.from({ length: Math.min(pageSize, 5) }).map((_, rIdx) => (
                  <tr key={rIdx} className="animate-pulse">
                    {columns.map((col) => (
                      <td key={col.key} className="px-4 py-3.5">
                        <div className="h-4 bg-[#DBEAFE]/70 rounded-md w-3/4" />
                      </td>
                    ))}
                  </tr>
                ))
              ) : rows.length === 0 ? (
                <tr>
                  <td colSpan={columns.length}>{emptyState}</td>
                </tr>
              ) : (
                rows.map((row) => (
                  <tr
                    key={rowKey(row)}
                    className="hover:bg-[#EEF6FF]/65 transition-colors"
                  >
                    {columns.map((col) => (
                      <td
                        key={col.key}
                        className={`px-4 py-3.5 text-[#172554] whitespace-nowrap ${
                          col.align === 'right'
                            ? 'text-right'
                            : col.align === 'center'
                              ? 'text-center'
                              : 'text-left'
                        }`}
                      >
                        {col.render(row)}
                      </td>
                    ))}
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      )}

      {/* Footer: Page Size Selector (10, 25, 50, 100) + Pagination Controls */}
      <div className="px-4 py-3 border-t border-[#DBEAFE] bg-[#EEF6FF]/35 flex flex-col sm:flex-row gap-3 sm:items-center sm:justify-between text-xs text-slate-600">
        <div className="flex items-center gap-2">
          <span>Rows per page:</span>
          <select
            aria-label="Rows per page"
            value={pageSize}
            onChange={(e) => onPageSizeChange(Number(e.target.value))}
            className="rounded-lg border border-[#BFDBFE] bg-white px-2.5 py-1 text-xs font-semibold text-[#172554] focus:outline-none focus:ring-2 focus:ring-[#93C5FD]"
          >
            {PAGE_SIZE_OPTIONS.map((opt) => (
              <option key={opt} value={opt}>
                {opt}
              </option>
            ))}
          </select>
          <span className="ml-2">
            Showing <strong className="text-[#172554]">{startIdx}</strong>–
            <strong className="text-[#172554]">{endIdx}</strong> of{' '}
            <strong className="text-[#172554]">{totalCount}</strong>
          </span>
        </div>

        <div className="flex items-center gap-1.5">
          <Button
            variant="outline"
            size="sm"
            disabled={pageNumber <= 1 || isLoading}
            onClick={() => onPageChange(pageNumber - 1)}
            aria-label="Previous page"
          >
            <ChevronLeft className="h-3.5 w-3.5" /> Prev
          </Button>
          <span className="px-2.5 py-1 rounded-lg bg-[#DBEAFE] text-[#172554] font-semibold">
            {pageNumber} / {totalPages}
          </span>
          <Button
            variant="outline"
            size="sm"
            disabled={pageNumber >= totalPages || isLoading}
            onClick={() => onPageChange(pageNumber + 1)}
            aria-label="Next page"
          >
            Next <ChevronRight className="h-3.5 w-3.5" />
          </Button>
        </div>
      </div>
    </div>
  );
}

