import { apiClient } from '@/lib/api/client';
import type { Household } from '@/types';

export async function getMyHousehold(): Promise<Household> {
  return apiClient<Household>('/households/mine');
}

export async function getHouseholds(): Promise<Household[]> {
  return apiClient<Household>('/households/mine').then((h) => (h ? [h] : []));
}

export async function saveHousehold(household: Partial<Household>): Promise<Household> {
  return apiClient<Household>('/households/mine', {
    method: 'POST',
    body: JSON.stringify(household),
  });
}
