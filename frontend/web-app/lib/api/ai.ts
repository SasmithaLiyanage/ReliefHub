import { apiClient } from '@/lib/api/client';
import type { AiRecommendation, HumanDecision, HumanDecisionAction, Priority, AuditEvent } from '@/types';

export async function getAiRecommendations(params?: {
  requestId?: string;
  status?: string;
  type?: string;
}): Promise<AiRecommendation[]> {
  const query = new URLSearchParams();
  if (params?.requestId) query.set('requestId', params.requestId);
  if (params?.status) query.set('status', params.status);
  if (params?.type) query.set('type', params.type);

  const qs = query.toString();
  return apiClient<AiRecommendation[]>(`/ai/recommendations${qs ? `?${qs}` : ''}`);
}

export async function decideAiRecommendation(
  id: string,
  decision: {
    action: HumanDecisionAction;
    finalPriority?: Priority;
    finalUrgencyScore?: number;
    reason?: string;
  }
): Promise<HumanDecision> {
  return apiClient<HumanDecision>(`/ai/recommendations/${id}/decision`, {
    method: 'POST',
    body: JSON.stringify(decision),
  });
}

export async function getAiAuditEvents(params?: {
  userId?: string;
  action?: string;
  from?: string;
  to?: string;
}): Promise<AuditEvent[]> {
  const query = new URLSearchParams();
  if (params?.userId) query.set('userId', params.userId);
  if (params?.action && params.action !== 'all') query.set('action', params.action);
  if (params?.from) query.set('from', params.from);
  if (params?.to) query.set('to', params.to);

  const qs = query.toString();
  const res = await apiClient<AuditEvent[] | { items?: AuditEvent[] }>(`/ai/audit${qs ? `?${qs}` : ''}`);
  if (Array.isArray(res)) return res;
  if (res && Array.isArray(res.items)) return res.items;
  return [];
}

export async function getAiStats(): Promise<{
  total: number;
  approved: number;
  modified: number;
  rejected: number;
  deferred: number;
  overrideRate: number;
  avgConfidence: number;
  fallbackCount: number;
}> {
  return apiClient('/ai/stats');
}

export async function reanalyseRequest(requestId: string): Promise<AiRecommendation> {
  return apiClient<AiRecommendation>(`/ai/requests/${requestId}/reanalyse`, {
    method: 'POST',
  });
}

export async function getAiHealth(): Promise<{
  geminiEnabled: boolean;
  apiKeyPresent: boolean;
  model: string;
  lastSuccessUtc?: string | null;
  lastErrorUtc?: string | null;
  lastErrorMessage?: string | null;
  callsLastHour: number;
  fallbackCountLastHour: number;
  averageLatencyMs: number;
}> {
  return apiClient('/ai/health');
}
