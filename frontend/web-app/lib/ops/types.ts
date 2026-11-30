// ============================================================
// ReliefHub — Staff operations types
// Mirror the ASP.NET Core DTOs exactly (camelCase properties, enums as snake_case strings
// via JsonStringEnumConverter(SnakeCaseLower)). Source: backend/ReliefHub.Application/DTOs/**.
// ============================================================

export type Guid = string;

export interface Geo {
  lat: number;
  lng: number;
  address?: string | null;
  district?: string | null;
  province?: string | null;
}

export interface Paged<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages?: number;
}

/* ─── Enums (snake_case lower) ─────────────────────────────────────────── */

export type Priority = 'critical' | 'high' | 'medium' | 'low';
export type AiStatus = 'analysing' | 'ready' | 'fallback' | 'failed';
/** Request statuses are emitted with ToLowerInvariant() (no underscores), e.g. `underreview`. */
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
export type AllocationStatus = 'requested' | 'allocated' | 'dispatched' | 'delivered';
export type DispatchStatus = 'scheduled' | 'in_transit' | 'delivered' | 'failed';
export type ResourceCategory = 'food' | 'water' | 'medicine' | 'blankets' | 'tents' | 'clothing' | 'tools' | 'fuel' | 'other';
export type ShelterStatus = 'open' | 'full' | 'closed' | 'planned';
export type ShelterAllocationStatus = 'reserved' | 'checked_in' | 'checked_out' | 'cancelled';
export type FacilityType =
  | 'medical'
  | 'water'
  | 'food'
  | 'sanitation'
  | 'power'
  | 'wheelchair'
  | 'childcare'
  | 'isolation'
  | 'other';
export type VolunteerStatus = 'available' | 'on_task' | 'unavailable';
export type VerificationStatus = 'pending' | 'verified' | 'rejected';
export type VolunteerTaskStatus = 'assigned' | 'accepted' | 'in_progress' | 'completed' | 'cancelled';
export type AssignmentStatus = 'offered' | 'accepted' | 'declined' | 'completed' | 'no_show';
export type DonationType = 'monetary' | 'material';
export type DonationStatus = 'received' | 'allocated' | 'utilized';
export type CampaignStatus = 'draft' | 'active' | 'completed' | 'cancelled';
export type CommunicationType = 'email' | 'sms' | 'push';
export type CommunicationStatus = 'draft' | 'sent' | 'failed' | 'retrying';
export type Severity = 'low' | 'medium' | 'high' | 'critical';
export type CrisisType = 'flood' | 'landslide' | 'earthquake' | 'cyclone' | 'drought' | 'other';
export type CrisisStatus = 'planned' | 'active' | 'contained' | 'closed';
export type OrganisationType = 'government' | 'ngo' | 'international' | 'private';
export type PartnerRequestType = 'resource_request' | 'personnel_request' | 'coordination';
export type PartnerRequestStatus = 'pending' | 'accepted' | 'declined';
export type RecommendationStatus = 'pending' | 'approved' | 'modified' | 'rejected' | 'deferred';
export type NotificationType = 'info' | 'warning' | 'critical' | 'success';
/** Backend `UserRole` enum names (PascalCase) — used by /api/users. */
export type ApiUserRole =
  | 'Citizen'
  | 'EmergencyCoordinator'
  | 'CaseManager'
  | 'ResourceManager'
  | 'ShelterAdmin'
  | 'VolunteerCoordinator'
  | 'DonorOfficer'
  | 'PartnerOfficer'
  | 'SystemAdmin';

/* ─── Requests & AI ─────────────────────────────────────────────────────── */

export interface ResourceMatch {
  resourceId: string;
  resourceName: string;
  depotId: string;
  depotName: string;
  quantity: number;
  distance: number;
  estimatedDeliveryMins: number;
}

export interface AiRecommendation {
  id: Guid;
  requestId: Guid;
  recommendedPriority: string;
  urgencyScore: number;
  confidence: number;
  rationale: string[];
  suggestedResources: ResourceMatch[];
  suggestedShelter?: {
    shelterId: string;
    shelterName: string;
    distance: number;
    suitabilityScore: number;
    availableCapacity: number;
  } | null;
  suggestedVolunteer?: { volunteerId: string; volunteerName: string; distance: number; skillMatch: number } | null;
  alternativeAllocations?: { description: string; resources: ResourceMatch[]; tradeoffs: string[] }[] | null;
  createdAt: string;
  modelVersion: string;
  status: string;
  isFallbackRule: boolean;
}

