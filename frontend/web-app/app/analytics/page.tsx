'use client';

// Analytics — operational KPIs, trends, demand forecast, CSV export and situation reports.
// GET /api/analytics/overview, /timeseries, /forecast, /export; POST /api/analytics/sitrep.

import * as React from 'react';
import { useQuery } from '@tanstack/react-query';
import { toast } from 'sonner';
import { Activity, AlertTriangle, BarChart3, Bot, Clock, Copy, Download, FileText, Gauge, Home, Loader2 } from 'lucide-react';
import { AppShell } from '@/components/layout/app-shell';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/lib/auth';
import { allows } from '@/lib/ops/permissions';
import { analytics } from '@/lib/ops/api';
import type { Sitrep } from '@/lib/ops/types';
import { useCrisisScope } from '@/components/ops/crisis-scope';
import { ForecastChart, Lines, SimpleBars } from '@/components/ops/charts';
import {
  DataState,
  DataTable,
  Meter,
  NativeSelect,
  NoAccess,
  OpsPage,
  PageHeader,
  Panel,
  PrimaryButton,
  StatGrid,
  StatTile,
  errorText,
  fmtDate,
  fmtNum,
  fmtPct,
  humanize,
  opts,
  useOpsMutation,
} from '@/components/ops/kit';

const METRICS = [
  { value: 'open_cases', label: 'Open cases' },
  { value: 'avg_response_time_hrs', label: 'Avg response time (h)' },
  { value: 'resource_utilisation', label: 'Resource utilisation (%)' },
  { value: 'shelter_occupancy_rate', label: 'Shelter occupancy (%)' },
  { value: 'ai_override_rate', label: 'AI override rate (%)' },
];
const CATEGORIES = ['food', 'water', 'shelter', 'medical', 'clothing', 'sanitation', 'education', 'psychosocial', 'transport', 'other'];
const shortDate = (iso: string) => new Date(iso).toLocaleDateString('en-GB', { day: '2-digit', month: 'short' });

