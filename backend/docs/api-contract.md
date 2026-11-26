# ReliefHub API Contract (derived from the Next.js frontend scan)

Source of truth for shapes: `types/index.ts` in the frontend. Backend DTOs MUST mirror those TypeScript types so the pages need minimal changes. The only frontend swap point for data is `lib/api/index.ts` (all pages already use React Query + those functions).

---

## 0. Global conventions

| Topic | Rule |
|---|---|
| Base path | `/api/...` (frontend env `NEXT_PUBLIC_API_BASE_URL`; browser calls go through the Next BFF `/api/proxy/*`, tokens live in httpOnly cookies) |
| JSON | camelCase properties, ISO-8601 UTC date strings |
| Enums in JSON | **lower snake_case** strings (`under_review`, `emergency_coordinator`). Backend: `JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)` |
| IDs | string (Guid). Requests also expose `referenceNumber` (e.g. `REQ-2026-000123`) |
| Lists | return a plain JSON array (the UI filters client-side). Optional `?page=1&pageSize=100` (max 500) and response header `X-Total-Count` |
| Errors | RFC 7807 ProblemDetails (`status`, `title`, `detail`, `errors{}` for 400) |
| Idempotency | `Idempotency-Key` header required on: create request, create donation, broadcast |
| Auth | `Authorization: Bearer <jwt>`; claims `sub`, `email`, `name`, `role` |
| Geo | `GeoLocation { lat, lng, address?, district?, province? }` |

---

## 1. Roles (frontend key to backend)

The frontend keys are authoritative. **Rename backend `UserRole` members to match** (stored as strings, so recreate/seed again).

| Frontend `UserRole` | Backend enum member | Home route | Sidebar pages |
|---|---|---|---|
| `citizen` | `Citizen` | `/citizen` | citizen |
| `emergency_coordinator` | `EmergencyCoordinator` | `/dashboard` | dashboard, cases, resources, shelters, volunteers, communications, partners, ai-governance, analytics |
| `case_manager` | `CaseManager` | `/dashboard` | dashboard, cases, shelters, resources |
| `resource_manager` | `ResourceManager` (was LogisticsManager) | `/dashboard` | dashboard, resources, shelters, analytics |
| `shelter_admin` | `ShelterAdmin` (was ShelterAdministrator) | `/dashboard` | dashboard, shelters, resources |
| `volunteer_coordinator` | `VolunteerCoordinator` | `/dashboard` | dashboard, volunteers, cases, shelters |
| `donor_officer` | `DonorOfficer` | `/donors` | donors, analytics |
| `partner_officer` | `PartnerOfficer` | `/dashboard` | dashboard, partners, resources, shelters |
| `system_admin` | `SystemAdmin` | `/dashboard` | all pages |

Frontend route guard map (`middleware.ts`):

| Route | Allowed roles |
|---|---|
| `/citizen` | citizen |
| `/dashboard` | all staff roles except donor_officer |
| `/cases` | emergency_coordinator, case_manager, volunteer_coordinator, system_admin |
| `/resources` | emergency_coordinator, case_manager, resource_manager, shelter_admin, partner_officer, system_admin |
| `/shelters` | all roles (citizen sees read-only list) |
| `/volunteers` | emergency_coordinator, volunteer_coordinator, system_admin |
| `/donors` | donor_officer, system_admin (public pledge view optional) |
| `/communications` | emergency_coordinator, system_admin |
| `/partners` | emergency_coordinator, partner_officer, system_admin |
| `/ai-governance` | emergency_coordinator, system_admin |
| `/analytics` | emergency_coordinator, resource_manager, donor_officer, system_admin |
| `/admin` | system_admin |
| `/login`, `/register`, `/forgot-password`, `/` | public |

Backend policies: `ManageUsers`, `ReviewAiRecommendations` (case_manager, emergency_coordinator), `ApproveCriticalActions` (emergency_coordinator), `ManageLogistics` (resource_manager, emergency_coordinator), `ManageShelters` (shelter_admin, emergency_coordinator), `ManageVolunteers` (volunteer_coordinator, emergency_coordinator), `ManageDonations` (donor_officer), `ViewAnalytics`, `ManagePartners`, `SendBroadcast` (emergency_coordinator).

