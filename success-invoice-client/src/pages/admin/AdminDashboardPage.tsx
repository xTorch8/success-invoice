import React, { useCallback, useEffect, useState } from 'react';
import {
  Activity,
  FileText,
  History,
  ShieldCheck,
  UserCheck,
  UserX,
  Users,
  CheckCircle2,
  AlertTriangle,
} from 'lucide-react';
import { adminApi } from '../../api/endpoints';
import { ApiClientError } from '../../api/client';
import { useToast } from '../../contexts/ToastContext';
import type {
  AdminOverview,
  AdminUserListItem,
  AuditLogEntry,
  SortDirection,
  SystemHealth,
} from '../../types/api';
import { DataTable, type DataTableColumn } from '../../components/ui/DataTable';
import { Badge, Button, Card, EmptyState } from '../../components/ui/Primitives';

export const AdminDashboardPage: React.FC = () => {
  const { toast } = useToast();
  const [tab, setTab] = useState<'overview' | 'users' | 'audit'>('overview');

  const [overview, setOverview] = useState<AdminOverview | null>(null);
  const [health, setHealth] = useState<SystemHealth | null>(null);

  // Users table state
  const [users, setUsers] = useState<AdminUserListItem[]>([]);
  const [usersTotal, setUsersTotal] = useState(0);
  const [usersLoading, setUsersLoading] = useState(false);
  const [userSearch, setUserSearch] = useState('');
  const [userStatusFilter, setUserStatusFilter] = useState('all');
  const [userPage, setUserPage] = useState(1);
  const [userPageSize, setUserPageSize] = useState(10);
  const [userSortBy, setUserSortBy] = useState('createdAt');
  const [userSortDir, setUserSortDir] = useState<SortDirection>('desc');

  // Audit logs state
  const [logs, setLogs] = useState<AuditLogEntry[]>([]);
  const [logsTotal, setLogsTotal] = useState(0);
  const [logsLoading, setLogsLoading] = useState(false);
  const [logSearch, setLogSearch] = useState('');
  const [logPage, setLogPage] = useState(1);
  const [logPageSize, setLogPageSize] = useState(10);
  const [logSortBy, setLogSortBy] = useState('createdAt');
  const [logSortDir, setLogSortDir] = useState<SortDirection>('desc');

  const loadOverview = useCallback(async () => {
    const [ov, hl] = await Promise.all([adminApi.getOverview(), adminApi.getSystemHealth()]);
    setOverview(ov);
    setHealth(hl);
  }, []);

  const loadUsers = useCallback(async () => {
    setUsersLoading(true);
    try {
      const res = await adminApi.listUsers({
        pageNumber: userPage,
        pageSize: userPageSize,
        search: userSearch || undefined,
        isActive: userStatusFilter === 'all' ? undefined : userStatusFilter === 'active',
        sortBy: userSortBy,
        sortDirection: userSortDir,
      });
      setUsers(res.items);
      setUsersTotal(res.total_count);
    } finally {
      setUsersLoading(false);
    }
  }, [userPage, userPageSize, userSearch, userStatusFilter, userSortBy, userSortDir]);

  const loadLogs = useCallback(async () => {
    setLogsLoading(true);
    try {
      const res = await adminApi.listAuditLogs({
        pageNumber: logPage,
        pageSize: logPageSize,
        search: logSearch || undefined,
        sortBy: logSortBy,
        sortDirection: logSortDir,
      });
      setLogs(res.items);
      setLogsTotal(res.total_count);
    } finally {
      setLogsLoading(false);
    }
  }, [logPage, logPageSize, logSearch, logSortBy, logSortDir]);

  useEffect(() => {
    loadOverview();
  }, [loadOverview]);

  useEffect(() => {
    if (tab === 'users') loadUsers();
  }, [tab, loadUsers]);

  useEffect(() => {
    if (tab === 'audit') loadLogs();
  }, [tab, loadLogs]);

  const toggleUserStatus = async (u: AdminUserListItem) => {
    const nextActive = !u.isActive;
    const actionWord = nextActive ? 'activate' : 'deactivate';
    if (!window.confirm(`Are you sure you want to ${actionWord} ${u.email}?`)) return;
    try {
      await adminApi.updateUserStatus(u.id, nextActive);
      toast('success', `User ${nextActive ? 'activated' : 'deactivated'}`, u.email);
      loadUsers();
      loadOverview();
    } catch (err) {
      toast('error', 'Action failed', err instanceof ApiClientError ? err.message : 'Unable to update user status');
    }
  };

  const userColumns: DataTableColumn<AdminUserListItem>[] = [
    { key: 'fullName', header: 'Full Name', render: (u) => <span className="font-bold">{u.fullName}</span> },
    { key: 'email', header: 'Email', render: (u) => u.email },
    { key: 'jobTitle', header: 'Job', render: (u) => <span className="text-xs">{u.jobTitle}</span> },
    {
      key: 'isActive',
      header: 'Status',
      render: (u) => (
        <Badge variant={u.isActive ? 'green' : 'red'}>{u.isActive ? 'Active' : 'Deactivated'}</Badge>
      ),
    },
    {
      key: 'emailConfirmed',
      header: 'Verified',
      render: (u) => (
        <Badge variant={u.emailConfirmed ? 'blue' : 'amber'}>{u.emailConfirmed ? 'Confirmed' : 'Pending'}</Badge>
      ),
    },
    {
      key: 'templatesUsed',
      header: 'Templates',
      align: 'center',
      render: (u) => `${u.templatesUsed} / ${u.maxTemplates}`,
    },
    { key: 'invoicesCount', header: 'Invoices', align: 'center', render: (u) => u.invoicesCount },
    {
      key: 'createdAt',
      header: 'Joined',
      render: (u) => new Date(u.createdAt).toLocaleDateString(),
    },
    {
      key: 'actions',
      header: 'Actions',
      sortable: false,
      align: 'right',
      render: (u) => (
        <Button
          variant={u.isActive ? 'outline' : 'secondary'}
          size="sm"
          onClick={() => toggleUserStatus(u)}
        >
          {u.isActive ? (
            <>
              <UserX className="h-3.5 w-3.5 text-rose-600" /> Deactivate
            </>
          ) : (
            <>
              <UserCheck className="h-3.5 w-3.5 text-emerald-600" /> Activate
            </>
          )}
        </Button>
      ),
    },
  ];

  const auditColumns: DataTableColumn<AuditLogEntry>[] = [
    { key: 'createdAt', header: 'Timestamp', render: (a) => new Date(a.createdAt).toLocaleString() },
    { key: 'actorEmail', header: 'Actor', render: (a) => a.actorEmail || 'System' },
    { key: 'action', header: 'Action', render: (a) => <Badge variant="blue">{a.action}</Badge> },
    { key: 'entityType', header: 'Entity', render: (a) => a.entityType },
    { key: 'ipAddress', header: 'IP Address', render: (a) => a.ipAddress || '—' },
  ];

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-xl bg-[#172554] text-white flex items-center justify-center">
            <ShieldCheck className="h-5 w-5" />
          </div>
          <div>
            <h1 className="text-2xl font-extrabold text-[#172554]">Admin Dashboard</h1>
            <p className="text-sm text-slate-600">Platform monitoring, user governance, and security audit logs.</p>
          </div>
        </div>

        <div className="inline-flex rounded-xl bg-white p-1 border border-[#BFDBFE]">
          {(
            [
              ['overview', 'Monitoring & Health', Activity],
              ['users', 'Users', Users],
              ['audit', 'Audit Logs', History],
            ] as const
          ).map(([key, label, Icon]) => (
            <button
              key={key}
              type="button"
              onClick={() => setTab(key)}
              className={`px-3.5 py-2 rounded-lg text-xs font-semibold inline-flex items-center gap-1.5 cursor-pointer ${
                tab === key ? 'bg-[#172554] text-white' : 'text-[#172554] hover:bg-[#EEF6FF]'
              }`}
            >
              <Icon className="h-3.5 w-3.5" /> {label}
            </button>
          ))}
        </div>
      </div>

      {tab === 'overview' && (
        <div className="space-y-6">
          <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">
            <Card className="p-5">
              <p className="text-xs font-semibold uppercase text-slate-500">Total Users</p>
              <p className="text-2xl font-extrabold text-[#172554] mt-1">{overview?.totalUsers ?? 0}</p>
              <p className="text-xs text-slate-500 mt-1">
                {overview?.activeUsers ?? 0} active • {overview?.inactiveUsers ?? 0} deactivated
              </p>
            </Card>
            <Card className="p-5">
              <p className="text-xs font-semibold uppercase text-slate-500">Templates Created</p>
              <p className="text-2xl font-extrabold text-[#172554] mt-1">{overview?.totalTemplates ?? 0}</p>
              <p className="text-xs text-slate-500 mt-1">Across all accounts</p>
            </Card>
            <Card className="p-5">
              <p className="text-xs font-semibold uppercase text-slate-500">Invoices Generated</p>
              <p className="text-2xl font-extrabold text-[#172554] mt-1">{overview?.totalInvoices ?? 0}</p>
              <p className="text-xs text-slate-500 mt-1">
                {overview?.totalCustomers ?? 0} customers • {overview?.totalProducts ?? 0} products
              </p>
            </Card>
            <Card className="p-5">
              <p className="text-xs font-semibold uppercase text-slate-500">Audit Events (24h)</p>
              <p className="text-2xl font-extrabold text-[#172554] mt-1">{overview?.auditEventsLast24Hours ?? 0}</p>
              <p className="text-xs text-slate-500 mt-1">Storage: {overview?.storageProvider || '—'}</p>
            </Card>
          </div>

          <Card className="p-6">
            <div className="flex items-center justify-between mb-4">
              <h2 className="text-base font-bold text-[#172554]">System Health Probes</h2>
              <Badge variant={health?.overallStatus === 'Healthy' ? 'green' : 'red'}>
                {health?.overallStatus || 'Checking...'}
              </Badge>
            </div>
            <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
              {health?.checks.map((chk) => (
                <div
                  key={chk.name}
                  className="p-4 rounded-xl border border-[#DBEAFE] bg-[#EEF6FF]/50 flex items-start justify-between gap-3"
                >
                  <div className="flex items-start gap-2.5">
                    {chk.status === 'Healthy' ? (
                      <CheckCircle2 className="h-5 w-5 text-emerald-600 mt-0.5" />
                    ) : (
                      <AlertTriangle className="h-5 w-5 text-rose-600 mt-0.5" />
                    )}
                    <div>
                      <p className="text-sm font-bold text-[#172554]">{chk.name}</p>
                      <p className="text-xs text-slate-600 mt-0.5">{chk.description}</p>
                    </div>
                  </div>
                  <span className="text-xs font-mono text-slate-500">{chk.durationMs} ms</span>
                </div>
              ))}
            </div>
          </Card>
        </div>
      )}

      {tab === 'users' && (
        <DataTable
          columns={userColumns}
          rows={users}
          rowKey={(u) => u.id}
          isLoading={usersLoading}
          search={userSearch}
          onSearchChange={(val) => {
            setUserSearch(val);
            setUserPage(1);
          }}
          searchPlaceholder="Search users by name, email, or job title..."
          filters={
            <select
              aria-label="Filter users by status"
              value={userStatusFilter}
              onChange={(e) => {
                setUserStatusFilter(e.target.value);
                setUserPage(1);
              }}
              className="rounded-xl border border-[#BFDBFE] bg-white px-3 py-2 text-xs font-semibold text-[#172554]"
            >
              <option value="all">All Users</option>
              <option value="active">Active Only</option>
              <option value="inactive">Deactivated Only</option>
            </select>
          }
          sortBy={userSortBy}
          sortDirection={userSortDir}
          onSortChange={(k) => {
            if (userSortBy === k) setUserSortDir((d) => (d === 'asc' ? 'desc' : 'asc'));
            else {
              setUserSortBy(k);
              setUserSortDir('asc');
            }
          }}
          pageNumber={userPage}
          pageSize={userPageSize}
          totalCount={usersTotal}
          onPageChange={setUserPage}
          onPageSizeChange={(s) => {
            setUserPageSize(s);
            setUserPage(1);
          }}
          emptyState={
            <EmptyState icon={<Users className="h-7 w-7" />} title="No users found" description="Try adjusting your filters." />
          }
        />
      )}

      {tab === 'audit' && (
        <DataTable
          columns={auditColumns}
          rows={logs}
          rowKey={(a) => a.id}
          isLoading={logsLoading}
          search={logSearch}
          onSearchChange={(val) => {
            setLogSearch(val);
            setLogPage(1);
          }}
          searchPlaceholder="Search audit logs by actor, action, entity..."
          sortBy={logSortBy}
          sortDirection={logSortDir}
          onSortChange={(k) => {
            if (logSortBy === k) setLogSortDir((d) => (d === 'asc' ? 'desc' : 'asc'));
            else {
              setLogSortBy(k);
              setLogSortDir('asc');
            }
          }}
          pageNumber={logPage}
          pageSize={logPageSize}
          totalCount={logsTotal}
          onPageChange={setLogPage}
          onPageSizeChange={(s) => {
            setLogPageSize(s);
            setLogPage(1);
          }}
          emptyState={
            <EmptyState
              icon={<FileText className="h-7 w-7" />}
              title="No audit events"
              description="Platform actions will be logged here automatically."
            />
          }
        />
      )}
    </div>
  );
};

