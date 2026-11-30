// ============================================================
// ReliefHub — User portal API (real backend, no mock data)
// Mirrors backend/ReliefHub.Api controllers available to any
// signed-in user: Auth, Requests, Volunteers, Shelters.
// ============================================================

import { API_BASE } from '@/lib/api';
import { getAccessToken, refreshSession } from '@/lib/auth/session';

/* ─── Errors ─────────────────────────────────────────────────────────────── */

export class ApiError extends Error {
  constructor(
    message: string,
    public readonly status: number | null,
    public readonly fieldErrors: Record<string, string> = {},
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

async function toApiError(res: Response): Promise<ApiError> {
  let detail: string | undefined;
  const fieldErrors: Record<string, string> = {};
  try {
    const body = await res.json();
    detail = body?.detail ?? body?.message;
    if (body?.errors && typeof body.errors === 'object') {
      for (const [k, v] of Object.entries(body.errors as Record<string, string[]>)) fieldErrors[k] = v?.[0] ?? '';
    }
  } catch {
    /* empty body */
  }
  const fallback: Record<number, string> = {
    400: 'Please check the highlighted details and try again.',
    401: 'Your session has expired. Please sign in again.',
    403: "You don't have access to this.",
    404: "We couldn't find that.",
    409: 'This action is no longer possible.',
    429: 'Too many requests. Please wait a moment and try again.',
  };
  return new ApiError(
    detail ?? fallback[res.status] ?? 'Something went wrong on our side. Please try again shortly.',
    res.status,
    fieldErrors,
  );
}

/* ─── HTTP ───────────────────────────────────────────────────────────────── */

type Opts = { method?: string; body?: unknown; headers?: Record<string, string>; auth?: boolean };

/**
 * Fetch against the ReliefHub API with the signed-in user's JWT. On a 401 it
 * renews the session once with the refresh token and retries.
 */
async function apiFetch<T>(path: string, { method = 'GET', body, headers = {}, auth = true }: Opts = {}): Promise<T> {
  const send = () => {
    const token = auth ? getAccessToken() : null;
    // When using httpOnly-cookie sessions (from /api/auth/login), route through /api/proxy
    // so Next.js attaches the Bearer access_token cookie and handles 401 refresh.
    const url = auth && !token ? `/api/proxy${path}` : `${API_BASE}${path}`;
    return fetch(url, {
      method,
      credentials: 'include',
      headers: {
        ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...headers,
      },
      body: body !== undefined ? JSON.stringify(body) : undefined,
    });
  };

  let res: Response;
  try {
    res = await send();
    if (res.status === 401 && auth && (await refreshSession())) res = await send();
  } catch {
    throw new ApiError("We couldn't reach the ReliefHub server. Check your connection and try again.", null);
  }
  if (!res.ok) throw await toApiError(res);
  if (res.status === 204) return undefined as T;
  const text = await res.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

/* ─── Shared types ───────────────────────────────────────────────────────── */

export interface Geo {
  lat: number;
  lng: number;
  address?: string | null;
  district?: string | null;
  province?: string | null;
}

/* ─── Account ────────────────────────────────────────────────────────────── */

export interface Profile {
  id: string;
  email: string;
  fullName: string;
  role: string; // e.g. "Citizen"
  isActive: boolean;
}

export const getProfile = () => apiFetch<Profile>('/auth/me');

/* ─── Assistance requests ───────────────────────────────────────────────── */

/** Backend sends `RequestStatus.ToString().ToLowerInvariant()` – e.g. "underreview". */
export type RequestStatus =
  | 'submitted'
  | 'underreview'
  | 'verified'
  | 'approved'
  | 'allocated'
  | 'dispatched'
  | 'delivered'
  | 'closed'
  | 'rejected'
  | 'escalated'
  | 'merged';

export const REQUEST_CATEGORIES = [
  'food',
  'water',
  'shelter',
  'medical',
  'clothing',
  'sanitation',
  'education',
  'psychosocial',
  'transport',
  'other',
] as const;
export type RequestCategory = (typeof REQUEST_CATEGORIES)[number];
export type RequestPriority = 'low' | 'medium' | 'high' | 'critical';

export interface StatusHistoryEntry {
  status: string;
  timestamp: string;
  userId: string;
  userName: string;
  note?: string | null;
}

export interface AssistanceRequest {
  id: string;
  referenceNumber: string;
  crisisEventId: string;
  citizenId: string;
  citizenName: string;
  category: RequestCategory;
  priority: RequestPriority;
  urgencyScore: number;
  status: RequestStatus;
  title: string;
  description: string;
  location: Geo;
  evidence: { id: string; type: string; url: string; description?: string | null; uploadedAt: string }[];
  householdSize?: number | null;
  specialNeeds?: string[] | null;
  statusHistory: StatusHistoryEntry[];
  assignedTo?: string | null;
  assignedTeam?: string | null;
  createdAt: string;
  updatedAt: string;
  resolvedAt?: string | null;
  aiStatus?: 'analysing' | 'ready' | 'fallback' | 'failed';
}

export interface CreateRequestInput {
  category: RequestCategory;
  priority: RequestPriority;
  title?: string;
  description: string;
  location: Geo;
  householdSize?: number;
  specialNeeds?: string[];
  crisisEventId?: string;
}

/** Normalises status strings (also accepts "under_review" style). */
export function normaliseStatus(s: string): RequestStatus {
  return s.replace(/_/g, '').toLowerCase() as RequestStatus;
}
const norm = (r: AssistanceRequest): AssistanceRequest => ({
  ...r,
  status: normaliseStatus(r.status),
  statusHistory: (r.statusHistory ?? []).map((h) => ({ ...h, status: normaliseStatus(h.status) })),
});

export const getMyRequests = async () => (await apiFetch<AssistanceRequest[]>('/requests/mine')).map(norm);
export const getRequest = async (id: string) => norm(await apiFetch<AssistanceRequest>(`/requests/${id}`));
export const trackRequest = async (ref: string) =>
  norm(await apiFetch<AssistanceRequest>(`/requests/track/${encodeURIComponent(ref.trim())}`));

/** POST /requests – the Idempotency-Key makes retries of the same submission safe. */
export const createRequest = async (input: CreateRequestInput, idempotencyKey: string) =>
  norm(
    await apiFetch<AssistanceRequest>('/requests', {
      method: 'POST',
      body: input,
      headers: { 'Idempotency-Key': idempotencyKey },
    }),
  );

/** Citizens may close (cancel) their own request only while it is still "submitted". */
export const cancelRequest = async (id: string, note?: string) =>
  norm(await apiFetch<AssistanceRequest>(`/requests/${id}/close`, { method: 'POST', body: { note } }));

export const submitFeedback = (id: string, rating: number, comment?: string) =>
  apiFetch<{ message: string }>(`/requests/${id}/feedback`, { method: 'POST', body: { rating, comment } });

/* ─── Volunteering (any signed-in user may register) ────────────────────── */

export type VolunteerStatus = 'available' | 'on_task' | 'unavailable';
export type VerificationStatus = 'pending' | 'verified' | 'rejected';
export type TaskStatus = 'assigned' | 'accepted' | 'in_progress' | 'completed' | 'cancelled';

export interface Availability {
  dayOfWeek: number; // 0 = Sunday
  startTime: string; // "HH:mm"
  endTime: string;
}

export interface VolunteerProfile {
  id: string;
  userId: string;
  name: string;
  email: string;
  phone: string;
  location: Geo;
  skills: string[];
  availability: Availability[];
  status: VolunteerStatus;
  verificationStatus: VerificationStatus;
  currentTaskId?: string | null;
  completedTasks: number;
  rating: number;
  crisisEventId?: string | null;
  maxTravelKm: number;
  languages: string[];
}

export interface VolunteerTask {
  id: string;
  volunteerId?: string | null;
  volunteerName: string;
  requestId?: string | null;
  title: string;
  description: string;
  location: Geo;
  status: TaskStatus;
  assignedAt: string;
  acceptedAt?: string | null;
  completedAt?: string | null;
  requiredSkill?: string | null;
  volunteersNeeded: number;
  startsAtUtc: string;
  endsAtUtc: string;
  crisisEventId: string;
}

export interface RegisterVolunteerInput {
  phone: string;
  skills: { name: string; level?: number }[];
  availability: Availability[];
  location: Geo;
  languages?: string[];
  maxTravelKm?: number;
}

/** Returns null when the user hasn't registered as a volunteer (API answers 404). */
export async function getMyVolunteerProfile(): Promise<VolunteerProfile | null> {
  try {
    return await apiFetch<VolunteerProfile>('/volunteers/me');
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) return null;
    throw e;
  }
}

export const registerVolunteer = (input: RegisterVolunteerInput) =>
  apiFetch<VolunteerProfile>('/volunteers/register', { method: 'POST', body: input });

/** Tasks offered to / accepted by the current volunteer. Empty when not registered. */
export async function getMyTasks(): Promise<VolunteerTask[]> {
  try {
    return await apiFetch<VolunteerTask[]>('/volunteers/tasks/mine');
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) return [];
    throw e;
  }
}

export const updateTaskStatus = (taskId: string, status: TaskStatus, hoursWorked?: number) =>
  apiFetch<VolunteerTask>(`/volunteers/tasks/${taskId}/status`, {
    method: 'PUT',
    body: { status, hoursWorked },
  });

/* ─── Volunteer Workplace (signed-in volunteer) ─────────────────────────── */

/** Why the volunteer can't go online / accept right now (null = no restriction). */
export type VolunteerRestriction = 'offline' | 'pending_verification' | 'rejected' | null;
export type AssignmentStatus = 'offered' | 'accepted' | 'declined' | 'completed' | 'no_show';

/** GET/PUT /volunteers/me/status – "Go Online / Go Offline". */
export interface VolunteerOnlineStatus {
  volunteerId: string;
  online: boolean;
  status: VolunteerStatus;
  verificationStatus: VerificationStatus;
  canGoOnline: boolean;
  restriction: VolunteerRestriction;
  activeAssignments: number;
  pendingInvitations: number;
}

export interface VolunteerOpportunity {
  taskId: string;
  title: string;
  description: string;
  location: Geo;
  status: TaskStatus;
  requiredSkill?: string | null;
  skillMatch: boolean;
  volunteersNeeded: number;
  spotsRemaining: number;
  startsAtUtc: string;
  endsAtUtc: string;
  crisisEventId: string;
  crisisName?: string | null;
  distanceKm?: number | null;
  withinTravelRange: boolean;
  postedAtUtc: string;
}

export interface VolunteerOpportunities {
  canAccept: boolean;
  restriction: VolunteerRestriction;
  items: VolunteerOpportunity[];
}

/** One of my assignments: offered = invitation, accepted = active, completed = contribution. */
export interface MyAssignment {
  id: string;
  status: AssignmentStatus;
  offeredAtUtc: string;
  respondedAtUtc?: string | null;
  completedAtUtc?: string | null;
  hoursWorked?: number | null;
  taskId: string;
  title: string;
  description: string;
  location: Geo;
  taskStatus: TaskStatus;
  requiredSkill?: string | null;
  startsAtUtc: string;
  endsAtUtc: string;
  crisisEventId: string;
  crisisName?: string | null;
  requestId?: string | null;
}

/** Returns null when the user hasn't registered as a volunteer (404). */
export async function getMyVolunteerStatus(): Promise<VolunteerOnlineStatus | null> {
  try {
    return await apiFetch<VolunteerOnlineStatus>('/volunteers/me/status');
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) return null;
    throw e;
  }
}