export interface HumanDecision {
  id: Guid;
  requestId: Guid;
  aiRecommendationId: Guid;
  action: string;
  userId: Guid;
  userName: string;
  userRole: string;
  originalPriority: string;
  finalPriority: string;
  originalUrgencyScore: number;
  finalUrgencyScore: number;
  reason?: string | null;
  timestamp: string;
}

export interface DuplicateFlag {
  id: Guid;
  requestId: Guid;
  duplicateRequestId: Guid;
  similarity: number;
  matchedFields: string[];
  status: 'pending' | 'merged' | 'kept_separate';
  resolvedBy?: Guid | null;
  resolvedAt?: string | null;
}

export interface StatusHistoryEntry {
  status: string;
  timestamp: string;
  userId: Guid;
  userName: string;
  note?: string | null;
}

export interface Evidence {
  id: Guid;
  type: string;
  url: string;
  thumbnailUrl?: string | null;
  description?: string | null;
  uploadedAt: string;
}

export interface AssistanceRequest {
  id: Guid;
  referenceNumber: string;
  crisisEventId: Guid;
  citizenId: Guid;
  citizenName: string;
  householdId?: Guid | null;
  category: RequestCategory;
  priority: Priority;
  urgencyScore: number;
  status: RequestStatus;
  title: string;
  description: string;
  location: Geo;
  evidence: Evidence[];
  householdSize?: number | null;
  specialNeeds?: string[] | null;
  aiRecommendation?: AiRecommendation | null;
  humanDecision?: HumanDecision | null;
  duplicateFlags?: DuplicateFlag[] | null;
  statusHistory: StatusHistoryEntry[];
  assignedTo?: string | null;
  assignedTeam?: string | null;
  createdAt: string;
  updatedAt: string;
  resolvedAt?: string | null;
  duplicateOfRequestId?: Guid | null;
  isFlaggedSuspicious: boolean;
  suspiciousReason?: string | null;
  aiStatus?: AiStatus;
}

export interface AiAuditEvent {
  id: Guid;
  timestampUtc: string;
  actorUserId?: Guid | null;
  actorName?: string | null;
  actorRole?: string | null;
  isAiRelated: boolean;
  action: string;
  entityType: string;
  entityId?: string | null;
  details?: string | null;
  originalValue?: string | null;
  newValue?: string | null;
}

export interface AiStats {
  total: number;
  approved: number;
  modified: number;
  rejected: number;
  deferred: number;
  overrideRate: number;
  avgConfidence: number;
  fallbackCount: number;
}

export interface AiHealth {
  geminiEnabled: boolean;
  apiKeyPresent: boolean;
  model: string;
  lastSuccessUtc?: string | null;
  lastErrorUtc?: string | null;
  lastErrorMessage?: string | null;
  callsLastHour: number;
  fallbackCountLastHour: number;
  averageLatencyMs: number;
}

export type DecisionAction = 'approve' | 'modify' | 'reject' | 'defer';

/* ─── Crisis / organisations / users ───────────────────────────────────── */

export interface CrisisEvent {
  id: Guid;
  name: string;
  type: CrisisType;
  severity: Severity;
  status: CrisisStatus;
  description: string;
  location: Geo;
  operationalArea: { type: string; center?: Geo | null; radiusKm?: number | null };
  startDate: string;
  endDate?: string | null;
  isActive: boolean;
  affectedPopulation: number;
  totalRequests: number;
  resolvedRequests: number;
}

export interface Organisation {
  id: Guid;
  name: string;
  type: OrganisationType;
  contactPerson: string;
  contactEmail: string;
  contactPhone: string;
  location: Geo;
  isActive: boolean;
  memberCount: number;
  country?: string | null;
}

export interface UserAccount {
  id: Guid;
  email: string;
  fullName: string;
  role: ApiUserRole;
  isActive: boolean;
}

export interface AdminAuditEvent {
  id: Guid;
  userId?: Guid | null;
  userName: string;
  userRole: string;
  action: string;
  entityType: string;
  entityId?: string | null;
  details?: string | null;
  timestamp: string;
  ipAddress?: string | null;
  aiRelated: boolean;
  originalValue?: string | null;
  newValue?: string | null;
}

