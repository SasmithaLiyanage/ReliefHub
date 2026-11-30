'use client';

// Command Center — 3-column live operational picture for the selected crisis event.
// Left: Incident Queue | Center: Sri Lanka Operations Map | Right: Live Summary & Context Panel.
// Clicking "Open Case Controls Popup" opens the centered blurred RequestDetailSheet modal.

import * as React from 'react';
import { useQuery } from '@tanstack/react-query';
import { Flame, LayoutDashboard } from 'lucide-react';
import { AppShell } from '@/components/layout/app-shell';
import { useAuth } from '@/lib/auth';
import { allows } from '@/lib/ops/permissions';
import { ai, analytics, crisis, logistics, requests as requestsApi, shelters as shelterApi } from '@/lib/ops/api';
import dynamic from 'next/dynamic';
import { useCrisisScope } from '@/components/ops/crisis-scope';

const CrisisMap = dynamic(
  () => import('@/components/map/crisis-map').then((m) => ({ default: m.CrisisMap })),
  {
    ssr: false,
    loading: () => (
      <div className="flex h-full w-full items-center justify-center rounded-xl border border-border bg-[#0b1220] text-slate-400">
        <div className="flex flex-col items-center gap-2">
          <div className="size-8 rounded-full border-4 border-red-500 border-t-transparent animate-spin" />
          <span className="text-xs">Loading Command Center map…</span>
        </div>
      </div>
    ),
  }
);
import { CrisisControlPanel } from '@/components/dashboard/crisis-control-panel';
import { ContextPanel } from '@/components/dashboard/context-panel';
import { OPEN_STATUSES, RequestDetailSheet } from '@/components/ops/request-detail';
import { ConfirmDialog, Pill, PrimaryButton, fmtNum, humanize, useOpsMutation } from '@/components/ops/kit';
import { Skeleton } from '@/components/ui/skeleton';

