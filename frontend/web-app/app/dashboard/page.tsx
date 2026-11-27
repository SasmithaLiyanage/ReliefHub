'use client';

// Command Center — live operational picture for the selected crisis event.
// Sources: GET /api/requests, /api/shelters, /api/warehouses, /api/inventory?lowStock=true,
// /api/analytics/kpis (roles with ViewAnalytics), /api/ai/recommendations?status=pending (reviewers).

import * as React from 'react';
import Link from 'next/link';
import { useQuery } from '@tanstack/react-query';
import { Activity, AlertTriangle, ArrowRight, Clock, Flame, Home, LayoutDashboard, PackageX, Sparkles, Users } from 'lucide-react';
import { AppShell } from '@/components/layout/app-shell';
import { useAuth } from '@/lib/auth';
import { allows } from '@/lib/ops/permissions';
import { ai, analytics, crisis, logistics, requests, shelters as shelterApi } from '@/lib/ops/api';
import type { AssistanceRequest } from '@/lib/ops/types';
import { useCrisisScope } from '@/components/ops/crisis-scope';
import { OpsMap, type MapPoint } from '@/components/ops/ops-map';
import { OPEN_STATUSES, RequestDetailSheet } from '@/components/ops/request-detail';
import { ConfirmDialog, DataState, Meter, OpsPage, PrimaryButton, useOpsMutation, PageHeader, Panel, Pill, StatGrid, StatTile, fmtAgo, fmtNum, fmtPct, humanize } from '@/components/ops/kit';

const PRIORITY_RANK = { critical: 0, high: 1, medium: 2, low: 3 } as const;