Note: the register page offers "volunteer_coordinator" as a self-register role. That must change: public registration always creates `citizen`; the volunteer option calls `POST /api/volunteers/register` (creates a pending Volunteer profile). Staff roles are only created by `system_admin`.

---

## 2. Enum alignment (backend must adopt the frontend values)

| Enum | Frontend values |
|---|---|
| Priority | `critical`, `high`, `medium`, `low` |
| RequestStatus | `submitted`, `under_review`, `verified`, `approved`, `allocated`, `dispatched`, `delivered`, `closed`, `rejected`, `escalated` (plus backend-only `merged`, mapped to `closed` in the DTO with a `mergedInto` field) |
| RequestCategory | `food`, `water`, `shelter`, `medical`, `clothing`, `sanitation`, `education`, `psychosocial`, `transport`, `other` |
| CrisisType | `flood`, `landslide`, `earthquake`, `cyclone`, `drought`, `other` |
| ResourceType | `food`, `water`, `medicine`, `blankets`, `tents`, `clothing`, `tools`, `fuel`, `other` |
| AllocationStatus | `requested`, `allocated`, `dispatched`, `delivered` |
| DonationType / status | `monetary`, `material` / `received`, `allocated`, `utilized` |
| VolunteerStatus / Verification | `available`, `on_task`, `unavailable` / `pending`, `verified`, `rejected` |
| VolunteerTask.status | `assigned`, `accepted`, `in_progress`, `completed`, `cancelled` |
| HumanDecisionAction | `approve`, `modify`, `reject`, `defer` |
| Communication type / status | `email`, `sms`, `push` / `draft`, `sent`, `failed`, `retrying` |
| PartnerRequest type / status | `resource_request`, `personnel_request`, `coordination` / `pending`, `accepted`, `declined` |
| Organisation type | `government`, `ngo`, `international`, `private` |
| ServiceStatus | `operational`, `degraded`, `down` |
| NotificationType | `info`, `warning`, `critical`, `success` |

Priority mapping: `priority` is the effective priority. `urgencyScore` (0-100) = PriorityScore. `critical >= 80`, `high >= 60`, `medium >= 35`, else `low` (strategy-configurable). The citizen's declared urgency is stored separately (`declaredPriority`).

---

## 3. Page to endpoint map

| Page | Data used today (mock) | Endpoints needed |
|---|---|---|
| `/login` | `DEMO_USERS`, `login(role)` | `POST /api/auth/login`, `GET /api/auth/me` |
| `/register` | local only | `POST /api/auth/register`, `POST /api/volunteers/register` |
| `/forgot-password` | toast only | `POST /api/auth/forgot-password` (always 200), `POST /api/auth/reset-password` |
| TopBar | `crisisEvents`, `notifications` (mock imported directly) | `GET /api/crisis-events`, `GET /api/notifications/mine`, `POST /api/notifications/{id}/read` |
| `/dashboard` | `getAssistanceRequests`, `getShelters`, `getCrisisEvents`, `getResourceDepots`; AI approve/override handlers | those GETs + `POST /api/ai/recommendations/{id}/decision` |
| `/cases` | `getAssistanceRequests`; `handleUpdateStatus` | `GET /api/requests`, `PUT /api/requests/{id}/status`, `POST /api/requests/{id}/escalate`, `POST /api/requests/{id}/merge`, `PUT /api/requests/duplicates/{flagId}` |
| `/citizen` | `getShelters`, `getAssistanceRequests`, `createAssistanceRequest`; track by ID | `GET /api/shelters`, `GET /api/requests` (own only), `POST /api/requests`, `GET /api/requests/track/{referenceNumber}`, `POST /api/requests/{id}/feedback`, evidence upload |
| `/resources` | `getResources`, `getResourceDepots`, `getResourceAllocations`; confirm allocation | `GET /api/resources`, `GET /api/depots`, `GET /api/allocations`, `POST /api/allocations`, `PUT /api/allocations/{id}/status` |
| `/shelters` | `getShelters`; check-in modal | `GET /api/shelters`, `POST /api/shelters/{id}/check-in` |
| `/volunteers` | `getVolunteers`, `getVolunteerTasks`; assign task; mobilisation broadcast | `GET /api/volunteers`, `GET /api/volunteers/tasks`, `POST /api/volunteers/{id}/tasks`, `POST /api/volunteers/mobilize` |
| `/donors` | `getDonations`, `getDonationCampaigns`; pledge | `GET /api/donations`, `GET /api/campaigns`, `POST /api/donations` |
| `/communications` | `getCommunications`; send broadcast | `GET /api/communications`, `GET /api/communications/templates`, `POST /api/communications/broadcast` |
| `/partners` | `getOrganisations`, `getPartnerRequests`; create request | `GET /api/organisations`, `GET /api/partner-requests`, `POST /api/partner-requests`, `PUT /api/partner-requests/{id}/respond` |
| `/ai-governance` | `getAuditEvents` | `GET /api/ai/audit`, `GET /api/ai/stats` |
| `/analytics` | static (no API yet) | `GET /api/analytics/kpis`, `GET /api/analytics/forecast`, `GET /api/analytics/overview`, `GET /api/analytics/export` (CSV), `POST /api/analytics/sitrep` |
| `/admin` | `getCrisisEvents`, `DEMO_USERS` list; declare crisis | `GET /api/crisis-events`, `POST /api/crisis-events`, `GET /api/users`, `POST /api/users`, `PUT /api/users/{id}/role`, `PUT /api/users/{id}/active`, `GET /api/admin/system-health`, `GET /api/admin/audit` |
| Map component | `crisis-map.tsx` (Google Maps JS in browser) | optional `GET /api/maps/coverage`; geocode/route are used server-side |

