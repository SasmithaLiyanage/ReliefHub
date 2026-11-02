// ============================================================
// ReliefHub — Role & Permission Definitions
// ============================================================

import { UserRole } from '@/types';

export interface Permission {
  key: string;
  label: string;
  description: string;
}

export interface RoleConfig {
  role: UserRole;
  label: string;
  description: string;
  permissions: string[];
  navItems: string[];
  color: string;
}

// All permissions in the system
export const PERMISSIONS = {
  // Dashboard
  VIEW_COMMAND_CENTER: 'view_command_center',
  VIEW_ANALYTICS: 'view_analytics',

  // Requests
  SUBMIT_REQUEST: 'submit_request',
  VIEW_OWN_REQUESTS: 'view_own_requests',
  VIEW_ALL_REQUESTS: 'view_all_requests',
  MANAGE_REQUESTS: 'manage_requests',
  CLASSIFY_REQUESTS: 'classify_requests',
  ESCALATE_REQUESTS: 'escalate_requests',
  MERGE_REQUESTS: 'merge_requests',

  // AI
  VIEW_AI_RECOMMENDATIONS: 'view_ai_recommendations',
  APPROVE_AI: 'approve_ai',
  MODIFY_AI: 'modify_ai',
  REJECT_AI: 'reject_ai',
  VIEW_AI_AUDIT: 'view_ai_audit',

  // Resources
  VIEW_RESOURCES: 'view_resources',
  MANAGE_RESOURCES: 'manage_resources',
  ALLOCATE_RESOURCES: 'allocate_resources',
  DISPATCH_RESOURCES: 'dispatch_resources',

  // Shelters
  VIEW_SHELTERS: 'view_shelters',
  MANAGE_SHELTERS: 'manage_shelters',
  ALLOCATE_SHELTER: 'allocate_shelter',

  // Volunteers
  VIEW_VOLUNTEERS: 'view_volunteers',
  MANAGE_VOLUNTEERS: 'manage_volunteers',
  ASSIGN_TASKS: 'assign_tasks',

  // Donors
  VIEW_DONATIONS: 'view_donations',
  MANAGE_DONATIONS: 'manage_donations',
  VIEW_CAMPAIGNS: 'view_campaigns',
  MANAGE_CAMPAIGNS: 'manage_campaigns',

  // Communications
  VIEW_COMMUNICATIONS: 'view_communications',
  SEND_COMMUNICATIONS: 'send_communications',

  // Partners
  VIEW_PARTNERS: 'view_partners',
  MANAGE_PARTNERS: 'manage_partners',

  // Admin
  MANAGE_USERS: 'manage_users',
  MANAGE_ROLES: 'manage_roles',
  MANAGE_SYSTEM: 'manage_system',
  MANAGE_CRISIS_EVENTS: 'manage_crisis_events',
} as const;

// Navigation item identifiers
export const NAV_ITEMS = {
  DASHBOARD: 'dashboard',
  CITIZEN_PORTAL: 'citizen_portal',
  CASES: 'cases',
  RESOURCES: 'resources',
  SHELTERS: 'shelters',
  VOLUNTEERS: 'volunteers',
  DONORS: 'donors',
  COMMUNICATIONS: 'communications',
  PARTNERS: 'partners',
  AI_GOVERNANCE: 'ai_governance',
  ANALYTICS: 'analytics',
  ADMIN: 'admin',
} as const;