export default function CommandCenterPage() {
  const { user } = useAuth();
  const role = user?.role;
  const { crisisId, selected, query: crisisQuery } = useCrisisScope();
  const [openId, setOpenId] = React.useState<string | null>(null);
  const [declaring, setDeclaring] = React.useState(false);
  const declare = useOpsMutation((id: string) => crisis.declare(id), { success: 'Crisis declared — operations are now active', onSuccess: () => setDeclaring(false) });
  const canDeclare = allows(role, 'approveCritical');

  const reqQ = useQuery({
    queryKey: ['ops', 'requests', 'list', { crisisId }],
    queryFn: () => requests.list({ crisisEventId: crisisId || undefined, pageSize: 200 }),
  });
  const shelterQ = useQuery({ queryKey: ['ops', 'shelters', { crisisId }], queryFn: () => shelterApi.list({ crisisEventId: crisisId || undefined }) });
  const whQ = useQuery({ queryKey: ['ops', 'logistics', 'warehouses', { crisisId }], queryFn: () => logistics.warehouses({ crisisEventId: crisisId || undefined }) });
  const lowQ = useQuery({
    queryKey: ['ops', 'logistics', 'inventory', 'low', { crisisId }],
    queryFn: () => logistics.inventory({ crisisEventId: crisisId || undefined, lowStock: true, pageSize: 50 }),
  });
  const kpiQ = useQuery({
    queryKey: ['ops', 'analytics', 'kpis', { crisisId }],
    queryFn: () => analytics.kpis(crisisId || undefined),
    enabled: allows(role, 'viewAnalytics'),
  });
  const aiQ = useQuery({
    queryKey: ['ops', 'ai', 'recommendations', 'pending'],
    queryFn: () => ai.recommendations({ status: 'pending' }),
    enabled: allows(role, 'reviewAi'),
  });

  const all = React.useMemo(() => reqQ.data?.items ?? [], [reqQ.data]);
  const total = reqQ.data?.totalCount ?? 0;
  const open = all.filter((r) => OPEN_STATUSES.includes(r.status));
  const queue = [...open].sort((a, b) => PRIORITY_RANK[a.priority] - PRIORITY_RANK[b.priority] || b.urgencyScore - a.urgencyScore).slice(0, 12);
  const shelters = shelterQ.data ?? [];
  const cap = shelters.reduce((s, x) => s + (x.totalCapacity || 0), 0);
  const occ = shelters.reduce((s, x) => s + (x.currentOccupancy || 0), 0);
  const k = kpiQ.data;
  const partial = total > all.length;

  const points: MapPoint[] = [
    ...open.map((r) => ({ id: r.id, lat: r.location?.lat, lng: r.location?.lng, kind: 'request' as const, label: `${r.referenceNumber} · ${r.title || humanize(r.category)}`, tone: r.priority })),
    ...shelters.map((s) => ({ id: s.id, lat: s.location?.lat, lng: s.location?.lng, kind: 'shelter' as const, label: `${s.name} · ${s.currentOccupancy}/${s.totalCapacity}` })),
    ...(whQ.data ?? []).map((w) => ({ id: w.id, lat: w.latitude, lng: w.longitude, kind: 'warehouse' as const, label: w.name })),
  ];

  return (
    <AppShell>
      <OpsPage>
        <PageHeader
          icon={LayoutDashboard}
          title="Command Center"
          subtitle={selected ? `${selected.name} · ${humanize(selected.type)} · ${humanize(selected.status)}` : 'All crisis events'}
          actions={
            selected && (
              <div className="flex items-center gap-2 text-xs">
                <Pill value={selected.severity} label={`${humanize(selected.severity)} severity`} />
                <span className="text-muted-foreground">{fmtNum(selected.affectedPopulation)} affected</span>
                {canDeclare && selected.status === 'planned' && (
                  <PrimaryButton onClick={() => setDeclaring(true)}>
                    <Flame className="size-3.5" /> Declare crisis
                  </PrimaryButton>
                )}
              </div>
            )
          }
        />

        {crisisQuery.data && crisisQuery.data.length === 0 && (
          <p className="rounded-lg border border-dashed border-border p-3 text-xs text-muted-foreground">
            No crisis events exist yet. An Emergency Coordinator or System Admin can create one from Admin → Crisis events.
          </p>
        )}

        <StatGrid>
          <StatTile label="Open cases" icon={Activity} value={fmtNum(k?.openCases ?? open.length)} loading={reqQ.isLoading} hint={k ? 'from analytics' : partial ? `of latest ${all.length} loaded` : `${fmtNum(total)} total`} />
          <StatTile label="Critical" icon={Flame} tone="red" value={fmtNum(k?.criticalCases ?? open.filter((r) => r.priority === 'critical').length)} loading={reqQ.isLoading} />
          <StatTile label="Escalated" icon={AlertTriangle} tone="orange" value={fmtNum(k?.escalatedCases ?? open.filter((r) => r.status === 'escalated').length)} loading={reqQ.isLoading} />
          <StatTile
            label="Overdue"
            icon={Clock}
            tone="amber"
            value={k ? fmtNum(k.overdueCases) : '—'}
            loading={kpiQ.isLoading && allows(role, 'viewAnalytics')}
            hint={k ? `avg response ${k.avgResponseTimeHrs.toFixed(1)}h` : 'requires analytics access'}
          />
          <StatTile label="Shelter occupancy" icon={Home} tone="blue" value={cap ? fmtPct((occ / cap) * 100, 0) : '—'} loading={shelterQ.isLoading} hint={`${fmtNum(occ)} / ${fmtNum(cap)} beds`} />
          {allows(role, 'reviewAi') ? (
            <StatTile label="AI awaiting review" icon={Sparkles} tone="purple" value={fmtNum(aiQ.data?.length)} loading={aiQ.isLoading} hint="pending human decision" />
          ) : (
            <StatTile label="Low-stock items" icon={PackageX} tone="red" value={fmtNum(lowQ.data?.totalCount)} loading={lowQ.isLoading} />
          )}
        </StatGrid>

        <div className="grid grid-cols-1 gap-5 xl:grid-cols-[minmax(0,1fr)_420px]">
          <Panel title="Operations map" description="Open requests, shelters and warehouses at their reported coordinates" bodyClassName="p-2">
            <OpsMap
              className="h-[380px] sm:h-[460px]"
              points={points}
              selectedId={openId}
              onSelect={(p) => (p.kind === 'request' ? setOpenId(p.id) : undefined)}
            />
          </Panel>

          <Panel
            title="Priority queue"
            description="Open cases ranked by priority and urgency score"
            actions={
              <Link href="/cases" className="inline-flex items-center gap-1 text-xs font-medium text-[var(--brand-orange)] hover:underline">
                All cases <ArrowRight className="size-3" />
              </Link>
            }
            bodyClassName="p-2"
          >
            <DataState query={reqQ} empty={!queue.length} emptyTitle="No open cases" emptyText="Nothing is waiting in this crisis scope.">
              <ul className="max-h-[460px] space-y-1 overflow-y-auto">
                {queue.map((r) => (
                  <QueueRow key={r.id} r={r} active={openId === r.id} onClick={() => setOpenId(r.id)} />
                ))}
              </ul>
            </DataState>
          </Panel>
        </div>

        <div className="grid grid-cols-1 gap-5 lg:grid-cols-2">
          <Panel
            title="Shelter capacity"
            actions={
              <Link href="/shelters" className="inline-flex items-center gap-1 text-xs font-medium text-[var(--brand-orange)] hover:underline">
                Shelters <ArrowRight className="size-3" />
              </Link>
            }
          >
            <DataState query={shelterQ} empty={!shelters.length} emptyTitle="No shelters registered">
              <ul className="space-y-3">
                {[...shelters]
                  .sort((a, b) => b.currentOccupancy / (b.totalCapacity || 1) - a.currentOccupancy / (a.totalCapacity || 1))
                  .slice(0, 6)
                  .map((s) => {
                    const pct = s.totalCapacity ? (s.currentOccupancy / s.totalCapacity) * 100 : 0;
                    return (
                      <li key={s.id} className="space-y-1">
                        <div className="flex items-center justify-between gap-2 text-xs">
                          <span className="truncate font-medium">{s.name}</span>
                          <span className="flex shrink-0 items-center gap-2 tabular-nums text-muted-foreground">
                            {s.currentOccupancy}/{s.totalCapacity}
                            <Pill value={s.status} />
                          </span>
                        </div>
                        <Meter value={pct} tone={pct >= 90 ? 'red' : pct >= 70 ? 'orange' : 'green'} />
                      </li>
                    );
                  })}
              </ul>
            </DataState>
          </Panel>

          <Panel
            title="Low-stock alerts"
            description="Inventory at or below its reorder level"
            actions={
              <Link href="/resources" className="inline-flex items-center gap-1 text-xs font-medium text-[var(--brand-orange)] hover:underline">
                Resources <ArrowRight className="size-3" />
              </Link>
            }
          >
            <DataState query={lowQ} empty={!lowQ.data?.items.length} emptyTitle="No low-stock items" emptyText="Every inventory line is above its reorder level.">
              <ul className="divide-y divide-border">
                {(lowQ.data?.items ?? []).slice(0, 7).map((i) => (
                  <li key={i.id} className="flex items-center justify-between gap-2 py-2 text-xs">
                    <div className="min-w-0">
                      <p className="truncate font-medium">{i.resourceName}</p>
                      <p className="truncate text-[11px] text-muted-foreground">{i.warehouseName}</p>
                    </div>
                    <span className="shrink-0 tabular-nums">
                      <span className="font-semibold text-[var(--priority-critical)]">{fmtNum(i.quantityAvailable)}</span>
                      <span className="text-muted-foreground">
                        {' '}
                        / reorder {fmtNum(i.reorderLevel)} {i.unit}
                      </span>
                    </span>
                  </li>
                ))}
              </ul>
            </DataState>
          </Panel>
        </div>

        {k && (
          <p className="flex items-center gap-1.5 text-[11px] text-muted-foreground">
            <Users className="size-3" /> Today: {fmtNum(k.newToday)} new · {fmtNum(k.resolvedToday)} resolved · resource utilisation {fmtPct(k.resourceUtilisation, 0)} · AI override rate{' '}
            {fmtPct(k.aiOverrideRate, 0)}
          </p>
        )}
      </OpsPage>

      <ConfirmDialog
        open={declaring}
        onOpenChange={setDeclaring}
        title={selected ? `Declare “${selected.name}”?` : ''}
        description="Declaring activates the crisis for citizen intake, broadcasts and resource operations. This is recorded in the audit log."
        confirmLabel="Declare crisis"
        pending={declare.isPending}
        onConfirm={() => selected && declare.mutate(selected.id)}
      />
      <RequestDetailSheet requestId={openId} onOpenChange={(o) => !o && setOpenId(null)} mergeCandidates={all} />
    </AppShell>
  );
}

