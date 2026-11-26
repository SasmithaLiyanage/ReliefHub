import { apiClient } from '@/lib/api/client';
import type { User, UserRole, SystemService, AuditEvent } from '@/types';

export async function getUsers(): Promise<User[]> {
  return apiClient<User[]>('/users');
}

export async function createUser(data: {
  email: string;
  fullName: string;
  password: string;
  role: UserRole;
  organisationId?: string;
}): Promise<User> {
  return apiClient<User>('/users', {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(data),
  });
}

export async function updateUserRole(id: string, role: UserRole): Promise<User> {
  return apiClient<User>(`/users/${id}/role`, {
    method: 'PUT',
    body: JSON.stringify({ role }),
  });
}

export async function updateUserActive(id: string, isActive: boolean): Promise<User> {
  return apiClient<User>(`/users/${id}/active`, {
    method: 'PUT',
    body: JSON.stringify({ isActive }),
  });
}

export async function getSystemServices(): Promise<SystemService[]> {
  return apiClient<SystemService[]>('/admin/system-health');
}

export async function getAdminAuditEvents(params?: {
  aiRelated?: boolean;
  entityType?: string;
  userId?: string;
  from?: string;
  to?: string;
  search?: string;
}): Promise<AuditEvent[]> {
  const query = new URLSearchParams();
  if (params?.aiRelated) query.set('aiRelated', 'true');
  if (params?.entityType) query.set('entityType', params.entityType);
  if (params?.userId) query.set('userId', params.userId);
  if (params?.from) query.set('from', params.from);
  if (params?.to) query.set('to', params.to);
  if (params?.search) query.set('search', params.search);

  const qs = query.toString();
  const res = await apiClient<AuditEvent[] | { items?: AuditEvent[] }>(`/admin/audit${qs ? `?${qs}` : ''}`);
  if (Array.isArray(res)) return res;
  if (res && Array.isArray(res.items)) return res.items;
  return [];
}
