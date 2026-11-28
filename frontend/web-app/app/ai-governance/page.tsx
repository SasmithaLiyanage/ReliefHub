'use client';

// AI Governance — human-in-the-loop oversight of AI recommendations.
// GET /api/ai/stats, GET /api/ai/recommendations, POST /api/ai/recommendations/{id}/decision,
// GET /api/ai/audit (immutable audit trail).

import * as React from 'react';
import { useQuery } from '@tanstack/react-query';
import { Bot, CheckCircle2, Cpu, FileSearch, Gauge, PencilLine, ShieldCheck, XCircle } from 'lucide-react';
import { AppShell } from '@/components/layout/app-shell';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/lib/auth';
import { allows } from '@/lib/ops/permissions';
import { ai } from '@/lib/ops/api';
import type { AiAuditEvent, AiRecommendation, DecisionAction, Priority } from '@/lib/ops/types';
import { AiDecisionDialog, RequestDetailSheet } from '@/components/ops/request-detail';
import { SimpleBars } from '@/components/ops/charts';
import {
  DataState,
  DataTable,
  DetailSheet,
  FilterBar,
  KV,
  NativeSelect,
  NoAccess,
  OpsPage,
  PageHeader,
  Panel,
  Pill,
  StatGrid,
  StatTile,
  TextInput,
  fmtDate,
  fmtNum,
  fmtPct,
  humanize,
  opts,
  useOpsMutation,
  type Column,
} from '@/components/ops/kit';

const EMPTY_GUID = '00000000-0000-0000-0000-000000000000';
const pct01 = (v: number) => (v > 1 ? v : v * 100);

