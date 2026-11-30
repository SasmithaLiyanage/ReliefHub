// ============================================================
// ReliefHub — Core Domain Types
// Mirror of the ASP.NET Web API entities
// ============================================================

// ─── Enums ──────────────────────────────────────────────────

export type Priority = 'critical' | 'high' | 'medium' | 'low';
export type AiStatus = 'analysing' | 'ready' | 'fallback' | 'failed';
export type RequestStatus =
  | 'submitted'
  | 'under_review'
  | 'verified'
  | 'approved'
  | 'allocated'
  | 'dispatched'
  | 'delivered'
  | 'closed'
  | 'rejected'
  | 'escalated';

export type RequestCategory =
  | 'food'
  | 'water'
  | 'shelter'
  | 'medical'
  | 'clothing'
  | 'sanitation'
  | 'education'
  | 'psychosocial'
  | 'transport'
  | 'other';

export type CrisisType = 'flood' | 'landslide' | 'earthquake' | 'cyclone' | 'drought' | 'other';

export type UserRole =
  | 'citizen'
  | 'emergency_coordinator'
  | 'case_manager'
  | 'resource_manager'
  | 'shelter_admin'
  | 'volunteer_coordinator'
  | 'donor_officer'
  | 'partner_officer'
  | 'system_admin';

export type HumanDecisionAction = 'approve' | 'modify' | 'reject' | 'defer';

export type ResourceType = 'food' | 'water' | 'medicine' | 'blankets' | 'tents' | 'clothing' | 'tools' | 'fuel' | 'other';

export type AllocationStatus = 'requested' | 'allocated' | 'dispatched' | 'delivered';

export type DonationType = 'monetary' | 'material';

export type VolunteerStatus = 'available' | 'on_task' | 'unavailable';

export type VerificationStatus = 'pending' | 'verified' | 'rejected';

export type ServiceStatus = 'operational' | 'degraded' | 'down';

export type NotificationType = 'info' | 'warning' | 'critical' | 'success';

// ─── Geo ────────────────────────────────────────────────────

export interface GeoLocation {
  lat: number;
  lng: number;
  address?: string;
  district?: string;
  province?: string;
}

// ─── Users ──────────────────────────────────────────────────

export interface User {
  id: string;
  email: string;
  name: string;
  fullName?: string;
  role: UserRole;
  avatar?: string;
  phone?: string;
  organisation?: string;
  organisationId?: string;
  isActive: boolean;
  createdAt: string;
}

// ─── Crisis Events ─────────────────────────────────────────

export interface CrisisEvent {
  id: string;
  name: string;
  type: CrisisType;
  description: string;
  location: GeoLocation;
  operationalArea: {
    type: 'polygon' | 'circle';
    coordinates?: GeoLocation[];
    center?: GeoLocation;
    radiusKm?: number;
  };
  startDate: string;
  endDate?: string;
  isActive: boolean;
  affectedPopulation: number;
  totalRequests: number;
  resolvedRequests: number;
}

// ─── Assistance Requests ────────────────────────────────────

export interface AssistanceRequest {
  id: string;
  referenceNumber?: string;
  crisisEventId: string;
  citizenId: string;
  citizenName: string;
  householdId?: string;
  category: RequestCategory;
  priority: Priority;
  urgencyScore: number; // 0-100
  status: RequestStatus;
  title: string;
  description: string;
  location: GeoLocation;
  evidence: Evidence[];
  householdSize?: number;
  specialNeeds?: string[];
  aiRecommendation?: AiRecommendation;
  humanDecision?: HumanDecision;
  duplicateFlags?: DuplicateFlag[];
  statusHistory: StatusHistoryEntry[];
  assignedTo?: string;
  assignedTeam?: string;
  createdAt: string;
  updatedAt: string;
  resolvedAt?: string;
  aiStatus?: AiStatus;
}

export interface Evidence {
  id: string;
  type: 'image' | 'video' | 'document';
  url: string;
  thumbnailUrl?: string;
  description?: string;
  uploadedAt: string;
}

export interface StatusHistoryEntry {
  status: RequestStatus;
  timestamp: string;
  userId: string;
  userName: string;
  note?: string;
}

