'use client';

// Cases — triage board and register of assistance requests.
// GET /api/requests (server-side filters) + every case action via RequestDetailSheet.

import * as React from 'react';
import { useQuery } from '@tanstack/react-query';
import { ClipboardList, Columns3, Download, List, RefreshCw, ShieldAlert, TimerOff } from 'lucide-react';
import { AppShell } from '@/components/layout/app-shell';
import { Button } from '@/components/ui/button';
import { requests } from '@/lib/ops/api';
import type { AssistanceRequest, RequestStatus } from '@/lib/ops/types';
import { useCrisisScope } from '@/components/ops/crisis-scope';
import { RequestDetailSheet } from '@/components/ops/request-detail';
import {
  DataState,
  DataTable,
  FilterBar,
  NativeSelect,
  OpsPage,
  PageHeader,
  Pill,
  SearchInput,
  fmtAgo,
  fmtNum,
  humanize,
  opts,
  type Column,
} from '@/components/ops/kit';
import { cn } from '@/lib/utils';

const STATUSES: RequestStatus[] = ['submitted', 'underreview', 'verified', 'approved', 'allocated', 'dispatched', 'escalated', 'delivered', 'closed', 'rejected', 'merged'];
const CATEGORIES = ['food', 'water', 'shelter', 'medical', 'clothing', 'sanitation', 'education', 'psychosocial', 'transport', 'other'];
const PRIORITIES = ['critical', 'high', 'medium', 'low'];

const LANES: { id: string; label: string; statuses: RequestStatus[]; color: string }[] = [
  { id: 'intake', label: 'Intake', statuses: ['submitted'], color: 'border-t-blue-500' },
  { id: 'review', label: 'Review & verify', statuses: ['underreview', 'verified'], color: 'border-t-amber-500' },
  { id: 'approved', label: 'Approved', statuses: ['approved'], color: 'border-t-emerald-500' },
  { id: 'fulfil', label: 'Allocated & en route', statuses: ['allocated', 'dispatched'], color: 'border-t-purple-500' },
  { id: 'escalated', label: 'Escalated', statuses: ['escalated'], color: 'border-t-red-500' },
  { id: 'done', label: 'Delivered', statuses: ['delivered'], color: 'border-t-slate-400' },
];

function useDebounced<T>(v: T, ms = 350) {
  const [d, setD] = React.useState(v);
  React.useEffect(() => {
    const t = setTimeout(() => setD(v), ms);
    return () => clearTimeout(t);
  }, [v, ms]);
  return d;
}