export interface SystemService {
  id: string;
  name: string;
  status: string;
  lastChecked: string;
  responseTimeMs?: number | null;
  fallbackMessage?: string | null;
  outboxBacklogCount?: number | null;
  recentFailures?: { messageId: Guid; type: string; attemptCount: number; lastError?: string | null; occurredAtUtc: string }[] | null;
}

/* ─── Logistics ─────────────────────────────────────────────────────────── */

export interface InventoryItem {
  id: Guid;
  resourceTypeId: Guid;
  resourceName: string;
  resourceCategory: string;
  unit: string;
  isPerishable: boolean;
  warehouseId: Guid;
  warehouseName: string;
  crisisEventId?: Guid | null;
  district?: string | null;
  province?: string | null;
  quantityTotal: number;
  quantityReserved: number;
  quantityAvailable: number;
  reorderLevel: number;
  isLowStock: boolean;
  lastRestockedUtc?: string | null;
  /** base64 concurrency token — send back unchanged on update/adjust. */
  rowVersion: string;
}

export interface Warehouse {
  id: Guid;
  name: string;
  organisationId: Guid;
  organisationName?: string | null;
  crisisEventId?: Guid | null;
  addressText: string;
  district?: string | null;
  province?: string | null;
  latitude: number;
  longitude: number;
  location: Geo;
  isActive: boolean;
  totalItems: number;
  totalStockQuantity: number;
}

export interface ResourceType {
  id: Guid;
  name: string;
  category: ResourceCategory;
  unit: string;
  isPerishable: boolean;
}

export interface ResourceAllocation {
  id: Guid;
  resourceId: Guid;
  resourceName: string;
  requestId: Guid;
  requestReferenceNumber?: string | null;
  quantity: number;
  status: AllocationStatus;
  allocatedBy: string;
  allocatedAt: string;
  dispatchedAt?: string | null;
  deliveredAt?: string | null;
  notes?: string | null;
  alternativeOfAllocationId?: Guid | null;
  aiRecommendationId?: Guid | null;
  priorityScoreAtAllocation?: number | null;
  recipientLabel?: string | null;
}

export interface ConstraintValue {
  value: number;
  met: boolean;
  label: string;
}

export interface RankedResourceMatch {
  resourceId: Guid;
  resourceName: string;
  depotId: Guid;
  depotName: string;
  availableQuantity: number;
  allocatedQuantity: number;
  distanceKm: number;
  estimatedDeliveryMins: number;
  totalScore: number;
  constraints: Record<string, ConstraintValue | null | undefined>;
  rationale: string;
  unit?: string | null;
}

export interface ShortageAlternative {
  alternativeType: string;
  description: string;
  alternativeInventoryItemId?: Guid | null;
  alternativeWarehouseId?: Guid | null;
  partnerOrganisationId?: Guid | null;
  availableQuantity: number;
  tradeoffs: string[];
}

export interface AllocationProposal {
  requestId: Guid;
  requestReferenceNumber: string;
  aiRecommendationId?: Guid | null;
  hasShortage: boolean;
  requestedQuantity: number;
  totalMatchedQuantity: number;
  rankedMatches: RankedResourceMatch[];
  alternatives: ShortageAlternative[];
  summary: string;
  unit?: string | null;
}

export interface DispatchRecord {
  id: Guid;
  resourceAllocationId: Guid;
  vehicleDescription: string;
  driverName: string;
  driverPhone: string;
  status: DispatchStatus;
  dispatchedAtUtc?: string | null;
  deliveredAtUtc?: string | null;
  routeDistanceKm?: number | null;
  estimatedMinutes?: number | null;
  notes?: string | null;
}

export interface StockSummaryRow {
  itemCount: number;
  totalQuantity: number;
  reservedQuantity: number;
  availableQuantity: number;
  utilisationPercentage: number;
  primaryUnit?: string | null;
  hasMixedUnits?: boolean;
}