// ─── AI Recommendations ─────────────────────────────────────

export interface AiRecommendation {
  id: string;
  requestId: string;
  recommendedPriority: Priority;
  urgencyScore: number;
  confidence: number; // 0-100
  rationale: string[];
  suggestedResources: ResourceMatch[];
  suggestedShelter?: ShelterMatch;
  suggestedVolunteer?: VolunteerMatch;
  alternativeAllocations?: AlternativeAllocation[];
  createdAt: string;
  modelVersion: string;
  status?: string;
  isFallbackRule?: boolean;
}

export interface ResourceMatch {
  resourceId: string;
  resourceName: string;
  depotId: string;
  depotName: string;
  quantity: number;
  distance: number; // km
  estimatedDeliveryMins: number;
  constraints: ConstraintBreakdown;
}

export interface ShelterMatch {
  shelterId: string;
  shelterName: string;
  distance: number;
  suitabilityScore: number;
  availableCapacity: number;
  constraints: ConstraintBreakdown;
}

export interface VolunteerMatch {
  volunteerId: string;
  volunteerName: string;
  distance: number;
  skillMatch: number;
  constraints: ConstraintBreakdown;
}

export interface ConstraintBreakdown {
  distance: { value: number; met: boolean; label: string };
  stock?: { value: number; met: boolean; label: string };
  accessibility?: { value: boolean; met: boolean; label: string };
  capacity?: { value: number; met: boolean; label: string };
}

export interface AlternativeAllocation {
  description: string;
  resources: ResourceMatch[];
  tradeoffs: string[];
}

// ─── Human Decisions ────────────────────────────────────────

export interface HumanDecision {
  id: string;
  requestId: string;
  aiRecommendationId: string;
  action: HumanDecisionAction;
  userId: string;
  userName: string;
  userRole: UserRole;
  originalPriority: Priority;
  finalPriority: Priority;
  originalUrgencyScore: number;
  finalUrgencyScore: number;
  reason?: string;
  timestamp: string;
}

// ─── Duplicate Detection ────────────────────────────────────

export interface DuplicateFlag {
  id: string;
  requestId: string;
  duplicateRequestId: string;
  similarity: number; // 0-100
  matchedFields: string[];
  status: 'pending' | 'merged' | 'kept_separate';
  resolvedBy?: string;
  resolvedAt?: string;
}

// ─── Shelters ───────────────────────────────────────────────

export interface Shelter {
  id: string;
  name: string;
  location: GeoLocation;
  totalCapacity: number;
  currentOccupancy: number;
  facilities: string[];
  accessibilityFeatures: string[];
  services: string[];
  contactPerson: string;
  contactPhone: string;
  isActive: boolean;
  crisisEventId: string;
}

// ─── Resources & Inventory ──────────────────────────────────

export interface Resource {
  id: string;
  name: string;
  type: ResourceType;
  depotId: string;
  depotName: string;
  depotLocation: GeoLocation;
  totalQuantity: number;
  allocatedQuantity: number;
  availableQuantity: number;
  reorderLevel: number;
  unit: string;
  lastRestocked: string;
  crisisEventId: string;
}

export interface ResourceAllocation {
  id: string;
  resourceId: string;
  resourceName: string;
  requestId: string;
  quantity: number;
  status: AllocationStatus;
  allocatedBy: string;
  allocatedAt: string;
  dispatchedAt?: string;
  deliveredAt?: string;
  notes?: string;
}

export interface ResourceDepot {
  id: string;
  name: string;
  location: GeoLocation;
  crisisEventId: string;
  totalItems: number;
}

// ─── Volunteers ─────────────────────────────────────────────

export interface Volunteer {
  id: string;
  name: string;
  email: string;
  phone: string;
  location: GeoLocation;
  skills: string[];
  availability: VolunteerAvailability[];
  status: VolunteerStatus;
  verificationStatus: VerificationStatus;
  currentTaskId?: string;
  completedTasks: number;
  rating: number;
  crisisEventId: string;
}

export interface VolunteerAvailability {
  dayOfWeek: number;
  startTime: string;
  endTime: string;
}