export default function CasesPage() {
  const { crisisId } = useCrisisScope();
  const [view, setView] = React.useState<'board' | 'table'>('board');
  const [search, setSearch] = React.useState('');
  const [status, setStatus] = React.useState('all');
  const [category, setCategory] = React.useState('all');
  const [urgency, setUrgency] = React.useState('all');
  const [overdue, setOverdue] = React.useState(false);
  const [suspicious, setSuspicious] = React.useState(false);
  const [openId, setOpenId] = React.useState<string | null>(null);
  const term = useDebounced(search);

  // Accept ?search= and ?caseId=/?id= without useSearchParams (keeps the page statically renderable).
  React.useEffect(() => {
    const sp = new URLSearchParams(window.location.search);
    const s = sp.get('search');
    const c = sp.get('caseId') || sp.get('id');
    // eslint-disable-next-line react-hooks/set-state-in-effect -- one-time read of the URL after hydration
    if (s) setSearch(s);
    if (c) setOpenId(c);
  }, []);

  const params = {
    crisisEventId: crisisId || undefined,
    search: term.trim() || undefined,
    status: status === 'all' ? undefined : status,
    category: category === 'all' ? undefined : category,
    urgency: urgency === 'all' ? undefined : urgency,
    overdue: overdue || undefined,
    suspicious: suspicious || undefined,
    pageSize: 200,
  };
  const q = useQuery({
    queryKey: ['ops', 'requests', 'list', params],
    queryFn: () => requests.list(params),
    refetchInterval: (query) => {
      const items = query.state.data?.items ?? [];
      return items.some((r) => r.aiStatus === 'analysing') ? 3_000 : false;
    },
  });
  const rows = React.useMemo(() => q.data?.items ?? [], [q.data]);
  const total = q.data?.totalCount ?? 0;

  const columns: Column<AssistanceRequest>[] = [
    { key: 'ref', header: 'Reference', cell: (r) => <span className="font-mono text-[11px]">{r.referenceNumber}</span> },
    {
      key: 'title',
      header: 'Case',
      cell: (r) => (
        <div className="min-w-0 max-w-xs">
          <p className="truncate font-medium">{r.title || humanize(r.category)}</p>
          <p className="truncate text-[11px] text-muted-foreground">{r.citizenName}</p>
        </div>
      ),
    },
    { key: 'cat', header: 'Category', hideSm: true, cell: (r) => humanize(r.category) },
    { key: 'prio', header: 'Priority', cell: (r) => <Pill value={r.priority} /> },
    { key: 'score', header: 'Urgency', hideSm: true, cell: (r) => <span className="tabular-nums">{Math.round(r.urgencyScore)}</span> },
    { key: 'status', header: 'Status', cell: (r) => <Pill value={r.status} /> },
    { key: 'district', header: 'District', hideSm: true, cell: (r) => r.location?.district || '—' },
    { key: 'assigned', header: 'Assigned', hideSm: true, cell: (r) => r.assignedTeam || r.assignedTo || <span className="text-muted-foreground">—</span> },
    {
      key: 'flags',
      header: '',
      cell: (r) => (
        <span className="flex items-center gap-1">
          {r.isFlaggedSuspicious && <ShieldAlert className="size-3.5 text-[var(--priority-critical)]" aria-label="Flagged suspicious" />}
          {r.aiStatus === 'analysing' && <Pill tone="blue" label="Analysing" />}
          {r.aiRecommendation?.isFallbackRule && <Pill tone="amber" label="AI fallback" />}
          {r.aiRecommendation?.status === 'pending' && <span className="size-2 rounded-full bg-[var(--brand-orange)]" title="AI recommendation awaiting review" />}
        </span>
      ),
    },
    { key: 'age', header: 'Age', cell: (r) => <span className="whitespace-nowrap text-muted-foreground">{fmtAgo(r.createdAt)}</span> },
  ];

  const exportCsv = () => {
    const head = ['reference', 'title', 'citizen', 'category', 'priority', 'urgency', 'status', 'district', 'assigned', 'created'];
    const esc = (v: unknown) => `"${String(v ?? '').replace(/"/g, '""')}"`;
    const lines = rows.map((r) =>
      [r.referenceNumber, r.title, r.citizenName, r.category, r.priority, Math.round(r.urgencyScore), r.status, r.location?.district, r.assignedTeam || r.assignedTo, r.createdAt]
        .map(esc)
        .join(','),
    );
    const blob = new Blob([[head.join(','), ...lines].join('\n')], { type: 'text/csv' });
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = `reliefhub-cases-${new Date().toISOString().slice(0, 10)}.csv`;
    a.click();
    URL.revokeObjectURL(a.href);
  };

  return (
    <AppShell>
      <OpsPage>
        <PageHeader
          icon={ClipboardList}
          title="Cases"
          subtitle={q.isLoading ? 'Loading…' : `${fmtNum(total)} matching request${total === 1 ? '' : 's'}${total > rows.length ? ` · showing latest ${rows.length}` : ''}`}
          actions={
            <>
              <div className="flex rounded-lg border border-border p-0.5">
                <button type="button" onClick={() => setView('board')} aria-pressed={view === 'board'} className={cn('flex items-center gap-1 rounded-md px-2.5 py-1 text-xs', view === 'board' && 'bg-[var(--navy)] text-white')}>
                  <Columns3 className="size-3.5" /> Board
                </button>
                <button type="button" onClick={() => setView('table')} aria-pressed={view === 'table'} className={cn('flex items-center gap-1 rounded-md px-2.5 py-1 text-xs', view === 'table' && 'bg-[var(--navy)] text-white')}>
                  <List className="size-3.5" /> Table
                </button>
              </div>
              <Button size="sm" variant="outline" className="gap-1.5" onClick={exportCsv} disabled={!rows.length}>
                <Download className="size-3.5" /> CSV
              </Button>
              <Button size="icon-sm" variant="ghost" onClick={() => q.refetch()} aria-label="Refresh">
                <RefreshCw className={cn('size-3.5', q.isFetching && 'animate-spin')} />
              </Button>
            </>
          }
        />

        <FilterBar>
          <SearchInput value={search} onChange={setSearch} placeholder="Search reference, name, description…" />
          <NativeSelect ariaLabel="Status" value={status} onChange={setStatus} options={opts(STATUSES, 'All statuses')} />
          <NativeSelect ariaLabel="Category" value={category} onChange={setCategory} options={opts(CATEGORIES, 'All categories')} />
          <NativeSelect ariaLabel="Priority" value={urgency} onChange={setUrgency} options={opts(PRIORITIES, 'All priorities')} />
          <ToggleChip on={overdue} onClick={() => setOverdue((v) => !v)} icon={TimerOff} label="Overdue" />
          <ToggleChip on={suspicious} onClick={() => setSuspicious((v) => !v)} icon={ShieldAlert} label="Suspicious" />
        </FilterBar>

        <DataState query={q} empty={!rows.length} rows={6} emptyTitle="No cases found" emptyText="Try clearing filters or choosing another crisis event.">
          {view === 'table' ? (
            <DataTable rows={rows} columns={columns} rowKey={(r) => r.id} onRowClick={(r) => setOpenId(r.id)} selectedKey={openId} />
          ) : (
            <div className="flex gap-3 overflow-x-auto pb-2">
              {LANES.filter((l) => status === 'all' || l.statuses.includes(status as RequestStatus)).map((lane) => {
                const items = rows.filter((r) => lane.statuses.includes(r.status));
                return (
                  <div key={lane.id} className={cn('flex w-72 shrink-0 flex-col rounded-xl border border-border border-t-4 bg-card/60', lane.color)}>
                    <div className="flex items-center justify-between px-3 py-2">
                      <span className="text-xs font-semibold">{lane.label}</span>
                      <span className="rounded-full bg-muted px-2 py-0.5 text-[10px] font-semibold tabular-nums">{items.length}</span>
                    </div>
                    <div className="max-h-[calc(100vh-300px)] min-h-24 space-y-2 overflow-y-auto px-2 pb-2">
                      {items.map((r) => (
                        <button
                          key={r.id}
                          type="button"
                          onClick={() => setOpenId(r.id)}
                          className={cn(
                            'w-full rounded-lg border border-border bg-card p-2.5 text-left shadow-sm transition hover:border-[var(--brand-orange)]',
                            openId === r.id && 'border-[var(--brand-orange)]',
                          )}
                        >
                          <div className="flex items-center justify-between gap-2">
                            <span className="font-mono text-[10px] text-muted-foreground">{r.referenceNumber}</span>
                            <Pill value={r.priority} />
                          </div>
                          <p className="mt-1 line-clamp-2 text-xs font-medium">{r.title || humanize(r.category)}</p>
                          <div className="mt-1.5 flex flex-wrap items-center gap-1 text-[10px] text-muted-foreground">
                            <span>{humanize(r.category)}</span>·<span>{r.location?.district || '—'}</span>·<span>{fmtAgo(r.createdAt)}</span>
                            {lane.statuses.length > 1 && <Pill value={r.status} className="ml-auto" />}
                          </div>
                          {(r.isFlaggedSuspicious || r.aiStatus === 'analysing' || r.aiRecommendation?.isFallbackRule || r.aiRecommendation?.status === 'pending' || r.assignedTeam) && (
                            <div className="mt-1.5 flex flex-wrap gap-1">
                              {r.isFlaggedSuspicious && <Pill tone="red" label="Suspicious" />}
                              {r.aiStatus === 'analysing' && <Pill tone="blue" label="Analysing" />}
                              {r.aiRecommendation?.isFallbackRule && <Pill tone="amber" label="AI fallback" />}
                              {r.aiRecommendation?.status === 'pending' && <Pill tone="orange" label="AI review" />}
                              {r.assignedTeam && <Pill tone="gray" label={r.assignedTeam} />}
                            </div>
                          )}
                        </button>
                      ))}
                      {!items.length && <p className="py-4 text-center text-[11px] text-muted-foreground">No cases</p>}
                    </div>
                  </div>
                );
              })}
            </div>
          )}
          {view === 'board' && status === 'all' && rows.some((r) => ['closed', 'rejected', 'merged'].includes(r.status)) && (
            <p className="text-[11px] text-muted-foreground">
              {rows.filter((r) => ['closed', 'rejected', 'merged'].includes(r.status)).length} closed, rejected or merged cases are hidden from the board — use the table view or the status filter to see them.
            </p>
          )}
        </DataState>
      </OpsPage>

      <RequestDetailSheet requestId={openId} onOpenChange={(o) => !o && setOpenId(null)} mergeCandidates={rows} />
    </AppShell>
  );
}

function ToggleChip({ on, onClick, icon: Icon, label }: { on: boolean; onClick: () => void; icon: typeof ShieldAlert; label: string }) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={on}
      className={cn(
        'inline-flex h-8 items-center gap-1.5 rounded-lg border px-2.5 text-xs transition-colors',
        on ? 'border-[var(--brand-orange)] bg-orange-50 text-[var(--brand-orange)] dark:bg-orange-950/30' : 'border-input text-muted-foreground hover:text-foreground',
      )}
    >
      <Icon className="size-3.5" /> {label}
    </button>
  );
}
