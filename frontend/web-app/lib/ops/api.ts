// ============================================================
// ReliefHub — Staff operations API (real backend via /api/proxy)
// Every function maps 1:1 to an ASP.NET Core endpoint in backend/ReliefHub.Api/Controllers.
//   • JSON bodies send enums in snake_case (JsonStringEnumConverter(SnakeCaseLower)).
//   • Query-string enums are model-bound by name, so they are sent in PascalCase (`toQueryEnum`).
// ============================================================

import { apiClient } from '@/lib/api/client';
import type * as T from './types';

type Q = Record<string, string | number | boolean | null | undefined>;

/** `in_transit` → `InTransit` for ASP.NET query-string enum binding. */
export const toQueryEnum = (v: string) =>
  v
    .split('_')
    .map((p) => (p ? p[0].toUpperCase() + p.slice(1) : p))
    .join('');

function qs(params?: Q, enumKeys: string[] = []): string {
  if (!params) return '';
  const s = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v === undefined || v === null || v === '' || v === 'all') continue;
    s.set(k, enumKeys.includes(k) && typeof v === 'string' ? toQueryEnum(v) : String(v));
  }
  const out = s.toString();
  return out ? `?${out}` : '';
}

const get = <R>(path: string) => apiClient<R>(path);
const send = <R>(method: 'POST' | 'PUT' | 'DELETE', path: string, body?: unknown, idempotent = false) =>
  apiClient<R>(path, {
    method,
    body: body === undefined ? undefined : JSON.stringify(body),
    idempotencyKey: idempotent ? crypto.randomUUID() : undefined,
  });

/** Accepts either a bare array or a PagedResult and returns the items. */
async function items<R>(p: Promise<R[] | T.Paged<R>>): Promise<R[]> {
  const res = await p;
  if (Array.isArray(res)) return res;
  return res?.items ?? [];
}

/* ─── Crisis events (/api/crisis-events) ────────────────────────────────── */

export const crisis = {
  list: (p?: { active?: boolean; status?: T.CrisisStatus; type?: T.CrisisType; search?: string }) =>
    items(get<T.CrisisEvent[] | T.Paged<T.CrisisEvent>>(`/crisis-events${qs({ ...p, pageSize: 200 }, ['status', 'type'])}`)),
  create: (body: {
    name: string;
    type: T.CrisisType;
    severity: T.Severity;
    description?: string;
    location?: T.Geo;
    operationalArea?: { name: string; centerLatitude: number; centerLongitude: number; radiusKm: number };
    affectedPopulation: number;
    startDate?: string;
  }) => send<T.CrisisEvent>('POST', '/crisis-events', body),
  update: (
    id: string,
    body: {
      name: string;
      type: T.CrisisType;
      severity: T.Severity;
      status: T.CrisisStatus;
      description?: string;
      location?: T.Geo;
      affectedPopulation: number;
    },
  ) => send<T.CrisisEvent>('PUT', `/crisis-events/${id}`, body),
  declare: (id: string) => send<T.CrisisEvent>('POST', `/crisis-events/${id}/declare`),
  close: (id: string) => send<T.CrisisEvent>('POST', `/crisis-events/${id}/close`),
};

/* ─── Assistance requests (/api/requests) ───────────────────────────────── */