export default function CommandCenterPage() {
  const { user } = useAuth();
  const role = user?.role;
  const { crisisId, selected } = useCrisisScope();
  const [selectedRequestId, setSelectedRequestId] = React.useState<string | null>(null);
  const [selectedShelterId, setSelectedShelterId] = React.useState<string | null>(null);
  const [modalRequestId, setModalRequestId] = React.useState<string | null>(null);
  const [declaring, setDeclaring] = React.useState(false);

  const canDeclare = allows(role, 'approveCritical');
  const canManageRequests = allows(role, 'manageRequests');

  const declare = useOpsMutation((id: string) => crisis.declare(id), {
    success: 'Crisis declared — operations are now active',
    onSuccess: () => setDeclaring(false),
  });

  const approveCase = useOpsMutation(
    (id: string) => requestsApi.setStatus(id, 'approved', 'Quick approved from Command Center'),
    { success: 'Case approved' }
  );

  const reqQ = useQuery({
    queryKey: ['ops', 'requests', 'list', { crisisId }],
    queryFn: () => requestsApi.list({ crisisEventId: crisisId || undefined, pageSize: 200 }),
    refetchInterval: (query) => {
      const items = query.state.data?.items ?? [];
      return items.some((r) => r.aiStatus === 'analysing') ? 3_000 : false;
    },
  });

  const shelterQ = useQuery({
    queryKey: ['ops', 'shelters', { crisisId }],
    queryFn: () => shelterApi.list({ crisisEventId: crisisId || undefined }),
  });

  const whQ = useQuery({
    queryKey: ['ops', 'logistics', 'warehouses', { crisisId }],
    queryFn: () => logistics.warehouses({ crisisEventId: crisisId || undefined }),
  });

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

  const allRequests = React.useMemo(() => reqQ.data?.items ?? [], [reqQ.data]);
  const openRequests = React.useMemo(
    () => allRequests.filter((r) => OPEN_STATUSES.includes(r.status)),
    [allRequests]
  );
  const shelters = shelterQ.data ?? [];
  const warehouses = whQ.data ?? [];
  const lowStockItems = lowQ.data?.items ?? [];

  const selectedRequest = React.useMemo(
    () => allRequests.find((r) => r.id === selectedRequestId) ?? null,
    [allRequests, selectedRequestId]
  );

  return (
    <AppShell>
      <div className="flex h-full flex-col overflow-hidden">
        {/* Compact Command Center Header with Icon */}
        <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border bg-card px-4 py-2.5">
          <div className="flex items-center gap-2.5">
            <div className="flex size-8 items-center justify-center rounded-lg bg-[var(--navy)] text-white shadow-xs">
              <LayoutDashboard className="size-4" />
            </div>
            <div>
              <h1 className="font-heading text-base font-bold leading-tight text-foreground">
                Command Center
              </h1>
              <p className="text-[11px] text-muted-foreground">
                {selected
                  ? `${selected.name} · ${humanize(selected.type)} · ${humanize(selected.status)}`
                  : 'All crisis events · Sri Lanka live operations'}
              </p>
            </div>
          </div>

          {selected && (
            <div className="flex items-center gap-2 text-xs">
              <Pill value={selected.severity} label={`${humanize(selected.severity)} severity`} />
              <span className="text-muted-foreground">{fmtNum(selected.affectedPopulation)} affected</span>
              {canDeclare && selected.status === 'planned' && (
                <PrimaryButton onClick={() => setDeclaring(true)}>
                  <Flame className="size-3.5" /> Declare crisis
                </PrimaryButton>
              )}
            </div>
          )}
        </div>

        {/* Classic 3-Column Command Center Workspace */}
        <div className="flex min-h-0 flex-1 overflow-hidden">
          {/* Left Panel: Crisis Control Queue */}
          <div className="hidden h-full w-[340px] shrink-0 lg:block xl:w-[370px]">
            {reqQ.isLoading ? (
              <div className="space-y-3 p-4">
                <Skeleton className="h-8 w-full" />
                <Skeleton className="h-24 w-full" />
                <Skeleton className="h-24 w-full" />
                <Skeleton className="h-24 w-full" />
              </div>
            ) : (
              <CrisisControlPanel
                requests={openRequests}
                selectedRequestId={selectedRequestId}
                onSelectRequest={(id) => {
                  setSelectedRequestId(id);
                  setSelectedShelterId(null);
                }}
              />
            )}
          </div>

          {/* Center Panel: Sri Lanka Operations Map */}
          <div className="h-full min-w-0 flex-1 bg-[var(--surface)] p-2 dark:bg-[var(--background)]">
            <CrisisMap
              crisisEvent={selected ?? undefined}
              requests={openRequests}
              shelters={shelters}
              warehouses={warehouses}
              selectedRequestId={selectedRequestId}
              onSelectRequest={(id) => setSelectedRequestId(id)}
              selectedShelterId={selectedShelterId}
              onSelectShelter={(id) => setSelectedShelterId(id)}
              onOpenRequestDetails={(id) => setModalRequestId(id)}
            />
          </div>

          {/* Right Panel: Live Operational Summary & Selected Context */}
          <div className="hidden h-full w-[350px] shrink-0 xl:block 2xl:w-[390px]">
            <ContextPanel
              request={selectedRequest}
              onClose={() => setSelectedRequestId(null)}
              onOpenFullModal={(id) => setModalRequestId(id)}
              onApproveRequest={(id) => approveCase.mutate(id)}
              approvePending={approveCase.isPending}
              canManage={canManageRequests}
              shelters={shelters}
              lowStockItems={lowStockItems}
              kpis={kpiQ.data}
              pendingAiCount={aiQ.data?.length}
            />
          </div>
        </div>
      </div>

      <RequestDetailSheet
        requestId={modalRequestId}
        onOpenChange={(open) => {
          if (!open) setModalRequestId(null);
        }}
      />

      {selected && (
        <ConfirmDialog
          open={declaring}
          onOpenChange={setDeclaring}
          title={`Declare "${selected.name}" active?`}
          description="This transitions the crisis event from Planned to Active."
          confirmLabel="Declare crisis"
          pending={declare.isPending}
          onConfirm={() => declare.mutate(selected.id)}
        />
      )}
    </AppShell>
  );
}