function QueueRow({ r, active, onClick }: { r: AssistanceRequest; active: boolean; onClick: () => void }) {
  return (
    <li>
      <button
        type="button"
        onClick={onClick}
        className={
          'flex w-full items-start gap-3 rounded-lg px-2.5 py-2 text-left transition-colors hover:bg-[var(--surface)] dark:hover:bg-background ' +
          (active ? 'bg-orange-50 dark:bg-orange-950/20' : '')
        }
      >
        <span
          className="mt-1 size-2.5 shrink-0 rounded-full"
          style={{ background: { critical: '#E52020', high: '#E2620E', medium: '#D69E2E', low: '#2F855A' }[r.priority] }}
          aria-hidden
        />
        <span className="min-w-0 flex-1">
          <span className="flex items-center justify-between gap-2">
            <span className="truncate text-xs font-semibold">{r.title || humanize(r.category)}</span>
            <span className="shrink-0 text-[10px] text-muted-foreground">{fmtAgo(r.createdAt)}</span>
          </span>
          <span className="mt-0.5 flex flex-wrap items-center gap-1.5 text-[11px] text-muted-foreground">
            <span className="font-mono">{r.referenceNumber}</span>·<span>{r.location?.district || humanize(r.category)}</span>·
            <span className="tabular-nums">urgency {Math.round(r.urgencyScore)}</span>
            <Pill value={r.status} />
          </span>
        </span>
      </button>
    </li>
  );
}