export const requests = {
  list: async (p?: {
    crisisEventId?: string;
    status?: string;
    category?: string;
    urgency?: string;
    search?: string;
    overdue?: boolean;
    suspicious?: boolean;
    page?: number;
    pageSize?: number;
  }) => {
    const res = await get<T.Paged<T.AssistanceRequest> | T.AssistanceRequest[]>(
      `/requests${qs({ pageSize: 200, ...p })}`,
    );
    return Array.isArray(res) ? { items: res, totalCount: res.length, page: 1, pageSize: res.length } : res;
  },
  get: (id: string) => get<T.AssistanceRequest>(`/requests/${id}`),
  /** Status values are parsed case-insensitively by the backend (`underreview`, `Approved`, …). */
  setStatus: (id: string, status: T.RequestStatus, note?: string, priority?: T.Priority) =>
    send<T.AssistanceRequest>('PUT', `/requests/${id}/status`, { status, note: note || undefined, priority }),
  assign: (id: string, body: { userId?: string; team?: string; note?: string }) =>
    send<T.AssistanceRequest>('POST', `/requests/${id}/assign`, body),
  escalate: (id: string, note?: string) => send<T.AssistanceRequest>('POST', `/requests/${id}/escalate`, { note }),
  merge: (id: string, targetRequestId: string, reason: string) =>
    send<T.AssistanceRequest>('POST', `/requests/${id}/merge`, { targetRequestId, reason }),
  close: (id: string, note?: string) => send<T.AssistanceRequest>('POST', `/requests/${id}/close`, { note }),
  reject: (id: string, note?: string) => send<T.AssistanceRequest>('POST', `/requests/${id}/reject`, { note }),
  reviewDuplicate: (flagId: string, status: 'merged' | 'kept_separate') =>
    send<T.DuplicateFlag>('PUT', `/requests/duplicates/${flagId}`, { status }),
};

/* ─── AI governance (/api/ai) ───────────────────────────────────────────── */

export const ai = {
  recommendations: (p?: { requestId?: string; status?: string; type?: string }) =>
    items(get<T.AiRecommendation[] | T.Paged<T.AiRecommendation>>(`/ai/recommendations${qs(p)}`)),
  decide: (
    id: string,
    body: { decision: T.DecisionAction; finalPriority?: T.Priority; finalUrgencyScore?: number; reason?: string },
  ) => send<T.HumanDecision>('POST', `/ai/recommendations/${id}/decision`, body),
  audit: (p?: { action?: string; from?: string; to?: string; page?: number; pageSize?: number }) =>
    get<T.Paged<T.AiAuditEvent>>(`/ai/audit${qs({ pageSize: 100, ...p })}`),
  stats: () => get<T.AiStats>('/ai/stats'),
  health: () => get<T.AiHealth>('/ai/health'),
  reanalyse: (requestId: string) =>
    send<T.AiRecommendation>('POST', `/ai/requests/${requestId}/reanalyse`),
  analyzeRequest: (requestId: string) =>
    send<T.AiRecommendation>('POST', `/ai/requests/${requestId}/reanalyse`),
};

/* ─── Logistics (/api/inventory, /warehouses, /resource-types, /allocations, /dispatches, /logistics) ── */