export interface LogisticsSummary {
  totalWarehouses: number;
  totalResourceTypes: number;
  totalInventoryItems: number;
  totalStockQuantity: number;
  totalReservedQuantity: number;
  totalAvailableQuantity: number;
  overallUtilisationPercentage: number;
  lowStockCount: number;
  activeShortagesCount: number;
  pendingDispatchesCount: number;
  depots: (StockSummaryRow & { depotId: Guid; depotName: string; district?: string | null; lowStockItemsCount: number })[];
  categories: (StockSummaryRow & { category: string; lowStockCount: number })[];
  recentShortageAlerts: {
    resourceTypeId: Guid;
    resourceName: string;
    category: string;
    deficitQuantity: number;
    unit: string;
    affectedRequestsCount: number;
    severityLevel: string;
    detectedAtUtc: string;
  }[];
  hasMixedUnits?: boolean;
  allocationCountsByStatus?: Record<string, number> | null;
  dispatchCountsByStatus?: Record<string, number> | null;
}

export interface PartnerRequest {
  id: Guid;
  fromOrganisationId: Guid;
  fromOrganisationName: string;
  toOrganisationId: Guid;
  toOrganisationName: string;
  type: PartnerRequestType;
  description: string;
  resourceTypeId?: Guid | null;
  resourceTypeName?: string | null;
  quantity?: number | null;
  status: PartnerRequestStatus;
  crisisEventId: Guid;
  crisisEventName?: string | null;
  createdByUserId: Guid;
  createdByUserName?: string | null;
  createdAt: string;
  respondedAt?: string | null;
}

/* ─── Shelters ──────────────────────────────────────────────────────────── */

export interface Shelter {
  id: Guid;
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
  crisisEventId?: Guid | null;
  organisationId: Guid;
  operationalAreaId?: Guid | null;
  isAccessible: boolean;
}

export interface ShelterFacility {
  id: Guid;
  shelterId: Guid;
  type: FacilityType;
  isAvailable: boolean;
  notes?: string | null;
}

export interface ShelterAllocation {
  id: Guid;
  shelterId: Guid;
  shelterName: string;
  householdProfileId: Guid;
  headOfHousehold: string;
  requestId?: Guid | null;
  peopleCount: number;
  status: ShelterAllocationStatus;
  aiRecommendationId?: Guid | null;
  allocatedByUserId: Guid;
  allocatedAtUtc: string;
  checkedInAtUtc?: string | null;
  checkedOutAtUtc?: string | null;
}

/* ─── Volunteers ────────────────────────────────────────────────────────── */

export interface Volunteer {
  id: Guid;
  userId: Guid;
  name: string;
  email: string;
  phone: string;
  location: Geo;
  skills: string[];
  availability: { dayOfWeek: number; startTime: string; endTime: string }[];
  status: VolunteerStatus;
  verificationStatus: VerificationStatus;
  currentTaskId?: Guid | null;
  completedTasks: number;
  rating: number;
  crisisEventId?: Guid | null;
  maxTravelKm: number;
  languages: string[];
}

export interface VolunteerTask {
  id: Guid;
  volunteerId?: Guid | null;
  volunteerName: string;
  requestId?: Guid | null;
  title: string;
  description: string;
  location: Geo;
  status: VolunteerTaskStatus;
  assignedAt: string;
  acceptedAt?: string | null;
  completedAt?: string | null;
  requiredSkill?: string | null;
  volunteersNeeded: number;
  startsAtUtc: string;
  endsAtUtc: string;
  crisisEventId: Guid;
}

export interface TaskAssignment {
  id: Guid;
  volunteerTaskId: Guid;
  volunteerId: Guid;
  volunteerName: string;
  status: AssignmentStatus;
  aiRecommendationId?: Guid | null;
  matchScore?: number | null;
  offeredAtUtc: string;
  respondedAtUtc?: string | null;
  completedAtUtc?: string | null;
  hoursWorked?: number | null;
}

export interface VolunteerMatchResponse {
  recommendationId: Guid;
  status: RecommendationStatus;
  taskId: Guid;
  matches: {
    volunteerId: Guid;
    volunteerName: string;
    distance: number;
    skillMatch: number;
    constraints: Record<string, { value: number | boolean; met: boolean; label: string } | null | undefined>;
    matchedReasons: string[];
  }[];
}

/* ─── Donations ─────────────────────────────────────────────────────────── */

export interface Donor {
  id: Guid;
  userId?: Guid | null;
  organisationId?: Guid | null;
  displayName: string;
  email?: string | null;
  isAnonymous: boolean;
  createdAtUtc: string;
}

export interface DonationItem {
  name: string;
  quantity: number;
  unit: string;
}

