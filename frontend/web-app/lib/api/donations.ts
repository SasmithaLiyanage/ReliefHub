import { apiClient } from '@/lib/api/client';
import type { Donation, DonationCampaign } from '@/types';

export async function getDonations(params?: {
  crisisEventId?: string;
  campaignId?: string;
  suspicious?: boolean;
}): Promise<Donation[]> {
  const query = new URLSearchParams();
  if (params?.crisisEventId) query.set('crisisEventId', params.crisisEventId);
  if (params?.campaignId && params.campaignId !== 'all') query.set('campaignId', params.campaignId);
  if (params?.suspicious) query.set('suspicious', 'true');

  const qs = query.toString();
  return apiClient<Donation[]>(`/donations${qs ? `?${qs}` : ''}`);
}

export async function createDonation(data: Partial<Donation>): Promise<Donation> {
  return apiClient<Donation>('/donations', {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(data),
  });
}

export async function getDonationCampaigns(crisisEventId?: string): Promise<DonationCampaign[]> {
  const qs = crisisEventId ? `?crisisEventId=${encodeURIComponent(crisisEventId)}` : '';
  return apiClient<DonationCampaign[]>(`/campaigns${qs}`);
}

export async function createDonationCampaign(data: Partial<DonationCampaign>): Promise<DonationCampaign> {
  return apiClient<DonationCampaign>('/campaigns', {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(data),
  });
}