export const logistics = {
  summary: (crisisEventId?: string) => get<T.LogisticsSummary>(`/logistics/summary${qs({ crisisEventId })}`),
  inventory: (p?: {
    crisisEventId?: string;
    warehouseId?: string;
    category?: string;
    lowStock?: boolean;
    search?: string;
    page?: number;
    pageSize?: number;
  }) => get<T.Paged<T.InventoryItem>>(`/inventory${qs({ pageSize: 200, ...p })}`),
  createInventory: (body: {
    resourceTypeId: string;
    warehouseId: string;
    crisisEventId?: string;
    quantityTotal: number;
    reorderLevel: number;
    district?: string;
    province?: string;
  }) => send<T.InventoryItem>('POST', '/inventory', body),
  updateInventory: (id: string, body: { quantityTotal: number; reorderLevel: number; rowVersion: string }) =>
    send<T.InventoryItem>('PUT', `/inventory/${id}`, body),
  adjustStock: (id: string, body: { quantityDelta: number; reason?: string; rowVersion: string }) =>
    send<T.InventoryItem>('POST', `/inventory/${id}/adjust`, body),
  warehouses: (p?: { crisisEventId?: string; search?: string; isActive?: boolean }) =>
    items(get<T.Paged<T.Warehouse>>(`/warehouses${qs({ pageSize: 200, ...p })}`)),
  createWarehouse: (body: {
    name: string;
    organisationId: string;
    crisisEventId?: string;
    addressText: string;
    district?: string;
    province?: string;
    latitude: number;
    longitude: number;
    isActive: boolean;
  }) => send<T.Warehouse>('POST', '/warehouses', body),
  updateWarehouse: (
    id: string,
    body: {
      name: string;
      crisisEventId?: string;
      addressText: string;
      district?: string;
      province?: string;
      latitude: number;
      longitude: number;
      isActive: boolean;
    },
  ) => send<T.Warehouse>('PUT', `/warehouses/${id}`, body),
  deactivateWarehouse: (id: string) => send<T.Warehouse>('POST', `/warehouses/${id}/deactivate`),
  resourceTypes: (p?: { category?: string; search?: string }) =>
    items(get<T.Paged<T.ResourceType>>(`/resource-types${qs({ pageSize: 200, ...p }, ['category'])}`)),
  createResourceType: (body: { name: string; category: T.ResourceCategory; unit: string; isPerishable: boolean }) =>
    send<T.ResourceType>('POST', '/resource-types', body),
  allocations: (p?: { requestId?: string; status?: T.AllocationStatus; search?: string }) =>
    items(get<T.ResourceAllocation[] | T.Paged<T.ResourceAllocation>>(`/allocations${qs({ pageSize: 200, ...p }, ['status'])}`)),
  propose: (body: { requestId: string; resourceTypeId: string; requestedQuantity: number; unit?: string; maxCandidates?: number }) =>
    send<T.AllocationProposal>('POST', '/allocations/propose', body),
  allocate: (body: { resourceId: string; quantity: number; requestId?: string; unit?: string; recipient?: string; notes?: string }) =>
    send<T.ResourceAllocation>('POST', '/allocations', body, true),
  setAllocationStatus: (id: string, status: T.AllocationStatus, notes?: string) =>
    send<T.ResourceAllocation>('PUT', `/allocations/${id}/status`, { status, notes }),
  dispatches: (p?: { status?: T.DispatchStatus; driverSearch?: string; resourceAllocationId?: string }) =>
    items(get<T.Paged<T.DispatchRecord>>(`/dispatches${qs({ pageSize: 200, ...p }, ['status'])}`)),
  createDispatch: (body: {
    resourceAllocationId: string;
    vehicleDescription: string;
    driverName: string;
    driverPhone: string;
    routeDistanceKm?: number;
    estimatedMinutes?: number;
    notes?: string;
  }) => send<T.DispatchRecord>('POST', '/dispatches', body, true),
  setDispatchStatus: (id: string, status: T.DispatchStatus, notes?: string) =>
    send<T.DispatchRecord>('PUT', `/dispatches/${id}/status`, { status, notes }),
};

/* ─── Shelters (/api/shelters) ──────────────────────────────────────────── */

export type ShelterInput = {
  name: string;
  organisationId: string;
  crisisEventId?: string;
  addressText: string;
  latitude: number;
  longitude: number;
  capacity: number;
  isAccessible: boolean;
  status: T.ShelterStatus;
  contactPhone?: string;
  contactPerson?: string;
  district?: string;
  province?: string;
};

export const shelters = {
  list: (p?: { crisisEventId?: string; district?: string; status?: T.ShelterStatus; search?: string }) =>
    items(get<T.Shelter[] | T.Paged<T.Shelter>>(`/shelters${qs({ includeAllStatuses: true, pageSize: 500, ...p }, ['status'])}`)),
  create: (body: ShelterInput) => send<T.Shelter>('POST', '/shelters', body, true),
  update: (id: string, body: Omit<ShelterInput, 'organisationId'>) => send<T.Shelter>('PUT', `/shelters/${id}`, body),
  facilities: (id: string) => items(get<T.ShelterFacility[] | T.Paged<T.ShelterFacility>>(`/shelters/${id}/facilities`)),
  upsertFacility: (id: string, body: { type: T.FacilityType; isAvailable: boolean; notes?: string }) =>
    send<T.ShelterFacility>('POST', `/shelters/${id}/facilities`, body),
  deleteFacility: (id: string, facilityId: string) => send<void>('DELETE', `/shelters/${id}/facilities/${facilityId}`),
  allocations: (id: string) => items(get<T.ShelterAllocation[] | T.Paged<T.ShelterAllocation>>(`/shelters/${id}/allocations`)),
  reserve: (id: string, body: { headOfHousehold: string; peopleCount: number; requestId?: string; specialNeeds?: string[]; checkInImmediately?: boolean }) =>
    send<T.ShelterAllocation>('POST', `/shelters/${id}/allocations`, body, true),
  checkIn: (id: string, body: { allocationId?: string; headOfHousehold?: string; peopleCount: number; specialNeeds?: string[]; requestId?: string }) =>
    send<T.Shelter>('POST', `/shelters/${id}/check-in`, body),
  checkOut: (id: string, allocationId: string) => send<T.Shelter>('POST', `/shelters/${id}/check-out`, { allocationId }),
};