---

## 4. Endpoint catalogue

Legend: response types are the TS interfaces in `types/index.ts`.

### Module A: Auth, Users, Crisis, Organisations, Admin

| Method + Path | Policy | Request | Response |
|---|---|---|---|
| POST `/api/auth/register` | public | `{email, fullName, password}` | 201 `AuthResponse` (role always `citizen`) |
| POST `/api/auth/login` | public (rate limited) | `{email, password}` | `AuthResponse {accessToken, refreshToken, expiresAtUtc, user}` |
| POST `/api/auth/refresh` / `logout` | public | `{refreshToken}` | `AuthResponse` / 204 |
| GET `/api/auth/me` | any auth | | `User` |
| POST `/api/auth/forgot-password`, `reset-password` | public | `{email}` / `{token,newPassword}` | 200 |
| GET `/api/users` | ManageUsers | | `User[]` |
| POST `/api/users` | ManageUsers | `{email, fullName, password, role, organisationId?}` | 201 `User` |
| PUT `/api/users/{id}/role`, `/active` | ManageUsers | `{role}` / `{isActive}` | `User` |
| GET `/api/crisis-events` | any auth | `?active=true` | `CrisisEvent[]` (totals computed) |
| GET `/api/crisis-events/{id}` | any auth | | `CrisisEvent` |
| POST `/api/crisis-events` | emergency_coordinator, system_admin | `{name,type,description,location,operationalArea,affectedPopulation}` | 201 `CrisisEvent` |
| PUT `/api/crisis-events/{id}`, POST `/{id}/close` | same | | `CrisisEvent` |
| GET `/api/organisations` | any staff | | `Organisation[]` |
| POST/PUT `/api/organisations` | ManageUsers, ManagePartners | | `Organisation` |
| GET `/api/notifications/mine` | any auth | | `AppNotification[]` |
| POST `/api/notifications/{id}/read`, `/read-all` | any auth | | 204 |
| GET `/api/admin/audit` | emergency_coordinator, system_admin | `?aiRelated&entityType&userId&from&to&search` | `AuditEvent[]` |
| GET `/api/admin/system-health` | system_admin, emergency_coordinator | | `SystemService[]` (DB, outbox backlog, AI, SMS, email, maps; live) |

### Module B: Requests, AI, Human-in-the-loop, Households

