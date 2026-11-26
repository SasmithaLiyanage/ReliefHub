import { apiClient } from '@/lib/api/client';
import type { Resource, ResourceDepot, ResourceAllocation } from '@/types';

export async function getResources(params?: {
  crisisEventId?: string;
  type?: string;
  category?: string;
  lowStock?: boolean;
  warehouseId?: string;
  search?: string;
}): Promise<Resource[]> {
  const query = new URLSearchParams();
  if (params?.crisisEventId) query.set('crisisEventId', params.crisisEventId);
  if (params?.type && params.type !== 'all') query.set('type', params.type);
  if (params?.category && params.category !== 'all') query.set('category', params.category);
  if (params?.lowStock) query.set('lowStock', 'true');
  if (params?.warehouseId && params.warehouseId !== 'all') query.set('warehouseId', params.warehouseId);
  if (params?.search) query.set('search', params.search);

  const qs = query.toString();
  return apiClient<Resource[]>(`/resources${qs ? `?${qs}` : ''}`);
}

export async function getResourceDepots(crisisEventId?: string): Promise<ResourceDepot[]> {
  const qs = crisisEventId ? `?crisisEventId=${encodeURIComponent(crisisEventId)}` : '';
  return apiClient<ResourceDepot[]>(`/depots${qs}`);
}

export async function getResourceAllocations(params?: {
  requestId?: string;
  resourceId?: string;
  warehouseId?: string;
  status?: string;
  search?: string;
}): Promise<ResourceAllocation[]> {
  const query = new URLSearchParams();
  if (params?.requestId) query.set('requestId', params.requestId);
  if (params?.resourceId) query.set('resourceId', params.resourceId);
  if (params?.warehouseId) query.set('warehouseId', params.warehouseId);
  if (params?.status && params.status !== 'all') query.set('status', params.status);
  if (params?.search) query.set('search', params.search);

  const qs = query.toString();
  return apiClient<ResourceAllocation[]>(`/allocations${qs ? `?${qs}` : ''}`);
}

export async function createResourceAllocation(data: {
  resourceId: string;
  quantity: number;
  requestId: string;
  unit?: string;
  recipient?: string;
  notes?: string;
}): Promise<ResourceAllocation> {
  return apiClient<ResourceAllocation>('/allocations', {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(data),
  });
}

export async function updateAllocationStatus(
  id: string,
  status: string,
  notes?: string
): Promise<ResourceAllocation> {
  return apiClient<ResourceAllocation>(`/allocations/${id}/status`, {
    method: 'PUT',
    body: JSON.stringify({ status, notes }),
  });
}

export async function adjustResourceStock(
  id: string,
  quantityDelta: number,
  reason?: string,
  rowVersion?: string
): Promise<Resource> {
  return apiClient<Resource>(`/resources/${id}/adjust`, {
    method: 'POST',
    body: JSON.stringify({ quantityDelta, reason, rowVersion }),
  });
}

export async function createResource(data: {
  resourceTypeId: string;
  warehouseId: string;
  crisisEventId?: string;
  quantityTotal: number;
  reorderLevel: number;
  district?: string;
  province?: string;
}): Promise<Resource> {
  return apiClient<Resource>('/resources', {
    method: 'POST',
    idempotencyKey: crypto.randomUUID(),
    body: JSON.stringify(data),
  });
}

export async function getLogisticsSummary(crisisEventId?: string): Promise<{
  totalResources: number;
  totalAllocations: number;
  criticalShortages: number;
  utilizationRate: number;
}> {
  const qs = crisisEventId ? `?crisisEventId=${encodeURIComponent(crisisEventId)}` : '';
  return apiClient(`/logistics/summary${qs}`);
}