/* ─── Volunteers (/api/volunteers) ──────────────────────────────────────── */

export const volunteers = {
  list: (p?: { status?: T.VolunteerStatus; verificationStatus?: T.VerificationStatus; skill?: string; search?: string }) =>
    items(get<T.Volunteer[] | T.Paged<T.Volunteer>>(`/volunteers${qs({ pageSize: 500, ...p }, ['status', 'verificationStatus'])}`)),
  verify: (id: string, status: T.VerificationStatus, notes?: string) =>
    send<T.Volunteer>('PUT', `/volunteers/${id}/verify`, { status, notes }),
  tasks: (p?: { status?: T.VolunteerTaskStatus; search?: string; crisisEventId?: string }) =>
    items(get<T.VolunteerTask[] | T.Paged<T.VolunteerTask>>(`/volunteers/tasks${qs({ pageSize: 500, ...p }, ['status'])}`)),
  createTask: (body: {
    title: string;
    description: string;
    location: T.Geo;
    crisisEventId?: string;
    requestId?: string;
    requiredSkillName?: string;
    volunteersNeeded: number;
    startsAtUtc?: string;
    endsAtUtc?: string;
  }) => send<T.VolunteerTask>('POST', '/volunteers/tasks', body, true),
  updateTask: (
    id: string,
    body: { title: string; description: string; location: T.Geo; requiredSkillName?: string; volunteersNeeded: number; startsAtUtc?: string; endsAtUtc?: string },
  ) => send<T.VolunteerTask>('PUT', `/volunteers/tasks/${id}`, body),
  deleteTask: (id: string) => send<void>('DELETE', `/volunteers/tasks/${id}`),
  setTaskStatus: (id: string, status: T.VolunteerTaskStatus, hoursWorked?: number) =>
    send<T.VolunteerTask>('PUT', `/volunteers/tasks/${id}/status`, { status, hoursWorked }),
  assignments: (taskId: string) => items(get<T.TaskAssignment[] | T.Paged<T.TaskAssignment>>(`/volunteers/tasks/${taskId}/assignments`)),
  offer: (taskId: string, volunteerId: string, aiRecommendationId?: string) =>
    send<T.TaskAssignment>('POST', `/volunteers/tasks/${taskId}/assignments`, { volunteerId, aiRecommendationId }),
  completeAssignment: (assignmentId: string, hoursWorked: number) =>
    send<T.TaskAssignment>('POST', `/volunteers/assignments/${assignmentId}/complete`, { hoursWorked }),
  match: (taskId: string) => get<T.VolunteerMatchResponse>(`/volunteers/match${qs({ taskId })}`),
  approveMatch: (recommendationId: string, volunteerId?: string) =>
    send<T.TaskAssignment>('POST', `/volunteers/match/${recommendationId}/approve`, { volunteerId }),
  mobilize: (body: { message: string; subject?: string; channels: T.CommunicationType[]; skill?: string; crisisEventId?: string; language?: string }) =>
    send<T.Communication>('POST', '/volunteers/mobilize', body),
};

/* ─── Donations (/api/donations, /donors, /campaigns) ──────────────────── */