export const ROLE_CONFIGS: Record<UserRole, RoleConfig> = {
  citizen: {
    role: 'citizen',
    label: 'Citizen',
    description: 'Community member who can request aid and track their requests',
    color: '#2E9E83',
    permissions: [
      PERMISSIONS.SUBMIT_REQUEST,
      PERMISSIONS.VIEW_OWN_REQUESTS,
      PERMISSIONS.VIEW_SHELTERS,
    ],
    navItems: [NAV_ITEMS.CITIZEN_PORTAL],
  },
  emergency_coordinator: {
    role: 'emergency_coordinator',
    label: 'Emergency Coordinator',
    description: 'Oversees all crisis operations from the command center',
    color: '#E52020',
    permissions: [
      PERMISSIONS.VIEW_COMMAND_CENTER,
      PERMISSIONS.VIEW_ALL_REQUESTS,
      PERMISSIONS.MANAGE_REQUESTS,
      PERMISSIONS.CLASSIFY_REQUESTS,
      PERMISSIONS.ESCALATE_REQUESTS,
      PERMISSIONS.MERGE_REQUESTS,
      PERMISSIONS.VIEW_AI_RECOMMENDATIONS,
      PERMISSIONS.APPROVE_AI,
      PERMISSIONS.MODIFY_AI,
      PERMISSIONS.REJECT_AI,
      PERMISSIONS.VIEW_AI_AUDIT,
      PERMISSIONS.VIEW_RESOURCES,
      PERMISSIONS.ALLOCATE_RESOURCES,
      PERMISSIONS.VIEW_SHELTERS,
      PERMISSIONS.VIEW_VOLUNTEERS,
      PERMISSIONS.VIEW_ANALYTICS,
      PERMISSIONS.VIEW_COMMUNICATIONS,
      PERMISSIONS.SEND_COMMUNICATIONS,
      PERMISSIONS.VIEW_PARTNERS,
    ],
    navItems: [
      NAV_ITEMS.DASHBOARD,
      NAV_ITEMS.CASES,
      NAV_ITEMS.RESOURCES,
      NAV_ITEMS.SHELTERS,
      NAV_ITEMS.VOLUNTEERS,
      NAV_ITEMS.COMMUNICATIONS,
      NAV_ITEMS.PARTNERS,
      NAV_ITEMS.AI_GOVERNANCE,
      NAV_ITEMS.ANALYTICS,
    ],
  },
  case_manager: {
    role: 'case_manager',
    label: 'Case Manager',
    description: 'Reviews and manages individual assistance cases',
    color: '#E2620E',
    permissions: [
      PERMISSIONS.VIEW_COMMAND_CENTER,
      PERMISSIONS.VIEW_ALL_REQUESTS,
      PERMISSIONS.MANAGE_REQUESTS,
      PERMISSIONS.CLASSIFY_REQUESTS,
      PERMISSIONS.ESCALATE_REQUESTS,
      PERMISSIONS.MERGE_REQUESTS,
      PERMISSIONS.VIEW_AI_RECOMMENDATIONS,
      PERMISSIONS.APPROVE_AI,
      PERMISSIONS.MODIFY_AI,
      PERMISSIONS.REJECT_AI,
      PERMISSIONS.VIEW_SHELTERS,
      PERMISSIONS.VIEW_RESOURCES,
    ],
    navItems: [
      NAV_ITEMS.DASHBOARD,
      NAV_ITEMS.CASES,
      NAV_ITEMS.SHELTERS,
      NAV_ITEMS.RESOURCES,
    ],
  },
  resource_manager: {
    role: 'resource_manager',
    label: 'Resource & Logistics Manager',
    description: 'Manages inventory, allocations, and logistics',
    color: '#F5A524',
    permissions: [
      PERMISSIONS.VIEW_COMMAND_CENTER,
      PERMISSIONS.VIEW_ALL_REQUESTS,
      PERMISSIONS.VIEW_RESOURCES,
      PERMISSIONS.MANAGE_RESOURCES,
      PERMISSIONS.ALLOCATE_RESOURCES,
      PERMISSIONS.DISPATCH_RESOURCES,
      PERMISSIONS.VIEW_SHELTERS,
      PERMISSIONS.VIEW_ANALYTICS,
    ],
    navItems: [
      NAV_ITEMS.DASHBOARD,
      NAV_ITEMS.RESOURCES,
      NAV_ITEMS.SHELTERS,
      NAV_ITEMS.ANALYTICS,
    ],
  },
  shelter_admin: {
    role: 'shelter_admin',
    label: 'Shelter Admin',
    description: 'Manages shelter operations and resident allocation',
    color: '#6366F1',
    permissions: [
      PERMISSIONS.VIEW_SHELTERS,
      PERMISSIONS.MANAGE_SHELTERS,
      PERMISSIONS.ALLOCATE_SHELTER,
      PERMISSIONS.VIEW_ALL_REQUESTS,
      PERMISSIONS.VIEW_RESOURCES,
    ],
    navItems: [
      NAV_ITEMS.DASHBOARD,
      NAV_ITEMS.SHELTERS,
      NAV_ITEMS.RESOURCES,
    ],
  },
  volunteer_coordinator: {
    role: 'volunteer_coordinator',
    label: 'Volunteer Coordinator',
    description: 'Coordinates volunteer assignments and schedules',
    color: '#8B5CF6',
    permissions: [
      PERMISSIONS.VIEW_COMMAND_CENTER,
      PERMISSIONS.VIEW_ALL_REQUESTS,
      PERMISSIONS.VIEW_VOLUNTEERS,
      PERMISSIONS.MANAGE_VOLUNTEERS,
      PERMISSIONS.ASSIGN_TASKS,
      PERMISSIONS.VIEW_SHELTERS,
    ],
    navItems: [
      NAV_ITEMS.DASHBOARD,
      NAV_ITEMS.VOLUNTEERS,
      NAV_ITEMS.CASES,
      NAV_ITEMS.SHELTERS,
    ],
  },
  donor_officer: {
    role: 'donor_officer',
    label: 'Donor/Funding Officer',
    description: 'Manages donations, campaigns, and funding transparency',
    color: '#059669',
    permissions: [
      PERMISSIONS.VIEW_DONATIONS,
      PERMISSIONS.MANAGE_DONATIONS,
      PERMISSIONS.VIEW_CAMPAIGNS,
      PERMISSIONS.MANAGE_CAMPAIGNS,
      PERMISSIONS.VIEW_ANALYTICS,
    ],
    navItems: [
      NAV_ITEMS.DONORS,
      NAV_ITEMS.ANALYTICS,
    ],
  },
  partner_officer: {
    role: 'partner_officer',
    label: 'Partner Organisation Officer',
    description: 'Coordinates with partner organisations',
    color: '#0EA5E9',
    permissions: [
      PERMISSIONS.VIEW_COMMAND_CENTER,
      PERMISSIONS.VIEW_ALL_REQUESTS,
      PERMISSIONS.VIEW_PARTNERS,
      PERMISSIONS.MANAGE_PARTNERS,
      PERMISSIONS.VIEW_RESOURCES,
      PERMISSIONS.VIEW_SHELTERS,
    ],
    navItems: [
      NAV_ITEMS.DASHBOARD,
      NAV_ITEMS.PARTNERS,
      NAV_ITEMS.RESOURCES,
      NAV_ITEMS.SHELTERS,
    ],
  },
  system_admin: {
    role: 'system_admin',
    label: 'System Admin',
    description: 'Full system administration and configuration access',
    color: '#DC2626',
    permissions: Object.values(PERMISSIONS),
    navItems: Object.values(NAV_ITEMS),
  },
};

export function hasPermission(role: UserRole, permission: string): boolean {
  return ROLE_CONFIGS[role].permissions.includes(permission);
}

export function hasNavAccess(role: UserRole, navItem: string): boolean {
  return ROLE_CONFIGS[role].navItems.includes(navItem);
}

export function getRoleLabel(role: UserRole): string {
  return ROLE_CONFIGS[role].label;
}
