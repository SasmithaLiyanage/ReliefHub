import { apiClient } from '@/lib/api/client';
import type { AssistanceRequest, RequestStatus, Priority, DuplicateFlag, Evidence } from '@/types';

export interface CreateAssistanceRequestDto {
  crisisEventId?: string;
  category: string;
  priority: string;
  title: string;
  description: string;
  location: {
    lat: number;
    lng: number;
    address?: string;
    district?: string;
    province?: string;
  };
  householdSize?: number;
  specialNeeds?: string[];
  householdId?: string;
}

export async function getAssistanceRequests(params?: {
  crisisEventId?: string;
  status?: string;
  category?: string;
  priority?: string;
  search?: string;
  suspicious?: boolean;
  overdue?: boolean;
}): Promise<AssistanceRequest[]> {
  const query = new URLSearchParams();
  if (params?.crisisEventId) query.set('crisisEventId', params.crisisEventId);
  if (params?.status && params.status !== 'all') query.set('status', params.status);
  if (params?.category && params.category !== 'all') query.set('category', params.category);
  if (params?.priority && params.priority !== 'all') query.set('priority', params.priority);
  if (params?.search) query.set('search', params.search);
  if (params?.suspicious) query.set('suspicious', 'true');
  if (params?.overdue) query.set('overdue', 'true');

  const qs = query.toString();
  const res = await apiClient<AssistanceRequest[] | { items?: AssistanceRequest[] }>(`/requests${qs ? `?${qs}` : ''}`);
  if (Array.isArray(res)) return res;
  if (res && Array.isArray(res.items)) return res.items;
  return [];
}

export async function getAssistanceRequest(id: string): Promise<AssistanceRequest> {
  return apiClient<AssistanceRequest>(`/requests/${id}`);
}

export async function trackAssistanceRequest(referenceNumber: string): Promise<AssistanceRequest> {
  return apiClient<AssistanceRequest>(`/requests/track/${encodeURIComponent(referenceNumber)}`);
}

export async function createAssistanceRequest(data: CreateAssistanceRequestDto): Promise<AssistanceRequest> {
  return apiClient<AssistanceRequest>('/requests', {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(data),
  });
}

export async function updateRequestStatus(
  id: string,
  status: RequestStatus,
  note?: string,
  priority?: Priority | string
): Promise<AssistanceRequest> {
  return apiClient<AssistanceRequest>(`/requests/${id}/status`, {
    method: 'PUT',
    body: JSON.stringify({ status, note, priority }),
  });
}

export async function escalateRequest(id: string, note?: string): Promise<AssistanceRequest> {
  return apiClient<AssistanceRequest>(`/requests/${id}/escalate`, {
    method: 'POST',
    body: JSON.stringify({ note }),
  });
}

export async function mergeRequests(
  id: string,
  targetRequestId: string,
  reason: string
): Promise<AssistanceRequest> {
  return apiClient<AssistanceRequest>(`/requests/${id}/merge`, {
    method: 'POST',
    body: JSON.stringify({ targetRequestId, reason }),
  });
}

export async function updateDuplicateFlag(
  flagId: string,
  status: 'merged' | 'kept_separate'
): Promise<DuplicateFlag> {
  return apiClient<DuplicateFlag>(`/requests/duplicates/${flagId}`, {
    method: 'PUT',
    body: JSON.stringify({ status }),
  });
}

export async function submitRequestFeedback(
  id: string,
  rating: number,
  comment?: string
): Promise<void> {
  return apiClient<void>(`/requests/${id}/feedback`, {
    method: 'POST',
    body: JSON.stringify({ rating, comment }),
  });
}

export async function uploadRequestEvidence(id: string, formData: FormData): Promise<Evidence> {
  return apiClient<Evidence>(`/requests/${id}/evidence`, {
    method: 'POST',
    body: formData,
  });
}