/** Going offline never cancels accepted assignments (enforced by the API). */
export const setMyVolunteerStatus = (online: boolean) =>
  apiFetch<VolunteerOnlineStatus>('/volunteers/me/status', { method: 'PUT', body: { online } });

export const getOpportunities = () => apiFetch<VolunteerOpportunities>('/volunteers/opportunities');

export const acceptOpportunity = (taskId: string) =>
  apiFetch<MyAssignment>(`/volunteers/opportunities/${taskId}/accept`, { method: 'POST' });

export const declineOpportunity = (taskId: string) =>
  apiFetch<void>(`/volunteers/opportunities/${taskId}/decline`, { method: 'POST' });

export const getMyAssignments = () => apiFetch<MyAssignment[]>('/volunteers/assignments/mine');

/** Invitations (offered assignments) – existing endpoints. */
export const acceptInvitation = (assignmentId: string) =>
  apiFetch<unknown>(`/volunteers/assignments/${assignmentId}/accept`, { method: 'POST' });
export const declineInvitation = (assignmentId: string) =>
  apiFetch<unknown>(`/volunteers/assignments/${assignmentId}/decline`, { method: 'POST' });
export const completeAssignment = (assignmentId: string, hoursWorked: number) =>
  apiFetch<unknown>(`/volunteers/assignments/${assignmentId}/complete`, { method: 'POST', body: { hoursWorked } });

