import { apiClient } from '@/lib/api/client';
import type { KpiData, DemandForecast } from '@/types';

export async function getKpiData(crisisEventId?: string): Promise<KpiData> {
  const qs = crisisEventId ? `?crisisEventId=${encodeURIComponent(crisisEventId)}` : '';
  return apiClient<KpiData>(`/analytics/kpis${qs}`);
}

export async function getDemandForecast(category?: string): Promise<DemandForecast[]> {
  const qs = category && category !== 'all' ? `?category=${encodeURIComponent(category)}` : '';
  return apiClient<DemandForecast[]>(`/analytics/forecast${qs}`);
}

export async function getAnalyticsOverview(range = '7d'): Promise<{
  requestsByCategory: { category: string; count: number }[];
  requestsByStatus: { status: string; count: number }[];
  dailyVolume: { date: string; count: number }[];
  avgResponseTimeHours: number;
  stockConsumptionRate: number;
}> {
  return apiClient(`/analytics/overview?range=${encodeURIComponent(range)}`);
}

export async function exportAnalyticsCsv(): Promise<string> {
  return apiClient<string>('/analytics/export');
}

export async function generateSitRep(crisisEventId?: string): Promise<{ summary: string }> {
  return apiClient<{ summary: string }>('/analytics/sitrep', {
    method: 'POST',
    body: JSON.stringify({ crisisEventId }),
  });
}
