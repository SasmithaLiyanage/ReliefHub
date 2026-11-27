// ============================================================
// Mirror of the backend authorization policies (backend/ReliefHub.Api/Security/Policies.cs
// and controller-level [Authorize] attributes). Used only to hide actions a role can't
// perform — the API still enforces every rule.
// ============================================================

import type { UserRole } from '@/types';

const EC: UserRole = 'emergency_coordinator';
const CM: UserRole = 'case_manager';
const RM: UserRole = 'resource_manager';
const SA: UserRole = 'shelter_admin';
const VC: UserRole = 'volunteer_coordinator';
const DO: UserRole = 'donor_officer';
const PO: UserRole = 'partner_officer';
const AD: UserRole = 'system_admin';

const POLICIES = {
  /** PUT /requests/{id}/status, assign, escalate, reject, duplicates */
  manageRequests: [CM, EC],
  /** POST /requests/{id}/merge, POST /analytics/sitrep, /crisis-events/{id}/declare, /announcements/{id}/publish */
  approveCritical: [EC],
  /** POST /ai/recommendations/{id}/decision, GET /ai/recommendations */
  reviewAi: [CM, EC],
  /** GET /ai/audit, /ai/stats is ReviewAi; analytics */
  viewAnalytics: [EC, RM, DO, AD],
  /** inventory/warehouses/resource-types/allocations/dispatch writes, GET /logistics/summary */
  manageLogistics: [RM, EC],
  /** shelter writes, allocations, check-in/out */
  manageShelters: [SA, EC],
  /** /volunteers list/tasks/verify/match/mobilize */
  manageVolunteers: [VC, EC],
  /** donation review/allocation, campaigns, expenditures */
  manageDonations: [DO],
  viewDonations: [DO, AD],
  /** organisation writes */
  managePartners: [EC, PO, AD],
  /** /partner-requests (controller restricted to these roles) */
  partnerRequests: [PO, EC],
  /** /communications list + templates, announcements CRUD */
  manageCommunications: [EC, AD],
  /** POST /communications/broadcast */
  sendBroadcast: [EC],
  /** /crisis-events create/update/close */
  manageCrises: [EC, AD],
  /** /users */
  manageUsers: [AD],
  /** /admin/audit, /admin/system-health */
  adminAccess: [AD, EC],
  /** any staff role */
  staff: [EC, CM, RM, SA, VC, DO, PO, AD],
} as const satisfies Record<string, readonly UserRole[]>;

export type OpsPolicy = keyof typeof POLICIES;

export function allows(role: UserRole | undefined | null, policy: OpsPolicy): boolean {
  return !!role && (POLICIES[policy] as readonly UserRole[]).includes(role);
}