export interface Donation {
  id: Guid;
  donorId: Guid;
  donorName: string;
  type: DonationType;
  amount?: number | null;
  currency: string;
  items?: DonationItem[] | null;
  campaignId?: Guid | null;
  campaignName?: string | null;
  status: DonationStatus;
  isSuspicious: boolean;
  suspiciousReason?: string | null;
  isFlagged: boolean;
  flagReason?: string | null;
  paymentReference?: string | null;
  createdAt: string;
  crisisEventId: Guid;
  allocatedAmount: number;
}

export interface DonationAllocation {
  id: Guid;
  donationId: Guid;
  crisisEventId: Guid;
  resourceAllocationId?: Guid | null;
  amount: number;
  purpose: string;
  approvedByUserId: Guid;
  allocatedAtUtc: string;
  isFlagged: boolean;
  flagReason?: string | null;
}

export interface Campaign {
  id: Guid;
  name: string;
  description: string;
  goalAmount: number;
  raisedAmount: number;
  donorCount: number;
  startDate: string;
  endDate?: string | null;
  isActive: boolean;
  status: CampaignStatus;
  currency: string;
  crisisEventId: Guid;
}

export interface Expenditure {
  id: Guid;
  campaignId: Guid;
  amount: number;
  description: string;
  category: string;
  spentAtUtc: string;
  recordedByUserId: Guid;
}

export interface CampaignTransparency {
  campaignId: Guid;
  campaignName: string;
  description: string;
  crisisEventId: Guid;
  currency: string;
  goalAmount: number;
  totalRaised: number;
  totalAllocated: number;
  totalSpent: number;
  remainingBalance: number;
  utilizationRatePct: number;
  donorCount: number;
  monetaryDonationCount: number;
  materialDonationCount: number;
  expendituresByCategory: { category: string; amount: number }[];
  recentContributions: {
    donationId: Guid;
    donorDisplayName: string;
    type: DonationType;
    amount?: number | null;
    currency: string;
    receivedAtUtc: string;
  }[];
}

/* ─── Communications ────────────────────────────────────────────────────── */

export interface Communication {
  id: Guid;
  type: CommunicationType;
  subject: string;
  body: string;
  recipientCount: number;
  sentAt?: string | null;
  status: CommunicationStatus;
  deliveredCount: number;
  failedCount: number;
  isDuplicateSuppressed: boolean;
  templateId?: Guid | null;
  language: string;
  crisisEventId?: Guid | null;
}

export interface CommunicationTemplate {
  id: Guid;
  name: string;
  type: CommunicationType;
  subject: string;
  body: string;
  language: string;
  variables: string[];
}

export interface Announcement {
  id: Guid;
  crisisEventId: Guid;
  operationalAreaId?: Guid | null;
  title: string;
  message: string;
  languages: string;
  severity: Severity;
  createdByUserId: Guid;
  approvedByUserId?: Guid | null;
  publishedAtUtc?: string | null;
  isPublished: boolean;
}

export interface AppNotification {
  id: Guid;
  type: NotificationType;
  title: string;
  message: string;
  read: boolean;
  actionUrl?: string | null;
  createdAt: string;
}

/* ─── Analytics ─────────────────────────────────────────────────────────── */

export interface Kpis {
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

export interface AnalyticsOverview {
  kpis: Kpis;
  requestsByCategory: { category: string; count: number; percentage: number }[];
  requestsByStatus: { status: string; count: number }[];
  requestsByDay: { date: string; intake: number; resolved: number }[];
  stockVelocity: { category: string; totalStock: number; reservedStock: number; utilisationPct: number }[];
  totalRequests: number;
  unresolvedCases: number;
  avgResponseTimeHrs: number;
  resourceUtilisation: number;
  shelterOccupancyRate: number;
  aiOverrideFrequency: number;
}

export interface TimeseriesPoint {
  timestampUtc: string;
  metric: string;
  value: number;
  crisisEventId?: Guid | null;
}

export interface DemandForecast {
  date: string;
  predicted: number;
  actual?: number | null;
  lowerBound: number;
  upperBound: number;
  category?: string | null;
}

export interface Sitrep {
  crisisEventId?: Guid | null;
  crisisName: string;
  title: string;
  summaryText: string;
  generatedAtUtc: string;
  isAiFallback: boolean;
}