| Method + Path | Policy | Request | Response |
|---|---|---|---|
| GET `/api/requests` | auth (citizen: own only, enforced server-side) | `?crisisEventId&status&category&priority&search&suspicious&overdue` | `AssistanceRequest[]` with embedded `aiRecommendation`, `humanDecision`, `duplicateFlags`, `statusHistory`, `evidence` |
| GET `/api/requests/{id}` | owner or staff | | `AssistanceRequest` |
| GET `/api/requests/track/{referenceNumber}` | owner or staff | | `AssistanceRequest` |
| POST `/api/requests` | citizen | header `Idempotency-Key`; `CreateAssistanceRequestDto {crisisEventId?, category, priority, title, description, location, householdSize?, specialNeeds[]?, householdId?}` | 201 `AssistanceRequest` (status `submitted`; AI runs async) |
| POST `/api/requests/{id}/evidence` | owner | multipart (jpg/png/pdf, max 5 MB, magic-byte check) | `Evidence` |
| PUT `/api/requests/{id}/status` | ManageRequests (case_manager, emergency_coordinator) | `{status, note?}` | `AssistanceRequest` (state machine, 409 if invalid) |
| POST `/api/requests/{id}/escalate`, `/assign`, `/close`, `/reject` | ManageRequests | `{note?}` / `{userId?,team?}` | `AssistanceRequest` |
| POST `/api/requests/{id}/merge` | ApproveCriticalActions | `{targetRequestId, reason}` | `AssistanceRequest` |
| PUT `/api/requests/duplicates/{flagId}` | ManageRequests | `{status: "merged"\|"kept_separate"}` | `DuplicateFlag` |
| POST `/api/requests/{id}/feedback` | owner | `{rating 1-5, comment?}` | 201 |
| GET `/api/ai/recommendations` | ReviewAiRecommendations | `?requestId&status&type` | `AiRecommendation[]` |
| POST `/api/ai/recommendations/{id}/decision` | ReviewAiRecommendations (critical: ApproveCriticalActions) | `{action, finalPriority?, finalUrgencyScore?, reason?}` | `HumanDecision` (also writes AuditEvent; applies effect in the same transaction) |
| GET `/api/ai/audit` | emergency_coordinator, system_admin | `?userId&action&from&to` | `AuditEvent[]` where `aiRelated=true` |
| GET `/api/ai/stats` | emergency_coordinator, system_admin | | `{total, approved, modified, rejected, deferred, overrideRate, avgConfidence, fallbackCount}` |
| GET `/api/households/mine`, POST, PUT | citizen | `Household` | `Household` (members[] included) |

### Module C: Resources and logistics

> See [`module-c-logistics-api.md`](./module-c-logistics-api.md) for complete payload examples, scoring weights, concurrency tokens, dispatch/recovery lifecycle, HITL rules, and Postman/Swagger testing guide.

