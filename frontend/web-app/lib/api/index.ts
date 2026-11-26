// ============================================================
// ReliefHub — Typed API Client Layer
// Currently returns mock data. Structured for ASP.NET Web API + JWT.
// ============================================================

import type {
  CrisisEvent, AssistanceRequest, Shelter, Resource, ResourceDepot,
  ResourceAllocation, Volunteer, VolunteerTask, Donation, DonationCampaign,
  Communication, CommunicationTemplate, Organisation, PartnerRequest,
  AuditEvent, AppNotification, SystemService, KpiData, DemandForecast,
  Household, User,
} from '@/types';

import * as mock from '@/lib/mock';

// ─── Config ────────────────────────────────────────────────

export const API_BASE = process.env.NEXT_PUBLIC_API_BASE_URL || 'http://localhost:5000/api';
const USE_MOCK = true; // Toggle to false when backend is ready

// ─── HTTP Client (for future ASP.NET integration) ──────────

async function apiRequest<T>(
  endpoint: string,
  options: RequestInit = {}
): Promise<T> {
  if (USE_MOCK) {
    throw new Error('Should not reach real API in mock mode');
  }

  // Signed-in sessions keep the token in localStorage ("Remember me") or sessionStorage.
  const token =
    typeof window !== 'undefined'
      ? localStorage.getItem('auth_token') ?? sessionStorage.getItem('auth_token')
      : null;

  const response = await fetch(`${API_BASE}${endpoint}`, {
    ...options,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...options.headers,
    },
  });

  if (!response.ok) {
    const error = await response.json().catch(() => ({ message: response.statusText }));
    throw new Error(error.message || `API Error: ${response.status}`);
  }

  return response.json();
}

// ─── Simulated delay ────────────────────────────────────────

function delay(ms = 300): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

// ─── Crisis Events API ─────────────────────────────────────

export async function getCrisisEvents(): Promise<CrisisEvent[]> {
  await delay(200);
  return mock.crisisEvents;
}

export async function getCrisisEvent(id: string): Promise<CrisisEvent | undefined> {
  await delay(150);
  return mock.crisisEvents.find((c) => c.id === id);
}

// ─── Assistance Requests API ────────────────────────────────

export async function getAssistanceRequests(crisisEventId?: string): Promise<AssistanceRequest[]> {
  await delay(400);
  if (crisisEventId) {
    return mock.assistanceRequests.filter((r) => r.crisisEventId === crisisEventId);
  }
  return mock.assistanceRequests;
}

export async function getAssistanceRequest(id: string): Promise<AssistanceRequest | undefined> {
  await delay(200);
  return mock.assistanceRequests.find((r) => r.id === id);
}

export async function createAssistanceRequest(
  data: Partial<AssistanceRequest>
): Promise<AssistanceRequest> {
  await delay(500);
  // In production, POST to backend
  return { ...mock.assistanceRequests[0], ...data, id: `REQ-${Date.now()}` };
}

// ─── Shelters API ───────────────────────────────────────────

export async function getShelters(crisisEventId?: string): Promise<Shelter[]> {
  await delay(250);
  if (crisisEventId) {
    return mock.shelters.filter((s) => s.crisisEventId === crisisEventId);
  }
  return mock.shelters;
}

export async function getShelter(id: string): Promise<Shelter | undefined> {
  await delay(150);
  return mock.shelters.find((s) => s.id === id);
}

// ─── Resources API ──────────────────────────────────────────

export async function getResources(crisisEventId?: string): Promise<Resource[]> {
  await delay(250);
  if (crisisEventId) {
    return mock.resources.filter((r) => r.crisisEventId === crisisEventId);
  }
  return mock.resources;
}

export async function getResourceDepots(crisisEventId?: string): Promise<ResourceDepot[]> {
  await delay(200);
  if (crisisEventId) {
    return mock.resourceDepots.filter((d) => d.crisisEventId === crisisEventId);
  }
  return mock.resourceDepots;
}

export async function getResourceAllocations(): Promise<ResourceAllocation[]> {
  await delay(300);
  return mock.resourceAllocations;
}

// ─── Volunteers API ─────────────────────────────────────────

export async function getVolunteers(crisisEventId?: string): Promise<Volunteer[]> {
  await delay(250);
  if (crisisEventId) {
    return mock.volunteers.filter((v) => v.crisisEventId === crisisEventId);
  }
  return mock.volunteers;
}

export async function getVolunteerTasks(): Promise<VolunteerTask[]> {
  await delay(200);
  return mock.volunteerTasks;
}

// ─── Donations API ──────────────────────────────────────────

export async function getDonations(crisisEventId?: string): Promise<Donation[]> {
  await delay(250);
  if (crisisEventId) {
    return mock.donations.filter((d) => d.crisisEventId === crisisEventId);
  }
  return mock.donations;
}

export async function getDonationCampaigns(crisisEventId?: string): Promise<DonationCampaign[]> {
  await delay(200);
  if (crisisEventId) {
    return mock.donationCampaigns.filter((c) => c.crisisEventId === crisisEventId);
  }
  return mock.donationCampaigns;
}

// ─── Communications API ─────────────────────────────────────

export async function getCommunications(crisisEventId?: string): Promise<Communication[]> {
  await delay(250);
  if (crisisEventId) {
    return mock.communications.filter((c) => c.crisisEventId === crisisEventId);
  }
  return mock.communications;
}

export async function getCommunicationTemplates(): Promise<CommunicationTemplate[]> {
  await delay(150);
  return mock.communicationTemplates;
}

// ─── Organisations API ──────────────────────────────────────

export async function getOrganisations(): Promise<Organisation[]> {
  await delay(200);
  return mock.organisations;
}

export async function getPartnerRequests(): Promise<PartnerRequest[]> {
  await delay(200);
  return mock.partnerRequests;
}

// ─── Audit API ──────────────────────────────────────────────

export async function getAuditEvents(): Promise<AuditEvent[]> {
  await delay(300);
  return mock.auditEvents;
}

// ─── Notifications API ──────────────────────────────────────

export async function getNotifications(): Promise<AppNotification[]> {
  await delay(150);
  return mock.notifications;
}

// ─── System API ─────────────────────────────────────────────

export async function getSystemServices(): Promise<SystemService[]> {
  await delay(200);
  return mock.systemServices;
}

// ─── Analytics API ──────────────────────────────────────────

export async function getKpiData(): Promise<KpiData> {
  await delay(250);
  return mock.kpiData;
}

export async function getDemandForecast(): Promise<DemandForecast[]> {
  await delay(300);
  return mock.demandForecast;
}

// ─── Households API ─────────────────────────────────────────

export async function getHouseholds(): Promise<Household[]> {
  await delay(200);
  return mock.households;
}

// ─── Users API ──────────────────────────────────────────────

export async function getUsers(): Promise<User[]> {
  await delay(250);
  return mock.users;
}
