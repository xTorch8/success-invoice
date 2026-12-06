import React, { useCallback, useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { LayoutTemplate, Pencil, Plus, Trash2, Lock } from 'lucide-react';
import { templatesApi } from '../../api/endpoints';
import { ApiClientError } from '../../api/client';
import { useAuth } from '../../contexts/AuthContext';
import { useToast } from '../../contexts/ToastContext';
import type { InvoiceTemplate, SortDirection } from '../../types/api';
import { DataTable, type DataTableColumn } from '../../components/ui/DataTable';
import { Badge, Button, EmptyState } from '../../components/ui/Primitives';

export const TemplatesPage: React.FC = () => {
  const { toast } = useToast();
  const { refreshProfile } = useAuth();
  const navigate = useNavigate();

  const [rows, setRows] = useState<InvoiceTemplate[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [quota, setQuota] = useState({ used: 0, max: 2 });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const [search, setSearch] = useState('');
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [presetFilter, setPresetFilter] = useState('');
  const [pageNumber, setPageNumber] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [sortBy, setSortBy] = useState('createdAt');
  const [sortDirection, setSortDirection] = useState<SortDirection>('desc');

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
      const res = await templatesApi.list({
        pageNumber,
        pageSize,
        search: debouncedSearch || undefined,
        pageSizePreset: presetFilter || undefined,
        sortBy,
        sortDirection,
      });
      setRows(res.templates.items);
      setTotalCount(res.templates.total_count);
      setQuota({ used: res.templatesUsed, max: res.maxTemplates });
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : 'Failed to load templates.');
    } finally {
      setLoading(false);
    }
  }, [pageNumber, pageSize, debouncedSearch, presetFilter, sortBy, sortDirection]);

  useEffect(() => {
    load();
  }, [load]);

  const handleSort = (key: string) => {
    if (sortBy === key) {
      setSortDirection((d) => (d === 'asc' ? 'desc' : 'asc'));
    } else {
      setSortBy(key);
      setSortDirection('asc');
    }
    setPageNumber(1);
  };

  const handleDelete = async (t: InvoiceTemplate) => {
    if (!window.confirm(`Delete template "${t.name}"? Existing invoices keep their snapshot.`)) return;
    try {
      await templatesApi.remove(t.id);
      toast('success', 'Template deleted', 'A template quota slot has been freed.');
      await refreshProfile();
      load();
    } catch (err) {
      toast('error', 'Delete failed', err instanceof ApiClientError ? err.message : 'Could not delete template.');
    }
  };

  const limitReached = quota.used >= quota.max;

  const columns: DataTableColumn<InvoiceTemplate>[] = [
    {
      key: 'name',
      header: 'Template Name',
      render: (t) => (
        <div>
          <div className="flex items-center gap-2">
            <span className="font-bold text-[#172554]">{t.name}</span>
            {t.isDefault && <Badge variant="navy">Default</Badge>}
          </div>
          {t.description && <p className="text-xs text-slate-500">{t.description}</p>}
        </div>
      ),
    },
    {
      key: 'pageSizePreset',
      header: 'Paper Size',
      render: (t) => (
        <span className="text-xs font-semibold text-[#1E40AF]">
          {t.pageSizePreset} ({t.pageWidthMm}×{t.pageHeightMm} mm)
        </span>
      ),
    },
    {
      key: 'orientation',
      header: 'Orientation',
      render: (t) => <Badge variant="blue">{t.orientation}</Badge>,
    },
    {
      key: 'isDefault',
      header: 'Numbering Rule',
      render: (t) => (
        <span className="font-mono text-xs bg-[#EEF6FF] px-2 py-1 rounded border border-[#DBEAFE]">
          {t.rules?.numbering?.pattern || 'INV/{YYYY}/{MM}/{SEQ:4}'}
        </span>
      ),
    },
    {
      key: 'updatedAt',
      header: 'Last Updated',
      render: (t) => new Date(t.updatedAt).toLocaleDateString(),
    },
    {
      key: 'actions',
      header: 'Actions',
      sortable: false,
      align: 'right',
      render: (t) => (
        <div className="inline-flex items-center gap-1">
          <Button
            variant="ghost"
            size="sm"
            onClick={() => navigate(`/templates/${t.id}/edit`)}
            aria-label={`Edit ${t.name}`}
          >
            <Pencil className="h-3.5 w-3.5" /> Edit Studio
          </Button>
          <Button
            variant="ghost"
            size="sm"
            onClick={() => handleDelete(t)}
            className="text-rose-600 hover:bg-rose-50"
            aria-label={`Delete ${t.name}`}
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
          <h1 className="text-2xl font-extrabold text-[#172554]">Master Invoice Template</h1>
          <p className="text-sm text-slate-600 mt-0.5">
            Design custom drag-and-drop invoice layouts for any paper size with your own numbering rules.
          </p>
        </div>

        <div className="flex items-center gap-3">
          <Badge variant={limitReached ? 'amber' : 'blue'} className="py-1.5 px-3">
            Quota: {quota.used} / {quota.max} Templates
          </Badge>
          {limitReached ? (
            <Button disabled title="Maximum template quota reached in v1.0.0">
              <Lock className="h-4 w-4" /> Limit Reached ({quota.max})
            </Button>
          ) : (
            <Link to="/templates/new">
              <Button>
                <Plus className="h-4 w-4" /> New Template
              </Button>
            </Link>
          )}
        </div>
      </div>

      {limitReached && (
        <div className="rounded-2xl bg-amber-50 border border-amber-200 px-4 py-3 text-xs text-amber-900 flex items-center justify-between gap-3">
          <span>
            <strong>v1.0.0 Free Plan Limit:</strong> You are using all {quota.max} template slots. Edit an existing template or delete one to create a new layout. Higher limits will be available with subscription plans in v2.0.0.
          </span>
        </div>
      )}

      <DataTable
        columns={columns}
        rows={rows}
        rowKey={(t) => t.id}
        isLoading={loading}
        error={error}
        onRetry={load}
        search={search}
        onSearchChange={setSearch}
        searchPlaceholder="Search templates by name or description..."
        filters={
          <select
            aria-label="Filter by paper size"
            value={presetFilter}
            onChange={(e) => {
              setPresetFilter(e.target.value);
              setPageNumber(1);
            }}
            className="rounded-xl border border-[#BFDBFE] bg-white px-3 py-2 text-xs font-semibold text-[#172554]"
          >
            <option value="">All Paper Sizes</option>
            <option value="A4">A4</option>
            <option value="A5">A5</option>
            <option value="A6">A6</option>
            <option value="Letter">US Letter</option>
            <option value="HalfLetter">Half Letter</option>
            <option value="Thermal80mm">Thermal 80mm</option>
            <option value="Thermal58mm">Thermal 58mm</option>
            <option value="Custom">Custom</option>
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
            icon={<LayoutTemplate className="h-7 w-7" />}
            title="No invoice templates yet"
            description="Create your first drag-and-drop invoice template with custom paper size and numbering rules."
            action={
              <Link to="/templates/new">
                <Button>
                  <Plus className="h-4 w-4" /> Create First Template
                </Button>
              </Link>
            }
          />
        }
      />
    </div>
  );
};

