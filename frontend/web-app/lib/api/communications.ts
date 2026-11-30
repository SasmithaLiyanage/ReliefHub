import { apiClient } from '@/lib/api/client';
import type { Communication, CommunicationTemplate } from '@/types';

export async function getCommunications(crisisEventId?: string): Promise<Communication[]> {
  const qs = crisisEventId ? `?crisisEventId=${encodeURIComponent(crisisEventId)}` : '';
  return apiClient<Communication[]>(`/communications${qs}`);
}

export async function getCommunicationTemplates(): Promise<CommunicationTemplate[]> {
  return apiClient<CommunicationTemplate[]>('/communications/templates');
}

export async function broadcastCommunication(data: {
  subject: string;
  body: string;
  severity: string;
  channels: string[];
  language: string;
  crisisEventId?: string;
  operationalAreaId?: string;
  templateId?: string;
}): Promise<Communication[]> {
  return apiClient<Communication[]>('/communications/broadcast', {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(data),
  });
}
