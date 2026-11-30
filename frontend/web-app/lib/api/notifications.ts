import { apiClient } from '@/lib/api/client';
import type { AppNotification } from '@/types';

export async function getNotifications(): Promise<AppNotification[]> {
  return apiClient<AppNotification[]>('/notifications/mine');
}

export async function markNotificationRead(id: string): Promise<void> {
  return apiClient<void>(`/notifications/${id}/read`, {
    method: 'POST',
  });
}

export async function markAllNotificationsRead(): Promise<void> {
  return apiClient<void>('/notifications/read-all', {
    method: 'POST',
  });
}