export const updateVolunteerSkills = (volunteerId: string, skills: { name: string; level?: number }[]) =>
  apiFetch<VolunteerProfile>(`/volunteers/${volunteerId}/skills`, { method: 'PUT', body: { skills } });

export const updateVolunteerAvailability = (volunteerId: string, availability: Availability[]) =>
  apiFetch<VolunteerProfile>(`/volunteers/${volunteerId}/availability`, { method: 'PUT', body: { availability } });

/* ─── Shelters (public) ─────────────────────────────────────────────────── */

export type ShelterStatus = 'open' | 'full' | 'closed' | 'planned';

export interface Shelter {
  id: string;
  name: string;
  location: Geo;
  totalCapacity: number;
  currentOccupancy: number;
  availableCapacity: number;
  status: ShelterStatus;
  facilities: string[];
  accessibilityFeatures: string[];
  services: string[];
  contactPerson: string;
  contactPhone: string;
  isActive: boolean;
  isAccessible: boolean;
}

export const getShelters = (params: { district?: string; search?: string } = {}) => {
  const q = new URLSearchParams();
  if (params.district) q.set('district', params.district);
  if (params.search) q.set('search', params.search);
  const qs = q.toString();
  return apiFetch<Shelter[]>(`/shelters${qs ? `?${qs}` : ''}`, { auth: false });
};

/* ─── Active Crises ──────────────────────────────────────────────────────── */

export interface ActiveCrisisSummary {
  id: string;
  name: string;
  type: string;
  severity: string;
  status: string;
  description?: string;
  location?: {
    lat?: number;
    lng?: number;
    district?: string;
    province?: string;
    address?: string;
  };
  operationalArea?: {
    type?: string;
    center?: { lat: number; lng: number };
    radiusKm?: number;
  };
  isActive: boolean;
}

/** Fetches active crisis events for smart matching and citizen selection. */
export async function getActiveCrises(): Promise<ActiveCrisisSummary[]> {
  try {
    const list = await apiFetch<ActiveCrisisSummary[]>('/crisis-events?active=true');
    return Array.isArray(list) ? list.filter((c) => c.isActive || (c.status ?? '').toLowerCase() === 'active') : [];
  } catch {
    return [];
  }
}