| Method + Path | Policy | Request | Response |
|---|---|---|---|
| GET `/api/resources` | StaffUser | `?crisisEventId&type&category&lowStock&warehouseId&search&sortBy&sortDescending&page&pageSize` | `Resource[]` + `X-Total-Count` (flattened: inventory + type + depot; `availableQuantity` computed) |
| POST `/api/resources` | ManageLogistics | `{resourceTypeId,warehouseId,crisisEventId?,quantityTotal,reorderLevel,district?,province?}` | 201 `InventoryItemDto` (creates inventory record for normalized `ResourceType`) |
| PUT `/api/resources/{id}` | ManageLogistics | `{quantityTotal,reorderLevel,rowVersion}` | `InventoryItemDto` (RowVersion concurrency, 409 on conflict) |
| POST `/api/resources/{id}/adjust` | ManageLogistics | `{quantityDelta,reason?,rowVersion}` | `InventoryItemDto` (RowVersion concurrency, 409 on conflict) |
| GET `/api/depots` | StaffUser | `?crisisEventId&page&pageSize` | `ResourceDepot[]` + `X-Total-Count` |
| GET `/api/resource-types`, `/api/warehouses`, `/api/inventory` | StaffUser / ManageLogistics | Filter/Sort/Page params | `PagedResult<T>` + `X-Total-Count` (CRUD + stock adjustments + low-stock/available queries) |
| GET `/api/allocations` | StaffUser | `?requestId&resourceId&warehouseId&status&search&page&pageSize` | `ResourceAllocation[]` + `X-Total-Count` |
| POST `/api/allocations` | ManageLogistics | `{resourceId,quantity,requestId,unit?,recipient?,notes?}` | 201 `ResourceAllocationDto` (reserves stock atomically; critical requests require EmergencyCoordinator; 409 if pending HITL exists) |
| POST `/api/allocations/propose` | ManageLogistics | `{requestId,resourceTypeId,requestedQuantity,unit?,maxCandidates?,weights?}` | `AllocationProposalResultDto` + creates Pending `AiRecommendation` (`ResourceMatch`, no reservation yet) |
| POST `/api/allocations/recommendations/{id}/decision` | ManageLogistics (Critical: EmergencyCoordinator) | `{decision,selectedSegments?,allowPartial?,notes?,recipientLabel?,reason?}` | `AllocationApprovalResultDto` (HITL decision; reserves inventory atomically on Approve/Modify) |
| POST `/api/allocations/resolve-shortages` | ManageLogistics | `?commitAllocations=false`; `{resourceTypeId,unit?,competingRequests[]}` | `BatchShortageResolveResultDto` (priority queue + shared stock ledger) |
| PUT `/api/allocations/{id}/status` | ManageLogistics | `{status:"allocated",notes?}` | `ResourceAllocationDto` (`Dispatched`/`Delivered` must advance via `/api/dispatches` — 409 if bypassed) |
| GET/POST `/api/dispatches`, PUT `/api/dispatches/{id}/status` | StaffUser / ManageLogistics | `{resourceAllocationId,vehicleDescription,driverName,driverPhone,...}` / `{status,notes?}` | `PagedResult<DispatchRecordDto>` / `DispatchRecordDto` (`Scheduled -> InTransit -> Delivered|Failed`) |
| GET `/api/logistics/summary` | ManageLogistics | `?crisisEventId` | `LogisticsSummaryDto` (unpaginated, unit-safe totals, active shortages, utilisation) |

### Module D: Shelters, Volunteers, Maps

| Method + Path | Policy | Request | Response |
|---|---|---|---|
| GET `/api/shelters` | AllowAnonymous (public fields only) | `?crisisEventId` | `Shelter[]` |
| GET `/api/shelters/{id}` | AllowAnonymous | | `Shelter` |
| POST/PUT `/api/shelters` | ManageShelters | `Shelter` fields | `Shelter` |
| POST `/api/shelters/{id}/check-in` | ManageShelters | `{headOfHousehold, peopleCount, specialNeeds?, requestId?}` | `Shelter` (updated occupancy; 409 on over-allocation; concurrency safe) |
| POST `/api/shelters/{id}/check-out` | ManageShelters | `{allocationId}` | `Shelter` |
| GET `/api/shelters/recommend` | ManageShelters, ReviewAiRecommendations | `?requestId` | `ShelterMatch[]` + AiRecommendation |
| GET `/api/volunteers` | ManageVolunteers | `?crisisEventId&status&skill` | `Volunteer[]` |
| POST `/api/volunteers/register` | auth (citizen) | `{phone, skills[], availability[], location, languages?}` | 201 `Volunteer` (pending) |
| PUT `/api/volunteers/{id}/verify` | ManageVolunteers | `{status: "verified"\|"rejected"}` | `Volunteer` |
| GET `/api/volunteers/tasks` | ManageVolunteers | | `VolunteerTask[]` |
| POST `/api/volunteers/{id}/tasks` | ManageVolunteers | `{title, description, location, requestId?}` | 201 `VolunteerTask` |
| PUT `/api/volunteers/tasks/{id}/status` | assignee or ManageVolunteers | `{status}` | `VolunteerTask` |
| GET `/api/volunteers/match` | ManageVolunteers | `?taskId` | `VolunteerMatch[]` + AiRecommendation |
| POST `/api/volunteers/mobilize` | ManageVolunteers (critical: coordinator approval) | `{message, channels[], skill?}` | `Communication` |
| GET `/api/maps/geocode?q=`, `/route?from=&to=`, `/coverage` | auth | | location / `{distanceKm, durationMinutes, provider, isFallback}` / coverage per area |

