import { apiClient } from '@/lib/api/client';
import type { Shelter } from '@/types';

export async function getShelters(crisisEventId?: string): Promise<Shelter[]> {
  const qs = crisisEventId ? `?crisisEventId=${encodeURIComponent(crisisEventId)}` : '';
  return apiClient<Shelter[]>(`/shelters${qs}`);
}

export async function getShelter(id: string): Promise<Shelter> {
  return apiClient<Shelter>(`/shelters/${id}`);
}

export async function checkInShelter(
  id: string,
  data: {
    headOfHousehold: string;
    peopleCount: number;
    specialNeeds?: string[];
    requestId?: string;
  }
): Promise<Shelter> {
  return apiClient<Shelter>(`/shelters/${id}/check-in`, {
    method: 'POST',
    body: JSON.stringify(data),
  });
}

export async function checkOutShelter(id: string, allocationId: string): Promise<Shelter> {
  return apiClient<Shelter>(`/shelters/${id}/check-out`, {
    method: 'POST',
    body: JSON.stringify({ allocationId }),
  });
}

export async function createShelter(shelter: Partial<Shelter>): Promise<Shelter> {
  return apiClient<Shelter>('/shelters', {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(shelter),
  });
}

export async function updateShelter(id: string, shelter: Partial<Shelter>): Promise<Shelter> {
  return apiClient<Shelter>(`/shelters/${id}`, {
    method: 'PUT',
    body: JSON.stringify(shelter),
  });
}