export default function AnalyticsPage() {
  const { user } = useAuth();
  const canView = allows(user?.role, 'viewAnalytics');
  const canSitrep = allows(user?.role, 'approveCritical');
  const { crisisId, selected } = useCrisisScope();
  const [range, setRange] = React.useState('30d');
  const [metric, setMetric] = React.useState('open_cases');
  const [fCat, setFCat] = React.useState('all');
  const [horizon, setHorizon] = React.useState('14');
  const [exporting, setExporting] = React.useState(false);
  const [sitrep, setSitrep] = React.useState<Sitrep | null>(null);

  const ovQ = useQuery({ queryKey: ['ops', 'analytics', 'overview', range, crisisId], queryFn: () => analytics.overview(range, crisisId || undefined), enabled: canView });
  const tsQ = useQuery({ queryKey: ['ops', 'analytics', 'ts', metric, range, crisisId], queryFn: () => analytics.timeseries(metric, parseInt(range), crisisId || undefined), enabled: canView });
  const fcQ = useQuery({ queryKey: ['ops', 'analytics', 'forecast', fCat, horizon], queryFn: () => analytics.forecast(fCat === 'all' ? undefined : fCat, Number(horizon)), enabled: canView });
  const gen = useOpsMutation(() => analytics.sitrep(crisisId || undefined), { success: 'Situation report generated', onSuccess: (r) => setSitrep(r), invalidate: [] });

  const ov = ovQ.data;
  const k = ov?.kpis;

  const exportCsv = async () => {
    setExporting(true);
    try {
      const csv = await analytics.exportCsv(crisisId || undefined);
      const blob = new Blob([typeof csv === 'string' ? csv : (csv as unknown as Blob)], { type: 'text/csv' });
      const a = document.createElement('a');
      a.href = URL.createObjectURL(blob);
      a.download = `reliefhub-analytics-${selected ? selected.name.replace(/\W+/g, '-').toLowerCase() + '-' : ''}${new Date().toISOString().slice(0, 10)}.csv`;
      a.click();
      URL.revokeObjectURL(a.href);
    } catch (e) {
      toast.error(errorText(e));
    } finally {
      setExporting(false);
    }
  };

  if (!canView)
    return (
      <AppShell>
        <OpsPage>
          <PageHeader icon={BarChart3} title="Analytics" />
          <NoAccess what="Analytics is available to Emergency Coordinators, Resource Managers, Donor Officers and System Admins." />
        </OpsPage>
      </AppShell>
    );

  const ts = (tsQ.data ?? []).map((p) => ({ t: new Date(p.timestampUtc).toLocaleString('en-GB', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }), value: Number(p.value) }));
  const fc = (fcQ.data ?? []).map((p) => ({ date: shortDate(p.date), predicted: p.predicted, actual: p.actual ?? null, band: [p.lowerBound, p.upperBound] as [number, number] }));

  return (
    <AppShell>
      <OpsPage>
        <PageHeader
          icon={BarChart3}
          title="Analytics"
          subtitle={selected ? selected.name : 'All crisis events'}
          actions={
            <>
              <NativeSelect ariaLabel="Range" value={range} onChange={setRange} options={[{ value: '7d', label: 'Last 7 days' }, { value: '30d', label: 'Last 30 days' }, { value: '90d', label: 'Last 90 days' }]} />
              <Button size="sm" variant="outline" className="gap-1.5" onClick={exportCsv} disabled={exporting}>
                {exporting ? <Loader2 className="size-3.5 animate-spin" /> : <Download className="size-3.5" />} Export CSV
              </Button>
              {canSitrep && (
                <PrimaryButton onClick={() => gen.mutate(undefined)} disabled={gen.isPending}>
                  {gen.isPending ? <Loader2 className="size-3.5 animate-spin" /> : <FileText className="size-3.5" />} Generate SitRep
                </PrimaryButton>
              )}
            </>
          }
        />

        <StatGrid>
          <StatTile label="Total requests" icon={Activity} value={fmtNum(ov?.totalRequests)} loading={ovQ.isLoading} hint={k ? `${fmtNum(k.newToday)} new today` : undefined} />
          <StatTile label="Unresolved" icon={AlertTriangle} tone="red" value={fmtNum(ov?.unresolvedCases)} loading={ovQ.isLoading} hint={k ? `${fmtNum(k.overdueCases)} overdue · ${fmtNum(k.criticalCases)} critical` : undefined} />
          <StatTile label="Avg response" icon={Clock} tone="amber" value={ov ? `${ov.avgResponseTimeHrs.toFixed(1)}h` : '—'} loading={ovQ.isLoading} />
          <StatTile label="Resource utilisation" icon={Gauge} tone="orange" value={fmtPct(ov?.resourceUtilisation, 0)} loading={ovQ.isLoading} />
          <StatTile label="Shelter occupancy" icon={Home} tone="blue" value={fmtPct(ov?.shelterOccupancyRate, 0)} loading={ovQ.isLoading} />
          <StatTile label="AI override rate" icon={Bot} tone="purple" value={fmtPct(ov?.aiOverrideFrequency, 0)} loading={ovQ.isLoading} />
        </StatGrid>

        {sitrep && (
          <Panel
            title={sitrep.title}
            description={`${sitrep.crisisName} · generated ${fmtDate(sitrep.generatedAtUtc)}${sitrep.isAiFallback ? ' · template fallback (AI service unavailable)' : ''}`}
            actions={
              <>
                <Button
                  size="sm"
                  variant="outline"
                  className="gap-1.5"
                  onClick={() => {
                    navigator.clipboard?.writeText(`${sitrep.title}\n\n${sitrep.summaryText}`).then(() => toast.success('Copied to clipboard'), () => toast.error('Copy failed'));
                  }}
                >
                  <Copy className="size-3.5" /> Copy
                </Button>
                <Button size="sm" variant="ghost" onClick={() => setSitrep(null)}>
                  Dismiss
                </Button>
              </>
            }
          >
            <p className="whitespace-pre-wrap text-sm leading-relaxed">{sitrep.summaryText}</p>
          </Panel>
        )}

        <div className="grid grid-cols-1 gap-5 xl:grid-cols-2">
          <Panel title="Intake vs resolved" description="Requests per day">
            <DataState query={ovQ} empty={!ov?.requestsByDay.length}>
              <Lines
                data={(ov?.requestsByDay ?? []).map((d) => ({ ...d, date: shortDate(d.date) }))}
                x="date"
                series={[
                  { key: 'intake', label: 'Intake' },
                  { key: 'resolved', label: 'Resolved' },
                ]}
              />
            </DataState>
          </Panel>
          <Panel title="KPI trend" actions={<NativeSelect ariaLabel="Metric" value={metric} onChange={setMetric} options={METRICS} />}>
            <DataState query={tsQ} empty={!ts.length}>
              <Lines data={ts} x="t" series={[{ key: 'value', label: METRICS.find((m) => m.value === metric)!.label }]} />
              {ts.length === 1 && <p className="mt-2 text-[11px] text-muted-foreground">Only the current value is available — snapshots accumulate as the background KPI job runs.</p>}
            </DataState>
          </Panel>
        </div>

        <div className="grid grid-cols-1 gap-5 xl:grid-cols-2">
          <Panel title="Requests by category">
            <DataState query={ovQ} empty={!ov?.requestsByCategory.length}>
              <SimpleBars horizontal height={Math.max(180, (ov?.requestsByCategory.length ?? 0) * 30)} name="Requests" x="label" y="count" data={(ov?.requestsByCategory ?? []).map((c) => ({ ...c, label: humanize(c.category) }))} />
            </DataState>
          </Panel>
          <Panel title="Requests by status">
            <DataState query={ovQ} empty={!ov?.requestsByStatus.length}>
              <SimpleBars horizontal height={Math.max(180, (ov?.requestsByStatus.length ?? 0) * 30)} name="Requests" x="label" y="count" color="var(--viz-3)" data={(ov?.requestsByStatus ?? []).map((c) => ({ ...c, label: c.status === 'underreview' ? 'Under Review' : humanize(c.status) }))} />
            </DataState>
          </Panel>
        </div>

        <div className="grid grid-cols-1 gap-5 xl:grid-cols-[minmax(0,1fr)_minmax(0,1fr)]">
          <Panel
            title="Demand forecast"
            description="Predicted daily requests with confidence band"
            actions={
              <>
                <NativeSelect ariaLabel="Forecast category" value={fCat} onChange={setFCat} options={opts(CATEGORIES, 'All categories')} />
                <NativeSelect ariaLabel="Horizon" value={horizon} onChange={setHorizon} options={[{ value: '7', label: '7 days' }, { value: '14', label: '14 days' }, { value: '30', label: '30 days' }]} />
              </>
            }
          >
            <DataState query={fcQ} empty={!fc.length}>
              <ForecastChart data={fc} />
            </DataState>
          </Panel>
          <Panel title="Stock velocity" description="Reserved share of stock by category" bodyClassName="p-3">
            <DataState query={ovQ} empty={!ov?.stockVelocity.length} emptyTitle="No inventory data">
              <DataTable
                dense
                rows={ov?.stockVelocity ?? []}
                rowKey={(s) => s.category}
                columns={[
                  { key: 'c', header: 'Category', cell: (s) => humanize(s.category) },
                  { key: 't', header: 'Total', cell: (s) => <span className="tabular-nums">{fmtNum(s.totalStock)}</span> },
                  { key: 'r', header: 'Reserved', cell: (s) => <span className="tabular-nums">{fmtNum(s.reservedStock)}</span> },
                  {
                    key: 'u',
                    header: 'Utilisation',
                    cell: (s) => (
                      <div className="flex w-36 items-center gap-2">
                        <Meter value={s.utilisationPct} tone={s.utilisationPct >= 85 ? 'red' : 'orange'} />
                        <span className="w-10 shrink-0 text-right tabular-nums">{fmtPct(s.utilisationPct, 0)}</span>
                      </div>
                    ),
                  },
                ]}
              />
            </DataState>
          </Panel>
        </div>
      </OpsPage>
    </AppShell>
  );
}
