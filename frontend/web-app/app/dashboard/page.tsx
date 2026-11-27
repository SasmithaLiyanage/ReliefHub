'use client';

import { useState } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { getAssistanceRequests, getShelters, getCrisisEvents, getResourceDepots, updateRequestStatus, decideAiRecommendation } from '@/lib/api';
import { useAuth } from '@/lib/auth';
import { AppShell } from '@/components/layout/app-shell';
import { CrisisMap } from '@/components/map/crisis-map';
import { CrisisControlPanel } from '@/components/dashboard/crisis-control-panel';
import { ContextPanel } from '@/components/dashboard/context-panel';
import { Priority, AssistanceRequest } from '@/types';
import { Skeleton } from '@/components/ui/skeleton';
import { toast } from 'sonner';

export default function DashboardPage() {
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const [selectedRequestId, setSelectedRequestId] = useState<string | null>(null);
  const [selectedShelterId, setSelectedShelterId] = useState<string | null>(null);

  // Queries
  const { data: rawRequests = [], isLoading: requestsLoading } = useQuery({
    queryKey: ['assistanceRequests'],
    queryFn: () => getAssistanceRequests(),
  });
  const requests = Array.isArray(rawRequests) ? rawRequests : ((rawRequests as unknown as { items?: typeof rawRequests })?.items || []);

  const { data: rawShelters = [] } = useQuery({
    queryKey: ['shelters'],
    queryFn: () => getShelters(),
  });
  const shelters = Array.isArray(rawShelters) ? rawShelters : ((rawShelters as unknown as { items?: typeof rawShelters })?.items || []);

  const { data: rawCrisisEvents = [] } = useQuery({
    queryKey: ['crisisEvents'],
    queryFn: () => getCrisisEvents(),
  });
  const crisisEvents = Array.isArray(rawCrisisEvents) ? rawCrisisEvents : ((rawCrisisEvents as unknown as { items?: typeof rawCrisisEvents })?.items || []);

  const { data: rawDepots = [] } = useQuery({
    queryKey: ['depots'],
    queryFn: () => getResourceDepots(),
  });
  const depots = Array.isArray(rawDepots) ? rawDepots : ((rawDepots as unknown as { items?: typeof rawDepots })?.items || []);

  const approveAiMutation = useMutation({
    mutationFn: async (id: string) => {
      const req = requests.find((r) => r.id === id);
      if (req?.aiRecommendation?.id) {
        await decideAiRecommendation(req.aiRecommendation.id, { action: 'approve' });
      }
      return updateRequestStatus(id, 'approved', 'AI triage approved and queued for dispatch');
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['assistanceRequests'] });
      queryClient.invalidateQueries({ queryKey: ['requests'] });
      toast.success('AI Triage classification approved and queued for dispatch!');
    },
    onError: (err: unknown) => {
      const msg = err instanceof Error ? err.message : 'Failed to approve AI triage';
      toast.error(msg);
    },
  });

  const overridePriorityMutation = useMutation({
    mutationFn: async ({ id, newPriority }: { id: string; newPriority: Priority }) => {
      const req = requests.find((r) => r.id === id);
      if (req?.aiRecommendation?.id) {
        try {
          await decideAiRecommendation(req.aiRecommendation.id, {
            action: 'modify',
            finalPriority: newPriority,
            reason: `Manual priority override to ${newPriority}`,
          });
        } catch {
          // ignore
        }
      }
      return updateRequestStatus(id, req?.status || 'under_review', `Priority adjusted to ${newPriority}`, newPriority);
    },
    onSuccess: (_, vars) => {
      queryClient.setQueryData(['requests'], (old: AssistanceRequest[] | { items?: AssistanceRequest[] } | undefined) => {
        if (!old) return old;
        if (Array.isArray(old)) {
          return old.map((r) => (r.id === vars.id ? { ...r, priority: vars.newPriority } : r));
        }
        if (old.items) {
          return {
            ...old,
            items: old.items.map((r) => (r.id === vars.id ? { ...r, priority: vars.newPriority } : r)),
          };
        }
        return old;
      });
      queryClient.invalidateQueries({ queryKey: ['assistanceRequests'] });
      queryClient.invalidateQueries({ queryKey: ['requests'] });
      toast.success(`Priority updated to ${vars.newPriority}`);
    },
    onError: (err: unknown) => {
      const msg = err instanceof Error ? err.message : 'Failed to override priority';
      toast.error(msg);
    },
  });

  const handleApproveAi = (id: string) => {
    if (!can('approve_ai')) {
      toast.error('You do not have permission to approve AI decisions');
      return;
    }
    approveAiMutation.mutate(id);
  };

  const handleOverridePriority = (id: string, newPriority: Priority) => {
    if (!can('modify_ai')) {
      toast.error('You do not have permission to modify AI priorities');
      return;
    }
    overridePriorityMutation.mutate({ id, newPriority });
  };

  const selectedRequest = requests.find((r) => r.id === selectedRequestId) || null;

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
              requests={requests}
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
            requests={requests}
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
