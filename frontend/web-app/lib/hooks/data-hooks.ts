'use client';

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import * as api from '@/lib/api';

// ============================================================
// Data Query Hooks
// ============================================================

export function useRequests(params?: {
  crisisEventId?: string;
  status?: string;
  category?: string;
  priority?: string;
  search?: string;
  suspicious?: boolean;
  overdue?: boolean;
}) {
  return useQuery({
    queryKey: ['requests', params],
    queryFn: () => api.getAssistanceRequests(params),
  });
}

export function useRequest(id: string) {
  return useQuery({
    queryKey: ['requests', id],
    queryFn: () => api.getAssistanceRequest(id),
    enabled: !!id,
  });
}

export function useShelters(crisisEventId?: string) {
  return useQuery({
    queryKey: ['shelters', crisisEventId],
    queryFn: () => api.getShelters(crisisEventId),
  });
}

export function useShelter(id: string) {
  return useQuery({
    queryKey: ['shelters', id],
    queryFn: () => api.getShelter(id),
    enabled: !!id,
  });
}

export function useInventory(params?: {
  crisisEventId?: string;
  type?: string;
  category?: string;
  lowStock?: boolean;
  warehouseId?: string;
  search?: string;
}) {
  return useQuery({
    queryKey: ['resources', params],
    queryFn: () => api.getResources(params),
  });
}

export function useDepots(crisisEventId?: string) {
  return useQuery({
    queryKey: ['depots', crisisEventId],
    queryFn: () => api.getResourceDepots(crisisEventId),
  });
}

export function useAllocations(params?: {
  requestId?: string;
  resourceId?: string;
  warehouseId?: string;
  status?: string;
  search?: string;
}) {
  return useQuery({
    queryKey: ['allocations', params],
    queryFn: () => api.getResourceAllocations(params),
  });
}

export function useAiRecommendations(params?: {
  requestId?: string;
  status?: string;
  type?: string;
}) {
  return useQuery({
    queryKey: ['aiRecommendations', params],
    queryFn: () => api.getAiRecommendations(params),
  });
}

export function useAiAudit(params?: {
  userId?: string;
  action?: string;
  from?: string;
  to?: string;
}) {
  return useQuery({
    queryKey: ['aiAudit', params],
    queryFn: () => api.getAiAuditEvents(params),
  });
}

export function useAiStats() {
  return useQuery({
    queryKey: ['aiStats'],
    queryFn: () => api.getAiStats(),
  });
}

export function useAnalyticsKpis(crisisEventId?: string) {
  return useQuery({
    queryKey: ['analyticsKpis', crisisEventId],
    queryFn: () => api.getKpiData(crisisEventId),
  });
}

export function useAnalyticsForecast(category?: string) {
  return useQuery({
    queryKey: ['analyticsForecast', category],
    queryFn: () => api.getDemandForecast(category),
  });
}

export function useAnalyticsOverview(range = '7d') {
  return useQuery({
    queryKey: ['analyticsOverview', range],
    queryFn: () => api.getAnalyticsOverview(range),
  });
}

export function useVolunteers(params?: {
  crisisEventId?: string;
  status?: string;
  skill?: string;
}) {
  return useQuery({
    queryKey: ['volunteers', params],
    queryFn: () => api.getVolunteers(params),
  });
}

export function useVolunteerTasks() {
  return useQuery({
    queryKey: ['volunteerTasks'],
    queryFn: () => api.getVolunteerTasks(),
  });
}

export function useDonations(params?: {
  crisisEventId?: string;
  campaignId?: string;
  suspicious?: boolean;
}) {
  return useQuery({
    queryKey: ['donations', params],
    queryFn: () => api.getDonations(params),
  });
}

export function useDonationCampaigns(crisisEventId?: string) {
  return useQuery({
    queryKey: ['campaigns', crisisEventId],
    queryFn: () => api.getDonationCampaigns(crisisEventId),
  });
}

export function useCommunications(crisisEventId?: string) {
  return useQuery({
    queryKey: ['communications', crisisEventId],
    queryFn: () => api.getCommunications(crisisEventId),
  });
}

export function useCommunicationTemplates() {
  return useQuery({
    queryKey: ['communicationTemplates'],
    queryFn: () => api.getCommunicationTemplates(),
  });
}

export function useOrganisations() {
  return useQuery({
    queryKey: ['organisations'],
    queryFn: () => api.getOrganisations(),
  });
}

export function usePartnerRequests(params?: {
  crisisEventId?: string;
  status?: string;
  type?: string;
}) {
  return useQuery({
    queryKey: ['partnerRequests', params],
    queryFn: () => api.getPartnerRequests(params),
  });
}

export function useUsers() {
  return useQuery({
    queryKey: ['users'],
    queryFn: () => api.getUsers(),
  });
}

export function useSystemHealth() {
  return useQuery({
    queryKey: ['systemHealth'],
    queryFn: () => api.getSystemServices(),
  });
}

export function useCrisisEvents(activeOnly = false) {
  return useQuery({
    queryKey: ['crisisEvents', activeOnly],
    queryFn: () => api.getCrisisEvents(activeOnly),
  });
}

export function useHousehold() {
  return useQuery({
    queryKey: ['household'],
    queryFn: () => api.getMyHousehold(),
  });
}
