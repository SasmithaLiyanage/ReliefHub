'use client';

// React Query hooks for the user portal. Every hook reads the real API;
// nothing here falls back to mock data.

import { useQuery } from '@tanstack/react-query';
import { useSyncExternalStore } from 'react';
import { hasRealSession } from '@/lib/auth/session';
import {
  getMyAssignments,
  getMyVolunteerStatus,
  getOpportunities,
  getMyRequests,
  getMyTasks,
  getMyVolunteerProfile,
  getProfile,
  getRequest,
  getShelters,
} from '@/lib/api/user-portal';

export const qk = {
  profile: ['portal', 'profile'] as const,
  requests: ['portal', 'requests'] as const,
  request: (id: string) => ['portal', 'request', id] as const,
  volunteer: ['portal', 'volunteer'] as const,
  tasks: ['portal', 'tasks'] as const,
  shelters: (district?: string) => ['portal', 'shelters', district ?? 'all'] as const,
  volunteerStatus: ['portal', 'volunteer', 'status'] as const,
  opportunities: ['portal', 'volunteer', 'opportunities'] as const,
  assignments: ['portal', 'volunteer', 'assignments'] as const,
};

/* ─── Session presence (localStorage / sessionStorage) ──────────────────── */

function subscribe(cb: () => void) {
  window.addEventListener('storage', cb);
  window.addEventListener('focus', cb);
  return () => {
    window.removeEventListener('storage', cb);
    window.removeEventListener('focus', cb);
  };
}

/** `null` while hydrating, then whether a real API session exists. */
export function useRealSession(): boolean | null {
  return useSyncExternalStore(subscribe, hasRealSession, () => null);
}

/* ─── Data ──────────────────────────────────────────────────────────────── */

export const useProfile = (enabled = true) => useQuery({ queryKey: qk.profile, queryFn: getProfile, enabled });

export const useMyRequests = (enabled = true) =>
  useQuery({
    queryKey: qk.requests,
    queryFn: getMyRequests,
    enabled,
    select: (rows) => [...rows].sort((a, b) => +new Date(b.updatedAt) - +new Date(a.updatedAt)),
  });

export const useRequest = (id: string) => useQuery({ queryKey: qk.request(id), queryFn: () => getRequest(id) });

export const useVolunteerProfile = (enabled = true) =>
  useQuery({ queryKey: qk.volunteer, queryFn: getMyVolunteerProfile, enabled });

export const useMyTasks = (enabled = true) => useQuery({ queryKey: qk.tasks, queryFn: getMyTasks, enabled });

export const useShelters = (district?: string) =>
  useQuery({ queryKey: qk.shelters(district), queryFn: () => getShelters({ district }) });

export const useVolunteerStatus = (enabled = true) =>
  useQuery({ queryKey: qk.volunteerStatus, queryFn: getMyVolunteerStatus, enabled });

export const useOpportunities = (enabled = true) =>
  useQuery({ queryKey: qk.opportunities, queryFn: getOpportunities, enabled });

export const useMyAssignments = (enabled = true) =>
  useQuery({ queryKey: qk.assignments, queryFn: getMyAssignments, enabled });
