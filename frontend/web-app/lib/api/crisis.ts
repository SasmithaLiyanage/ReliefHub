import { apiClient } from '@/lib/api/client';
import type { CrisisEvent } from '@/types';

export async function getCrisisEvents(activeOnly = false): Promise<CrisisEvent[]> {
  const qs = activeOnly ? '?active=true' : '';
  return apiClient<CrisisEvent[]>(`/crisis-events${qs}`);
}

export async function getCrisisEvent(id: string): Promise<CrisisEvent> {
  return apiClient<CrisisEvent>(`/crisis-events/${id}`);
}

export async function createCrisisEvent(data: Partial<CrisisEvent>): Promise<CrisisEvent> {
  return apiClient<CrisisEvent>('/crisis-events', {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(data),
  });
}

export async function updateCrisisEvent(id: string, data: Partial<CrisisEvent>): Promise<CrisisEvent> {
  return apiClient<CrisisEvent>(`/crisis-events/${id}`, {
    method: 'PUT',
    body: JSON.stringify(data),
  });
}

export async function closeCrisisEvent(id: string): Promise<CrisisEvent> {
  return apiClient<CrisisEvent>(`/crisis-events/${id}/close`, {
    method: 'POST',
  });
}