export const donations = {
  list: (p?: { campaignId?: string; suspicious?: boolean; type?: T.DonationType; status?: T.DonationStatus; search?: string; crisisEventId?: string }) =>
    items(get<T.Donation[] | T.Paged<T.Donation>>(`/donations${qs({ pageSize: 500, ...p }, ['type', 'status'])}`)),
  record: (body: {
    type: T.DonationType;
    amount?: number;
    currency?: string;
    items?: T.DonationItem[];
    campaignId?: string;
    donorId?: string;
    donorName?: string;
    isAnonymous?: boolean;
    resourceTypeId?: string;
    quantity?: number;
    materialDescription?: string;
  }) => send<T.Donation>('POST', '/donations', body, true),
  review: (id: string, isFlagged: boolean, reason?: string) =>
    send<T.Donation>('PUT', `/donations/${id}/review`, { isFlagged, reason }),
  allocations: (donationId?: string) =>
    get<T.DonationAllocation[]>(donationId ? `/donations/${donationId}/allocations` : '/donations/allocations?pageSize=500'),
  allocate: (id: string, body: { crisisEventId: string; amount: number; purpose: string }) =>
    send<T.DonationAllocation>('POST', `/donations/${id}/allocations`, body),
  expenditures: (campaignId?: string) => items(get<T.Expenditure[] | T.Paged<T.Expenditure>>(`/donations/expenditures${qs({ campaignId, pageSize: 500 })}`)),
  transparency: (campaignId: string) => get<T.CampaignTransparency>(`/donations/transparency/${campaignId}`),
  donors: (search?: string) => items(get<T.Donor[] | T.Paged<T.Donor>>(`/donors${qs({ search, pageSize: 500 })}`)),
  registerDonor: (body: { displayName: string; email?: string; organisationId?: string; isAnonymous?: boolean }) =>
    send<T.Donor>('POST', '/donors', body),
  campaigns: (p?: { crisisEventId?: string; status?: T.CampaignStatus }) =>
    items(get<T.Campaign[] | T.Paged<T.Campaign>>(`/campaigns${qs({ pageSize: 200, ...p }, ['status'])}`)),
  createCampaign: (body: {
    name: string;
    description: string;
    crisisEventId: string;
    goalAmount: number;
    currency?: string;
    startDate?: string;
    endDate?: string;
    status: T.CampaignStatus;
  }) => send<T.Campaign>('POST', '/campaigns', body),
  updateCampaign: (
    id: string,
    body: { name: string; description: string; goalAmount: number; startDate?: string; endDate?: string; status: T.CampaignStatus },
  ) => send<T.Campaign>('PUT', `/campaigns/${id}`, body),
  recordExpenditure: (campaignId: string, body: { amount: number; description: string; category: string; spentAtUtc?: string }) =>
    send<T.Expenditure>('POST', `/campaigns/${campaignId}/expenditures`, body),
};

/* ─── Communications (/api/communications, /announcements, /notifications) ─ */

export const comms = {
  list: (p?: { type?: T.CommunicationType; status?: T.CommunicationStatus; search?: string; crisisEventId?: string }) =>
    items(get<T.Communication[] | T.Paged<T.Communication>>(`/communications${qs({ pageSize: 200, ...p }, ['type', 'status'])}`)),
  templates: (language?: string) => items(get<T.CommunicationTemplate[] | T.Paged<T.CommunicationTemplate>>(`/communications/templates${qs({ language })}`)),
  broadcast: (body: {
    subject: string;
    body: string;
    severity: T.Severity;
    channels: T.CommunicationType[];
    language: string;
    crisisEventId?: string;
    templateId?: string;
  }) => send<T.Communication[]>('POST', '/communications/broadcast', body, true),
  announcements: (p?: { crisisEventId?: string; publishedOnly?: boolean; search?: string }) =>
    items(get<T.Announcement[] | T.Paged<T.Announcement>>(`/announcements${qs({ pageSize: 200, ...p })}`)),
  createAnnouncement: (body: { crisisEventId: string; title: string; message: string; languages: string; severity: T.Severity }) =>
    send<T.Announcement>('POST', '/announcements', body),
  updateAnnouncement: (id: string, body: { title: string; message: string; languages: string; severity: T.Severity }) =>
    send<T.Announcement>('PUT', `/announcements/${id}`, body),
  deleteAnnouncement: (id: string) => send<void>('DELETE', `/announcements/${id}`),
  publishAnnouncement: (id: string) => send<T.Announcement>('POST', `/announcements/${id}/publish`),
  myNotifications: () => get<T.AppNotification[]>('/notifications/mine?pageSize=30'),
  markRead: (id: string) => send<void>('POST', `/notifications/${id}/read`),
  markAllRead: () => send<void>('POST', '/notifications/read-all'),
};