export default function AiGovernancePage() {
  const { user } = useAuth();
  const canReview = allows(user?.role, 'reviewAi');
  const canAudit = allows(user?.role, 'viewAnalytics');

  const [recStatus, setRecStatus] = React.useState('pending');
  const [openCase, setOpenCase] = React.useState<string | null>(null);
  const [decision, setDecision] = React.useState<{ rec: AiRecommendation; action: DecisionAction } | null>(null);

  const [auditAction, setAuditAction] = React.useState('');
  const [from, setFrom] = React.useState('');
  const [to, setTo] = React.useState('');
  const [page, setPage] = React.useState(1);
  const [auditOpen, setAuditOpen] = React.useState<AiAuditEvent | null>(null);

  const statsQ = useQuery({ queryKey: ['ops', 'ai', 'stats'], queryFn: () => ai.stats(), enabled: canReview });
  const recQ = useQuery({
    queryKey: ['ops', 'ai', 'recommendations', recStatus],
    queryFn: () => ai.recommendations({ status: recStatus === 'all' ? undefined : recStatus }),
    enabled: canReview,
  });
  const auditParams = {
    action: auditAction.trim() || undefined,
    from: from ? new Date(from).toISOString() : undefined,
    to: to ? new Date(to + 'T23:59:59').toISOString() : undefined,
    page,
    pageSize: 25,
  };
  const auditQ = useQuery({ queryKey: ['ops', 'ai', 'audit', auditParams], queryFn: () => ai.audit(auditParams), enabled: canAudit });

  const decide = useOpsMutation(
    (v: { recId: string; action: DecisionAction; priority?: Priority; score?: number; reason: string }) =>
      ai.decide(v.recId, { decision: v.action, finalPriority: v.priority, finalUrgencyScore: v.score, reason: v.reason || undefined }),
    { success: 'Decision recorded', onSuccess: () => setDecision(null) },
  );

  const s = statsQ.data;
  const recs = recQ.data ?? [];
  const audit = auditQ.data?.items ?? [];
  const auditTotal = auditQ.data?.totalCount ?? 0;
  const pages = Math.max(1, Math.ceil(auditTotal / 25));

  const recCols: Column<AiRecommendation>[] = [
    { key: 'created', header: 'Generated', cell: (r) => <span className="whitespace-nowrap text-muted-foreground">{fmtDate(r.createdAt)}</span> },
    { key: 'prio', header: 'Suggested', cell: (r) => <Pill value={r.recommendedPriority} /> },
    { key: 'score', header: 'Urgency', cell: (r) => <span className="tabular-nums">{Math.round(r.urgencyScore)}</span> },
    { key: 'conf', header: 'Confidence', cell: (r) => <span className="tabular-nums">{Math.round(pct01(r.confidence))}%</span> },
    {
      key: 'why',
      header: 'Rationale',
      hideSm: true,
      cell: (r) => <span className="line-clamp-2 max-w-sm text-muted-foreground">{r.rationale?.join(' · ') || '—'}</span>,
    },
    {
      key: 'model',
      header: 'Model',
      hideSm: true,
      cell: (r) => (
        <span className="inline-flex items-center gap-1.5 text-[11px]">
          <span>{r.modelVersion}</span>
          {r.isFallbackRule && <Pill tone="amber" label="AI fallback" />}
        </span>
      ),
    },
    { key: 'status', header: 'Status', cell: (r) => <Pill value={r.status} /> },
    {
      key: 'act',
      header: '',
      cell: (r) => (
        <div className="flex justify-end gap-1" onClick={(e) => e.stopPropagation()}>
          {r.requestId && r.requestId !== EMPTY_GUID && (
            <Button size="xs" variant="ghost" onClick={() => setOpenCase(r.requestId)}>
              Case
            </Button>
          )}
          {r.status === 'pending' && (
            <>
              <Button size="xs" variant="outline" onClick={() => setDecision({ rec: r, action: 'approve' })}>
                Approve
              </Button>
              <Button size="xs" variant="outline" onClick={() => setDecision({ rec: r, action: 'modify' })}>
                Modify
              </Button>
              <Button size="xs" variant="outline" onClick={() => setDecision({ rec: r, action: 'defer' })}>
                Defer
              </Button>
              <Button size="xs" variant="destructive" onClick={() => setDecision({ rec: r, action: 'reject' })}>
                Reject
              </Button>
            </>
          )}
        </div>
      ),
    },
  ];

  const auditCols: Column<AiAuditEvent>[] = [
    { key: 't', header: 'Time', cell: (a) => <span className="whitespace-nowrap text-muted-foreground">{fmtDate(a.timestampUtc)}</span> },
    { key: 'actor', header: 'Actor', cell: (a) => (a.actorName ? `${a.actorName}${a.actorRole ? ` (${humanize(a.actorRole)})` : ''}` : <span className="text-muted-foreground">System</span>) },
    { key: 'action', header: 'Action', cell: (a) => <span className="font-medium">{humanize(a.action)}</span> },
    { key: 'entity', header: 'Entity', hideSm: true, cell: (a) => humanize(a.entityType) },
    { key: 'ai', header: 'AI', hideSm: true, cell: (a) => (a.isAiRelated ? <Pill tone="purple" label="AI" /> : null) },
    { key: 'change', header: 'Change', hideSm: true, cell: (a) => (a.originalValue || a.newValue ? <span className="text-[11px]">{a.originalValue ?? '—'} → {a.newValue ?? '—'}</span> : '—') },
  ];

  return (
    <AppShell>
      <OpsPage>
        <PageHeader icon={ShieldCheck} title="AI Governance" subtitle="Every AI recommendation is advisory until a human approves, modifies, defers or rejects it." />

        {canReview ? (
          <>
            <StatGrid>
              <StatTile label="Recommendations" icon={Bot} value={fmtNum(s?.total)} loading={statsQ.isLoading} />
              <StatTile label="Approved" icon={CheckCircle2} tone="green" value={fmtNum(s?.approved)} loading={statsQ.isLoading} />
              <StatTile label="Modified" icon={PencilLine} tone="amber" value={fmtNum(s?.modified)} loading={statsQ.isLoading} />
              <StatTile label="Rejected" icon={XCircle} tone="red" value={fmtNum(s?.rejected)} loading={statsQ.isLoading} />
              <StatTile label="Override rate" icon={Gauge} tone="orange" value={fmtPct(s?.overrideRate)} loading={statsQ.isLoading} hint="modified + rejected / decided" />
              <StatTile
                label="Avg confidence"
                icon={Cpu}
                tone="purple"
                value={s ? fmtPct(pct01(s.avgConfidence), 0) : '—'}
                loading={statsQ.isLoading}
                hint={s ? `${fmtNum(s.fallbackCount)} rule-based fallbacks` : undefined}
              />
            </StatGrid>

            <div className="grid grid-cols-1 gap-5 xl:grid-cols-[minmax(0,1fr)_340px]">
              <Panel
                title="Recommendations"
                description="Approving or modifying applies the recommendation to the case atomically"
                actions={<NativeSelect ariaLabel="Recommendation status" value={recStatus} onChange={setRecStatus} options={opts(['pending', 'approved', 'modified', 'rejected', 'deferred'], 'All statuses')} />}
                bodyClassName="p-3"
              >
                <DataState query={recQ} empty={!recs.length} emptyTitle={recStatus === 'pending' ? 'Review queue is clear' : 'No recommendations'} emptyText="New AI recommendations appear here as requests are triaged.">
                  <DataTable rows={recs} columns={recCols} rowKey={(r) => r.id} />
                </DataState>
              </Panel>
              <Panel title="Decision outcomes" description="Human decisions on AI recommendations">
                <DataState query={statsQ} empty={!s?.total}>
                  {s && (
                    <SimpleBars
                      horizontal
                      height={200}
                      name="Recommendations"
                      x="label"
                      y="value"
                      data={[
                        { label: 'Approved', value: s.approved },
                        { label: 'Modified', value: s.modified },
                        { label: 'Rejected', value: s.rejected },
                        { label: 'Deferred', value: s.deferred },
                        { label: 'Pending', value: Math.max(0, s.total - s.approved - s.modified - s.rejected - s.deferred) },
                      ]}
                    />
                  )}
                </DataState>
              </Panel>
            </div>
          </>
        ) : (
          <NoAccess what="Reviewing AI recommendations requires the Case Manager or Emergency Coordinator role. The audit trail below remains available." />
        )}

        <Panel
          title={
            <span className="inline-flex items-center gap-1.5">
              <FileSearch className="size-4" /> Audit trail
            </span>
          }
          description={canAudit ? `${fmtNum(auditTotal)} immutable events` : undefined}
          actions={
            canAudit && (
              <FilterBar>
                <TextInput aria-label="Action contains" placeholder="Action…" value={auditAction} onChange={(e) => (setAuditAction(e.target.value), setPage(1))} className="w-32" />
                <TextInput aria-label="From date" type="date" value={from} onChange={(e) => (setFrom(e.target.value), setPage(1))} className="w-36" />
                <TextInput aria-label="To date" type="date" value={to} onChange={(e) => (setTo(e.target.value), setPage(1))} className="w-36" />
              </FilterBar>
            )
          }
          bodyClassName="p-3"
        >
          {canAudit ? (
            <DataState query={auditQ} empty={!audit.length} emptyTitle="No audit events" emptyText="No events match these filters.">
              <DataTable rows={audit} columns={auditCols} rowKey={(a) => a.id} onRowClick={setAuditOpen} dense />
              <div className="mt-3 flex items-center justify-between text-xs text-muted-foreground">
                <span>
                  Page {page} of {pages}
                </span>
                <div className="flex gap-1.5">
                  <Button size="xs" variant="outline" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
                    Previous
                  </Button>
                  <Button size="xs" variant="outline" disabled={page >= pages} onClick={() => setPage((p) => p + 1)}>
                    Next
                  </Button>
                </div>
              </div>
            </DataState>
          ) : (
            <NoAccess what="The audit trail requires analytics access." />
          )}
        </Panel>
      </OpsPage>

      <RequestDetailSheet requestId={openCase} onOpenChange={(o) => !o && setOpenCase(null)} />

      {decision && (
        <AiDecisionDialog
          open
          action={decision.action}
          onOpenChange={(o) => !o && setDecision(null)}
          pending={decide.isPending}
          defaultPriority={(decision.rec.recommendedPriority as Priority) || 'medium'}
          defaultScore={Math.round(decision.rec.urgencyScore)}
          onSubmit={(v) => decide.mutate({ recId: decision.rec.id, action: decision.action, ...v })}
        />
      )}

      <DetailSheet open={!!auditOpen} onOpenChange={(o) => !o && setAuditOpen(null)} title={auditOpen ? humanize(auditOpen.action) : ''} description={auditOpen ? fmtDate(auditOpen.timestampUtc) : undefined}>
        {auditOpen && (
          <>
            <KV
              items={[
                ['Actor', auditOpen.actorName ?? 'System'],
                ['Role', humanize(auditOpen.actorRole)],
                ['Entity', humanize(auditOpen.entityType)],
                ['Entity id', <span key="e" className="font-mono text-[11px]">{auditOpen.entityId ?? '—'}</span>],
                ['Original value', auditOpen.originalValue ?? '—'],
                ['New value', auditOpen.newValue ?? '—'],
              ]}
            />
            {auditOpen.details && <p className="whitespace-pre-wrap rounded-lg bg-[var(--surface)] p-3 text-xs dark:bg-background">{auditOpen.details}</p>}
          </>
        )}
      </DetailSheet>
    </AppShell>
  );
}
