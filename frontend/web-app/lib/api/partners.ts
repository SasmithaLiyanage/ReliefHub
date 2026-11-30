import { apiClient } from '@/lib/api/client';
import type { Organisation, PartnerRequest } from '@/types';

export async function getOrganisations(): Promise<Organisation[]> {
  return apiClient<Organisation[]>('/organisations');
}

export async function createOrganisation(data: Partial<Organisation>): Promise<Organisation> {
  return apiClient<Organisation>('/organisations', {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(data),
  });
}

export async function getPartnerRequests(params?: {
  crisisEventId?: string;
  status?: string;
  type?: string;
}): Promise<PartnerRequest[]> {
  const query = new URLSearchParams();
  if (params?.crisisEventId) query.set('crisisEventId', params.crisisEventId);
  if (params?.status && params.status !== 'all') query.set('status', params.status);
  if (params?.type && params.type !== 'all') query.set('type', params.type);

  const qs = query.toString();
  return apiClient<PartnerRequest[]>(`/partner-requests${qs ? `?${qs}` : ''}`);
}

export async function createPartnerRequest(data: {
  toOrganisationId: string;
  fromOrganisationId?: string;
  type: string;
  description: string;
  resourceTypeId?: string;
  quantity?: number;
  unit?: string;
  crisisEventId?: string;
}): Promise<PartnerRequest> {
  return apiClient<PartnerRequest>('/partner-requests', {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(data),
  });
}

export async function respondPartnerRequest(
  id: string,
  status: 'accepted' | 'declined',
  responseNotes?: string
): Promise<PartnerRequest> {
  return apiClient<PartnerRequest>(`/partner-requests/${id}/respond`, {
    method: 'PUT',
    body: JSON.stringify({ status, responseNotes }),
  });
}