/* ─── Partners (/api/organisations, /partner-requests) ─────────────────── */

export type OrganisationInput = {
  name: string;
  type: T.OrganisationType;
  contactPerson?: string;
  contactEmail?: string;
  contactPhone?: string;
  memberCount: number;
  country?: string;
  location?: T.Geo;
};

export const partners = {
  organisations: (p?: { type?: T.OrganisationType; isActive?: boolean; search?: string }) =>
    items(get<T.Organisation[] | T.Paged<T.Organisation>>(`/organisations${qs({ pageSize: 500, ...p }, ['type'])}`)),
  createOrganisation: (body: OrganisationInput) => send<T.Organisation>('POST', '/organisations', body),
  updateOrganisation: (id: string, body: OrganisationInput & { isActive: boolean }) =>
    send<T.Organisation>('PUT', `/organisations/${id}`, body),
  requests: (p?: { status?: T.PartnerRequestStatus; type?: T.PartnerRequestType; crisisEventId?: string; search?: string }) =>
    items(get<T.PartnerRequest[] | T.Paged<T.PartnerRequest>>(`/partner-requests${qs({ pageSize: 200, ...p }, ['status', 'type'])}`)),
  createRequest: (body: {
    toOrganisationId: string;
    /** Optional: defaults server-side to the caller's own organisation. */
    fromOrganisationId?: string;
    type: T.PartnerRequestType;
    description: string;
    resourceTypeId?: string;
    quantity?: number;
    unit?: string;
    crisisEventId: string;
  }) => send<T.PartnerRequest>('POST', '/partner-requests', body, true),
  respond: (id: string, status: 'accepted' | 'declined', responseNotes?: string) =>
    send<T.PartnerRequest>('PUT', `/partner-requests/${id}/respond`, { status, responseNotes }),
};

/* ─── Analytics (/api/analytics) ────────────────────────────────────────── */

export const analytics = {
  kpis: (crisisEventId?: string) => get<T.Kpis>(`/analytics/kpis${qs({ crisisEventId })}`),
  overview: (range: string, crisisEventId?: string) =>
    get<T.AnalyticsOverview>(`/analytics/overview${qs({ range, crisisEventId })}`),
  timeseries: (metric: string, days: number, crisisEventId?: string) =>
    items(get<T.TimeseriesPoint[] | T.Paged<T.TimeseriesPoint>>(`/analytics/timeseries${qs({ metric, days, crisisEventId })}`)),
  forecast: (category?: string, horizonDays = 14) =>
    items(get<T.DemandForecast[] | T.Paged<T.DemandForecast>>(`/analytics/forecast${qs({ category, horizonDays })}`)),
  exportCsv: (crisisEventId?: string) =>
    apiClient<string>(`/analytics/export${qs({ crisisEventId })}`, { headers: { Accept: 'text/csv' } }),
  sitrep: (crisisEventId?: string) => send<T.Sitrep>('POST', '/analytics/sitrep', { crisisEventId }),
};

/* ─── Admin (/api/users, /api/admin) ────────────────────────────────────── */

export const admin = {
  users: () => get<T.UserAccount[]>('/users'),
  createUser: (body: { email: string; fullName: string; password: string; role: string; organisationId?: string }) =>
    send<T.UserAccount>('POST', '/users', body),
  changeRole: (id: string, role: string) => send<T.UserAccount>('PUT', `/users/${id}/role`, { role }),
  setActive: (id: string, isActive: boolean) => send<T.UserAccount>('PUT', `/users/${id}/active`, { isActive }),
  audit: (p?: { aiRelated?: boolean; entityType?: string; action?: string; search?: string; from?: string; to?: string; page?: number; pageSize?: number }) =>
    items(get<T.AdminAuditEvent[] | T.Paged<T.AdminAuditEvent>>(`/admin/audit${qs({ pageSize: 200, ...p })}`)),
  systemHealth: () => get<T.SystemService[]>('/admin/system-health'),
};