### Module E: Donations, Communications, Partners, Analytics

| Method + Path | Policy | Request | Response |
|---|---|---|---|
| GET `/api/donations` | donor_officer, system_admin | `?crisisEventId&campaignId&suspicious` | `Donation[]` |
| POST `/api/donations` | auth (donor_officer or citizen donor) | header `Idempotency-Key`; `{type, amount?, currency?, items?[], campaignId?}` | 201 `Donation` (flagging rules may set `isSuspicious`) |
| GET `/api/campaigns` | auth | `?crisisEventId` | `DonationCampaign[]` (raised and donorCount computed) |
| POST/PUT `/api/campaigns` | ManageDonations | `DonationCampaign` | `DonationCampaign` |
| GET `/api/donations/transparency/{campaignId}` | public | | raised, allocated, spent, no personal data |
| GET `/api/communications` | emergency_coordinator, system_admin | `?crisisEventId` | `Communication[]` |
| GET `/api/communications/templates` | same | | `CommunicationTemplate[]` |
| POST `/api/communications/broadcast` | SendBroadcast | header `Idempotency-Key`; `{subject, body, severity, channels[], language, crisisEventId?, operationalAreaId?, templateId?}` | `Communication[]` (one per channel; delivery async via outbox; same event never sends twice) |
| GET `/api/partner-requests` | PartnerOfficer (own org), EmergencyCoordinator | `?crisisEventId&status&type&search&page&pageSize` | `PartnerRequest[]` + `X-Total-Count` |
| POST `/api/partner-requests` | PartnerOfficer (own org), EmergencyCoordinator | `{toOrganisationId,fromOrganisationId?,type,description,resourceTypeId?,quantity?,unit?,crisisEventId}` | 201 `PartnerRequestDto` |
| POST `/api/partner-requests/shortage` | PartnerOfficer (own org), EmergencyCoordinator | `{assistanceRequestId,resourceTypeId,shortageQuantity,toOrganisationId,...}` | 201 `PartnerRequestDto` |
| PUT `/api/partner-requests/{id}/respond` | PartnerOfficer (target org), EmergencyCoordinator | `{status: "accepted"\|"declined", responseNotes?}` | `PartnerRequestDto` |
| GET `/api/analytics/kpis` | ViewAnalytics | `?crisisEventId` | `KpiData` |
| GET `/api/analytics/forecast` | ViewAnalytics | `?category` | `DemandForecast[]` (14 days) |
| GET `/api/analytics/overview` | ViewAnalytics | `?range=7d` | requests by category/status/day, response latency, stock consumption velocity (for the analytics charts) |
| GET `/api/analytics/export` | ViewAnalytics | | CSV file |
| POST `/api/analytics/sitrep` | emergency_coordinator | `{crisisEventId}` | AI-generated summary text (fallback template if AI is down) |

---

## 5. Schema gaps (frontend fields with no backing column/entity)

Add these to the existing EF model (new migration):

| Entity | Missing |
|---|---|
| User | `Phone` |
| Organisation | `Type` values (government, ngo, international, private), `ContactPerson`, `Latitude`, `Longitude`, `MemberCount` |
| CrisisEvent | `AffectedPopulation`, `Latitude`, `Longitude`, `District`, `Province` (totals are computed) |
| AssistanceRequest | `Title`, `DeclaredPriority`, `District`, `Province`, `HouseholdSize`, `SpecialNeedsJson` (or table), `AssignedTeam`, `MergedIntoRequestId` |
| Shelter | `CrisisEventId`, `ContactPerson`, `District`, `Province`, accessibility features list (via ShelterFacility) |
| Warehouse / InventoryItem | `CrisisEventId`, `District`, `Province`, `LastRestockedUtc` |
| ResourceAllocation | `RecipientLabel`, `Notes`, `AllocatedByUserId` |
| Household | new `HouseholdMember` (Name, Age, Gender, Relationship, SpecialNeeds), `SpecialNeedsJson` |
| Volunteer | availability as weekly recurrence (`DayOfWeek`, `StartTime`, `EndTime`) instead of UTC range, `Rating` (computed), status `rejected` verification, `CrisisEventId` |
| Donation | `DonationItem` (Name, Quantity, Unit) for material donations, `DonorName` snapshot |
| Notification | `Severity` (info/warning/critical/success), `ActionUrl`, `ReadAtUtc` |
| Communication | new `CommunicationBatch` (Type, Subject, Body, RecipientCount, DeliveredCount, FailedCount, IsDuplicateSuppressed, TemplateId, Language, Status, CrisisEventId, SentAtUtc) and `CommunicationTemplate` (Name, Type, Subject, Body, Language, VariablesJson) |
| PartnerResourceRequest | rename to `PartnerRequest`: add `Type` (resource_request, personnel_request, coordination), `Description`, optional `ResourceTypeId`/`Quantity` |
| AuditEvent | `ActorName`, `ActorRole`, `IsAiRelated`, `OriginalValue`, `NewValue` |
| PasswordResetToken | new (UserId, TokenHash, ExpiresAtUtc, UsedAtUtc) |