export interface VolunteerTask {
  id: string;
  volunteerId: string;
  volunteerName: string;
  requestId?: string;
  title: string;
  description: string;
  location: GeoLocation;
  status: 'assigned' | 'accepted' | 'in_progress' | 'completed' | 'cancelled';
  assignedAt: string;
  acceptedAt?: string;
  completedAt?: string;
}

// ─── Donations ──────────────────────────────────────────────

export interface Donation {
  id: string;
  donorId: string;
  donorName: string;
  type: DonationType;
  amount?: number;
  currency?: string;
  items?: { name: string; quantity: number; unit: string }[];
  campaignId?: string;
  campaignName?: string;
  status: 'received' | 'allocated' | 'utilized';
  isSuspicious: boolean;
  suspiciousReason?: string;
  createdAt: string;
  crisisEventId: string;
}

export interface DonationCampaign {
  id: string;
  name: string;
  description: string;
  goalAmount: number;
  raisedAmount: number;
  donorCount: number;
  startDate: string;
  endDate?: string;
  isActive: boolean;
  crisisEventId: string;
}

// ─── Communications ─────────────────────────────────────────

export interface Communication {
  id: string;
  type: 'email' | 'sms' | 'push';
  subject: string;
  body: string;
  recipientCount: number;
  sentAt: string;
  status: 'draft' | 'sent' | 'failed' | 'retrying';
  deliveredCount: number;
  failedCount: number;
  isDuplicateSuppressed: boolean;
  templateId?: string;
  language: string;
  crisisEventId: string;
}

export interface CommunicationTemplate {
  id: string;
  name: string;
  type: 'email' | 'sms' | 'push';
  subject: string;
  body: string;
  language: string;
  variables: string[];
}

// ─── Partner Organisations ──────────────────────────────────

export interface Organisation {
  id: string;
  name: string;
  type: 'government' | 'ngo' | 'international' | 'private';
  contactPerson: string;
  contactEmail: string;
  contactPhone: string;
  location: GeoLocation;
  isActive: boolean;
  memberCount: number;
}

export interface PartnerRequest {
  id: string;
  fromOrganisationId: string;
  fromOrganisationName: string;
  toOrganisationId: string;
  toOrganisationName: string;
  type: 'resource_request' | 'personnel_request' | 'coordination';
  description: string;
  status: 'pending' | 'accepted' | 'declined';
  createdAt: string;
  respondedAt?: string;
}

// ─── Audit & Governance ─────────────────────────────────────

export interface AuditEvent {
  id: string;
  userId: string;
  userName: string;
  userRole: UserRole;
  action: string;
  entityType: string;
  entityId: string;
  details: string;
  timestamp: string;
  ipAddress?: string;
  aiRelated: boolean;
  originalValue?: string;
  newValue?: string;
}

// ─── Notifications ──────────────────────────────────────────

export interface AppNotification {
  id: string;
  type: NotificationType;
  title: string;
  message: string;
  read: boolean;
  actionUrl?: string;
  createdAt: string;
}

// ─── System Health ──────────────────────────────────────────

export interface SystemService {
  id: string;
  name: string;
  status: ServiceStatus;
  lastChecked: string;
  responseTimeMs?: number;
  fallbackMessage?: string;
}

// ─── Analytics ──────────────────────────────────────────────

export interface KpiData {
  openCases: number;
  overdueCases: number;
  escalatedCases: number;
  criticalCases: number;
  avgResponseTimeHrs: number;
  resourceUtilisation: number;
  shelterOccupancyRate: number;
  aiOverrideRate: number;
  resolvedToday: number;
  newToday: number;
}

export interface DemandForecast {
  date: string;
  predicted: number;
  actual?: number;
  lowerBound: number;
  upperBound: number;
}

// ─── Household ──────────────────────────────────────────────

export interface Household {
  id: string;
  headOfHousehold: string;
  members: HouseholdMember[];
  address: GeoLocation;
  contactPhone: string;
  specialNeeds: string[];
  registeredAt: string;
}

export interface HouseholdMember {
  id: string;
  name: string;
  age: number;
  gender: 'male' | 'female' | 'other';
  relationship: string;
  specialNeeds?: string[];
}
