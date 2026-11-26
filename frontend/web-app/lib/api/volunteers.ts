import { apiClient } from '@/lib/api/client';
import type { Volunteer, VolunteerTask, Communication, GeoLocation } from '@/types';

export async function getVolunteers(params?: {
  crisisEventId?: string;
  status?: string;
  skill?: string;
}): Promise<Volunteer[]> {
  const query = new URLSearchParams();
  if (params?.crisisEventId) query.set('crisisEventId', params.crisisEventId);
  if (params?.status && params.status !== 'all') query.set('status', params.status);
  if (params?.skill && params.skill !== 'all') query.set('skill', params.skill);

  const qs = query.toString();
  return apiClient<Volunteer[]>(`/volunteers${qs ? `?${qs}` : ''}`);
}

export async function registerVolunteer(data: {
  phone: string;
  skills: string[];
  availability: { dayOfWeek: number; startTime: string; endTime: string }[];
  location: GeoLocation;
  languages?: string[];
}): Promise<Volunteer> {
  return apiClient<Volunteer>('/volunteers/register', {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(data),
  });
}

export async function verifyVolunteer(
  id: string,
  status: 'verified' | 'rejected'
): Promise<Volunteer> {
  return apiClient<Volunteer>(`/volunteers/${id}/verify`, {
    method: 'PUT',
    body: JSON.stringify({ status }),
  });
}

export async function getVolunteerTasks(): Promise<VolunteerTask[]> {
  return apiClient<VolunteerTask[]>('/volunteers/tasks');
}

export async function createVolunteerTask(
  volunteerId: string,
  data: {
    title: string;
    description: string;
    location: GeoLocation;
    requestId?: string;
  }
): Promise<VolunteerTask> {
  return apiClient<VolunteerTask>(`/volunteers/${volunteerId}/tasks`, {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(data),
  });
}

export async function updateVolunteerTaskStatus(
  taskId: string,
  status: 'assigned' | 'accepted' | 'in_progress' | 'completed' | 'cancelled'
): Promise<VolunteerTask> {
  return apiClient<VolunteerTask>(`/volunteers/tasks/${taskId}/status`, {
    method: 'PUT',
    body: JSON.stringify({ status }),
  });
}

export async function mobilizeVolunteers(data: {
  message: string;
  channels: string[];
  skill?: string;
}): Promise<Communication> {
  return apiClient<Communication>('/volunteers/mobilize', {
    method: 'POST',
    body: JSON.stringify(data),
  });
}