---

## 6. Realtime events (SignalR hub `/hubs/operations`)

Groups: `role:<role>`, `user:<id>`, `public`.

| Event | Payload | Sent to | Frontend reaction |
|---|---|---|---|
| `RequestCreated` | `{id, referenceNumber, category, priority, crisisEventId}` | case_manager, emergency_coordinator | invalidate `requests`, toast |
| `RequestStatusChanged` | `{id, from, to, changedBy}` | owner (`user:`), staff roles | invalidate `requests` |
| `AiRecommendationCreated` | `{recommendationId, requestId, priority, confidence, isFallback}` | case_manager, emergency_coordinator | invalidate `requests`, `ai` |
| `AiDecisionMade` | `{requestId, action, userName, timestamp}` | emergency_coordinator, system_admin | invalidate `requests`, `audit` |
| `InventoryChanged` | `{resourceId, available, lowStock}` | resource_manager, emergency_coordinator | invalidate `resources`, `allocations` |
| `ShortageDetected` | `{resourceType, requestIds[]}` | resource_manager, emergency_coordinator | toast (warning) |
| `ShelterOccupancyChanged` | `{shelterId, occupancy, capacity, status}` | shelter_admin, emergency_coordinator, `public` | invalidate `shelters` |
| `AnnouncementPublished` | `{id, subject, severity}` | all connected | toast, invalidate `communications`, `notifications` |
| `NotificationCreated` | `{id, type, title}` | `user:<id>` | invalidate `notifications` |

---

## 7. Frontend changes required (summary)

1. `lib/api/index.ts`: keep every exported function name and return type; replace bodies with real calls via `/api/proxy/*`; remove `delay()` and `USE_MOCK`. Add the missing mutations (`updateRequestStatus`, `decideAiRecommendation`, `createAllocation`, `checkInShelter`, `assignVolunteerTask`, `createDonation`, `broadcastCommunication`, `createPartnerRequest`, `respondPartnerRequest`, `declareCrisisEvent`, `getUsers`, notifications).
2. `lib/auth`: replace `DEMO_USERS`/`login(role)` with real login (`/api/auth/login`), `me`, `logout`; `RoleSwitcher` only visible to `system_admin` in development.
3. `app/login`: role cards fill seeded credentials and submit normally; add shelter_admin, donor_officer, partner_officer cards.
4. `app/register`: volunteer option becomes "Register as Volunteer" (citizen plus volunteer profile).
5. Pages that copy query data into local state (`initialShelters`, `initialDonations`, `initialVolunteers` ...): switch to `useMutation` + `invalidateQueries` so the data comes from the server after each action.
6. `components/layout/top-bar.tsx`: use `useQuery` for crisis events and notifications instead of importing mock data.
7. `app/analytics`: wire charts to `/api/analytics/*`; Export CSV and SitRep buttons call the real endpoints.
8. Add `middleware.ts`, `/api/auth/*` and `/api/proxy/*` route handlers, `lib/realtime.ts` (`@microsoft/signalr`).
9. `lib/mock/*` and `DEMO_USERS` removed after all pages migrate.
