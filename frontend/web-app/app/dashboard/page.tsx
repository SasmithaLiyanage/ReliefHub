'use client';

import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { getAssistanceRequests, getShelters, getCrisisEvents, getResourceDepots } from '@/lib/api';
import { AppShell } from '@/components/layout/app-shell';
import { CrisisMap } from '@/components/map/crisis-map';
import { CrisisControlPanel } from '@/components/dashboard/crisis-control-panel';
import { ContextPanel } from '@/components/dashboard/context-panel';
import { AssistanceRequest, Priority } from '@/types';
import { Skeleton } from '@/components/ui/skeleton';

export default function DashboardPage() {
  const [selectedRequestId, setSelectedRequestId] = useState<string | null>(null);
  const [selectedShelterId, setSelectedShelterId] = useState<string | null>(null);

  // Queries
  const { data: requests = [], isLoading: requestsLoading } = useQuery({
    queryKey: ['assistanceRequests'],
    queryFn: () => getAssistanceRequests(),
  });

  const { data: shelters = [] } = useQuery({
    queryKey: ['shelters'],
    queryFn: () => getShelters(),
  });

  const { data: crisisEvents = [] } = useQuery({
    queryKey: ['crisisEvents'],
    queryFn: () => getCrisisEvents(),
  });

  const { data: depots = [] } = useQuery({
    queryKey: ['depots'],
    queryFn: () => getResourceDepots(),
  });

  // Local state for interactive overrides in demo
  const [localRequests, setLocalRequests] = useState<AssistanceRequest[] | null>(null);
  const currentRequests = localRequests || requests;

  const handleApproveAi = (id: string) => {
    const updated = currentRequests.map((r) =>
      r.id === id ? { ...r, status: 'approved' as const } : r
    );
    setLocalRequests(updated);
  };

  const handleOverridePriority = (id: string, newPriority: Priority) => {
    const updated = currentRequests.map((r) =>
      r.id === id ? { ...r, priority: newPriority } : r
    );
    setLocalRequests(updated);
  };

  const selectedRequest = currentRequests.find((r) => r.id === selectedRequestId) || null;

  return (
    <AppShell>
      <div className="flex h-full w-full overflow-hidden">
        {/* Left Panel: Crisis Control Queue (~28%) */}
        <div className="hidden lg:block w-[340px] xl:w-[380px] shrink-0 h-full">
          {requestsLoading ? (
            <div className="p-4 space-y-3">
              <Skeleton className="h-8 w-full" />
              <Skeleton className="h-24 w-full" />
              <Skeleton className="h-24 w-full" />
              <Skeleton className="h-24 w-full" />
            </div>
          ) : (
            <CrisisControlPanel
              requests={currentRequests}
              selectedRequestId={selectedRequestId}
              onSelectRequest={(id) => {
                setSelectedRequestId(id);
                setSelectedShelterId(null);
              }}
            />
          )}
        </div>

        {/* Center Panel: Hero Crisis Map */}
        <div className="flex-1 h-full min-w-0 p-2 bg-[var(--surface)] dark:bg-[var(--background)]">
          <CrisisMap
            crisisEvent={crisisEvents[0]}
            requests={currentRequests}
            shelters={shelters}
            depots={depots}
            selectedRequestId={selectedRequestId}
            onSelectRequest={(id) => setSelectedRequestId(id)}
            selectedShelterId={selectedShelterId}
            onSelectShelter={(id) => setSelectedShelterId(id)}
          />
        </div>

        {/* Right Panel: Context & AI Triage Panel (~28%) */}
        <div className="hidden xl:block w-[360px] 2xl:w-[400px] shrink-0 h-full">
          <ContextPanel
            request={selectedRequest}
            onClose={() => setSelectedRequestId(null)}
            onApproveAi={handleApproveAi}
            onOverridePriority={handleOverridePriority}
            shelters={shelters}
            depots={depots}
          />
        </div>
      </div>
    </AppShell>
  );
}
