# Module C (Logistics & Resources) — API & Operations Guide

> **Scope:** Covers all Module C controllers, application services, concurrency rules, HITL governance, shortage resolution, dispatch recovery, partner resource coordination, known limitations, frontend integration gaps, and manual Swagger/Postman testing instructions.

---

## 1. Endpoints & Authorization Matrix

All protected endpoints require `Authorization: Bearer <jwt>` (`sub` GUID claim required; invalid/missing `sub` returns `401 Unauthorized`).

### 1.1 Resource Types (`api/resource-types`)
| Method | Route | Policy / Roles | Response | Notes |
|---|---|---|---|---|
| `GET` | `/api/resource-types` | `StaffUser` | `PagedResult<ResourceTypeDto>` + `X-Total-Count` | Supports `category`, `isPerishable`, `search`, `page`, `pageSize`, `sortBy`, `sortDescending` |
| `GET` | `/api/resource-types/{id}` | `StaffUser` | `ResourceTypeDto` | 404 if not found |
| `POST` | `/api/resource-types` | `ManageLogistics` (`ResourceManager`, `EmergencyCoordinator`) | `201 Created` (`Location` header) | Duplicate name throws `409 Conflict` |
| `PUT` | `/api/resource-types/{id}` | `ManageLogistics` | `ResourceTypeDto` | Validates length & unit |
| `DELETE` | `/api/resource-types/{id}` | `ManageLogistics` | `204 NoContent` | `409 Conflict` if referenced by inventory |

### 1.2 Warehouses & Depots (`api/warehouses`, `api/depots`)
| Method | Route | Policy / Roles | Response | Notes |
|---|---|---|---|---|
| `GET` | `/api/warehouses` | `StaffUser` | `PagedResult<WarehouseDto>` + `X-Total-Count` | Filters: `crisisEventId`, `organisationId`, `district`, `province`, `search`, `isActive` |
| `GET` | `/api/warehouses/{id}` | `StaffUser` | `WarehouseDto` | Unpaginated aggregate item & stock counts |
| `POST` | `/api/warehouses` | `ManageLogistics` | `201 Created` | Validates OrganisationId, CrisisEventId, lat/lng, unique org-scoped name |
| `PUT` | `/api/warehouses/{id}` | `ManageLogistics` | `WarehouseDto` | Guards unsafe deactivation if stock or active allocations exist |
| `DELETE` | `/api/warehouses/{id}` | `ManageLogistics` | `204 NoContent` | Soft-deactivates (`IsActive = false`) if safe; `409` if stock/allocations remain |
| `POST` | `/api/warehouses/{id}/deactivate` | `ManageLogistics` | `204 NoContent` | Explicit deactivation alias |
| `GET` | `/api/depots` | `StaffUser` | `IReadOnlyList<ResourceDepotDto>` + `X-Total-Count` | Plain array matching frontend contract; supports `?crisisEventId&page&pageSize` |
| `GET` | `/api/depots/{id}` | `StaffUser` | `WarehouseDto` | Operational depot detail |

### 1.3 Inventory & Frontend Resources (`api/inventory`, `api/logistics/inventory`, `api/resources`)
| Method | Route | Policy / Roles | Response | Notes |
|---|---|---|---|---|
| `GET` | `/api/inventory`<br>`/api/logistics/inventory` | `StaffUser` | `PagedResult<InventoryItemDto>` + `X-Total-Count` | Filters: `crisisEventId`, `warehouseId`, `resourceTypeId`, `category`, `type`, `lowStock`, `search` |
| `GET` | `/api/inventory/{id}` | `StaffUser` | `InventoryItemDto` | Includes Base64 `rowVersion` token |
| `POST` | `/api/inventory` | `ManageLogistics` | `201 Created` | Unique per `(ResourceTypeId, WarehouseId)`; emits `InventoryChanged` (+ `LowStockAlert` if `<= ReorderLevel`) |
| `PUT` | `/api/inventory/{id}` | `ManageLogistics` | `InventoryItemDto` | Requires `rowVersion`; `409 Conflict` on mismatch |
| `POST` | `/api/inventory/{id}/adjust` | `ManageLogistics` | `InventoryItemDto` | Requires non-zero `quantityDelta` & `rowVersion`; enforces `0 <= QuantityReserved <= QuantityTotal` |
| `DELETE` | `/api/inventory/{id}` | `ManageLogistics` | `204 NoContent` | Optional `?rowVersion=` or `If-Match` Base64 token; `409` if stock > 0, reserved > 0, dependent allocations exist, or stale token |
| `GET` | `/api/inventory/low-stock` | `StaffUser` | `IReadOnlyList<InventoryItemDto>` | Items where `QuantityAvailable <= ReorderLevel` |
| `GET` | `/api/inventory/available` | `StaffUser` | `IReadOnlyList<InventoryItemDto>` | Available stock for `?resourceTypeId` ordered descending |
| `GET` | `/api/resources` | `StaffUser` | `IReadOnlyList<ResourceDto>` + `X-Total-Count` | Frontend contract plain array; supports `?crisisEventId&type&category&lowStock&warehouseId&search&sortBy&sortDescending&page&pageSize` |
| `GET` | `/api/resources/{id}` | `StaffUser` | `ResourceDto` | Flattened single resource |
| `POST` / `PUT` / `POST {id}/adjust` | `/api/resources` | `ManageLogistics` | `InventoryItemDto` | Delegates to `IInventoryService` |

### 1.4 Allocations, Proposals, HITL & Shortage Resolution (`api/allocations`, `api/logistics/allocations`)
| Method | Route | Policy / Roles | Response | Notes |
|---|---|---|---|---|
| `GET` | `/api/allocations`<br>`/api/logistics/allocations` | `StaffUser` | `IReadOnlyList<ResourceAllocationDto>` + `X-Total-Count` | Plain array matching frontend contract; search applied before pagination |
| `GET` | `/api/allocations/{id}` | `StaffUser` | `ResourceAllocationDto` | Includes dispatch timestamps if scheduled/delivered |
| `POST` | `/api/allocations/propose` | `ManageLogistics` | `AllocationProposalResultDto` | **Does NOT reserve stock.** Creates `Pending` `ResourceMatch` `AiRecommendation` |
| `POST` | `/api/allocations/recommendations/{id}/decision` | `ManageLogistics`<br>(Critical requests require `EmergencyCoordinator`) | `AllocationApprovalResultDto` | Atomic compare-and-set HITL decision (`approve`, `modify`, `reject`, `defer`); reserves stock only on `approve`/`modify` |
| `POST` | `/api/allocations` | `ManageLogistics`<br>(Critical requests require `EmergencyCoordinator`) | `201 Created` (`ResourceAllocationDto`) | Blocked (`409`) if request has a `Pending` `ResourceMatch` AI recommendation |
| `PUT` | `/api/allocations/{id}/status` | `ManageLogistics` | `ResourceAllocationDto` | Supports `Requested -> Allocated`; rejects direct `Dispatched`/`Delivered` (`409`) to prevent dispatch bypass |
| `POST` | `/api/allocations/resolve-shortages` | `ManageLogistics`<br>(Commit on Critical requires `EmergencyCoordinator`) | `BatchShortageResolveResultDto` | `?commitAllocations=false` (dry-run) or `true` (atomic commit with HITL & demand guards) |

### 1.5 Dispatches (`api/dispatches`, `api/logistics/dispatches`)
| Method | Route | Policy / Roles | Response | Notes |
|---|---|---|---|---|
| `GET` | `/api/dispatches`<br>`/api/logistics/dispatches` | `StaffUser` | `PagedResult<DispatchRecordDto>` + `X-Total-Count` | Filters: `resourceAllocationId`, `status`, `driverSearch` |
| `GET` | `/api/dispatches/{id}` | `StaffUser` | `DispatchRecordDto` | 404 if not found |
| `GET` | `/api/dispatches/allocation/{allocationId}` | `StaffUser` | `DispatchRecordDto` | Latest active or historical dispatch record |
| `POST` | `/api/dispatches` | `ManageLogistics` | `201 Created` | Requires `AllocationStatus.Allocated`; serialized via SQL Server `UPDLOCK, HOLDLOCK` on `ResourceAllocations` |
| `PUT` | `/api/dispatches/{id}/status` | `ManageLogistics` | `DispatchRecordDto` | `Scheduled -> InTransit -> Delivered | Failed` |

### 1.6 Partner Resource Requests (`api/partner-requests`, `api/logistics/partner-requests`)
| Method | Route | Policy / Roles | Response | Notes |
|---|---|---|---|---|
| `GET` | `/api/partner-requests`<br>`/api/logistics/partner-requests` | `PartnerOfficer`, `EmergencyCoordinator` | `IReadOnlyList<PartnerRequestDto>` + `X-Total-Count` | `PartnerOfficer` strictly scoped to own organisation (`From` or `To`); `SystemAdmin` returns `403` |
| `GET` | `/api/partner-requests/{id}` | `PartnerOfficer`, `EmergencyCoordinator` | `PartnerRequestDto` | `403` if `PartnerOfficer` belongs to an unrelated organisation |
| `POST` | `/api/partner-requests` | `PartnerOfficer`, `EmergencyCoordinator` | `201 Created` | Duplicate pending requests rejected with `409` |
| `POST` | `/api/partner-requests/shortage` | `PartnerOfficer`, `EmergencyCoordinator` | `201 Created` | Escalates unresolved assistance request shortage |
| `PUT` | `/api/partner-requests/{id}/respond` | `PartnerOfficer`, `EmergencyCoordinator` | `PartnerRequestDto` | Target org `PartnerOfficer` or `EmergencyCoordinator` only; status must be `accepted` or `declined` |

### 1.7 Logistics Summary (`api/logistics/summary`)
| Method | Route | Policy / Roles | Response |
|---|---|---|---|
| `GET` | `/api/logistics/summary` | `ManageLogistics` | `LogisticsSummaryDto` (supports optional `?crisisEventId`) |

---

## 2. Configuration & Business Rules

### 2.1 Allocation Scoring Weights (`appsettings.json`)
```json
"Logistics": {
  "AllocationWeights": {
    "PriorityWeight": 0.25,
    "DistanceWeight": 0.25,
    "StockAvailabilityWeight": 0.20,
    "PerishabilityWeight": 0.10,
    "WarehouseCapacityWeight": 0.10,
    "VulnerabilityWeight": 0.10,
    "MaxDistanceKm": 50.0
  }
}
```
- **Distance Calculation:** Uses Module D `IMapService.GetRouteAsync` (OSRM/Google) and falls back automatically to `GeoDistance.CalculateKm` Haversine formula if routing fails.
- **Vulnerability Scoring:** Uses `HouseholdProfile` flags (`HasElderly`, `HasChildren`, `HasDisabledMember`); missing profile defaults neutrally (`0.5`).

### 2.2 Inventory Concurrency & Invariants
- Every `InventoryItem` carries a SQL Server `rowversion` (`RowVersion`) token and DB check constraint `CK_InventoryItem_QuantityReserved` (`[QuantityReserved] >= 0 AND [QuantityReserved] <= [QuantityTotal]`).
- Standalone `ReserveStockAsync`, `ReleaseStockAsync`, `ConsumeStockAsync`, `DecideRecommendationAsync`, `CreateDirectAllocationAsync`, `ResolveShortagesAsync`, and `DispatchService.UpdateStatusAsync` perform bounded concurrency retries (`3` attempts) and clear EF Core tracking (`ResetTrackingAsync`) between retries.

### 2.3 HITL & Critical-Action Governance
- Proposals (`POST /api/allocations/propose`) NEVER reserve inventory.
- Reservations occur ONLY upon HITL approval/modification (`POST /api/allocations/recommendations/{id}/decision`) or authorized direct/batch commit when no `Pending` `ResourceMatch` recommendation exists.
- Requests with `Priority == Critical`, `DeclaredPriority == Critical`, or `PriorityScore >= 80` require `EmergencyCoordinator` (`ApproveCriticalActions`) for allocation, HITL approval/rejection, direct allocation, batch commit, and dispatch release.

### 2.4 Dispatch Lifecycle & Failure Recovery
1. Approved allocation starts in `Allocated` (`QuantityReserved += qty`).
2. `POST /api/dispatches` creates `DispatchRecord` in `Scheduled`.
3. `PUT /api/dispatches/{id}/status` `{ "status": "in_transit" }` sets `DispatchedAtUtc` and marks allocation `Dispatched` (stock remains reserved).
4. **Delivery:** `{ "status": "delivered" }` atomically consumes reserved stock (`QuantityTotal -= qty`, `QuantityReserved -= qty`) and transitions allocation to `Delivered`. Parent `AssistanceRequest` becomes `Delivered` only if NO other active allocations remain, NO pending `ResourceMatch` proposal exists, and delivered quantity covers approved demand.
5. **Failure & Recovery:** `{ "status": "failed" }` releases reserved stock once (`QuantityReserved -= qty`), resets allocation to `Requested`, and escalates `AssistanceRequest` to `Escalated` if no active allocations remain. Recovery proceeds by re-proposing, direct allocation from another warehouse, or `POST /api/partner-requests/shortage`.

### 2.5 Logistics Summary Semantics
- All summary counts and totals run via unpaginated DB queries.
- **Mixed Units Protection:** When inventory contains multiple units (e.g., `kg` and `litre`), `hasMixedUnits` is `true` and scalar fields (`totalStockQuantity`, `totalReservedQuantity`, `totalAvailableQuantity`) return `0` rather than summing incompatible units; exact per-unit sums appear in `unitBreakdowns`.

---

## 3. Known Limitations & Required Team Coordination

1. **Startup Blocker Resolved (`CompositeAiProvider` & Swagger — Phase 6.1):**
   - **CompositeAiProvider DI:** Successfully resolved by registering an explicit factory lambda in `ReliefHub.Infrastructure/DependencyInjection.cs` that supplies `LlmAiProvider` and `RuleBasedAiProvider`. Verified by regression test `Infrastructure_CompositeAiProvider_ResolvesWithoutCircularDependency`.
   - **Swagger SchemaId Collision:** Resolved in `ReliefHub.Api/Program.cs` by configuring `c.CustomSchemaIds(type => type.FullName ?? type.Name)` to eliminate schema collision between `Requests.ShelterMatchDto` and `Shelters.ShelterMatchDto`. Verified with `GET /swagger/v1/swagger.json` returning 144 API paths (52 Module C routes).
2. **Centralized HITL Delegation (Module B):**
   - `POST /api/ai/recommendations/{id}/decision` (`AiDecisionService`) currently handles `Priority` and `Classification` only.
   - **Team Fix Required:** Update `AiDecisionService.MakeDecisionAsync` to delegate `AiRecommendationType.ResourceMatch` to `IAllocationService.DecideRecommendationAsync` (with policy adjustment if `ResourceManager` should also review non-critical resource matches via `/api/ai/...`). Meanwhile, `POST /api/allocations/recommendations/{id}/decision` enforces complete Module C HITL security.
3. **API Contract Mismatch on `POST /api/allocations/propose` (Shared Domain):**
   - `docs/api-contract.md` originally specified `{ "requestId": "..." }`, but `AssistanceRequest` has no `ResourceTypeId` or `RequestedQuantity` fields. Module C refuses to fabricate quantities from `HouseholdSize`, so `ProposeAllocationRequest` requires `{ requestId, resourceTypeId, requestedQuantity, unit? }`.
   - **Recommended Team Resolution:** Either add optional `RequestedResourceTypeId` & `RequestedQuantity` columns on `AssistanceRequest` (or a `RequestResourceItem` table) via a shared migration, or keep the current explicit request body in frontend + docs.
4. **Shared Enum & Entity Gaps (Shared Domain):**
   - `AllocationStatus` lacks `Approved` and `Cancelled`.
   - `RequestStatus` lacks `PartiallyAllocated`, `Shortage`, and `Cancelled`.
   - `InventoryItem` lacks `ExpiryDateUtc` (currently uses `IsPerishable` + `LastRestockedUtc` age heuristic).
   - `Warehouse` lacks `MaxCapacity` (currently uses active allocations count congestion proxy).
   - `ResourceType` lacks substitution/compatibility links (`SubstituteResourceType` alternatives are omitted rather than invented).
   - `Policies.ManagePartners` includes `SystemAdmin` (required for `OrganisationsController`), so `PartnerRequestsController` overrides with `[Authorize(Roles = "PartnerOfficer,EmergencyCoordinator")]` to honor Module C's stricter specification.

---

## 4. Remaining Frontend Integration Requirements

Without modifying frontend files during backend Phase 6, review of `frontend/web-app/` shows the following changes are needed when switching `USE_MOCK = false` in `frontend/web-app/lib/api/index.ts`:
1. **`lib/api/index.ts`:** Implement real `/api/proxy/*` calls for `getResources`, `getResourceDepots`, `getResourceAllocations`, `getPartnerRequests`, plus new mutations for `proposeAllocation`, `decideAllocationRecommendation`, `createAllocation`, `scheduleDispatch`, `updateDispatchStatus`, `createPartnerRequest`, `respondPartnerRequest`, and `getLogisticsSummary`.
2. **`app/resources/page.tsx`:** Replace client-side `setStock(...)` local mutation with React Query `useMutation` calling `POST /api/allocations` (and require an `AssistanceRequest` selection + `RowVersion` refresh via query invalidation).
3. **`app/partners/page.tsx`:** Replace local `setPartnerRequests(...)` state with `useMutation` calling `POST /api/partner-requests` (requiring `crisisEventId` and, for `resource_request`, `resourceTypeId` + `quantity`) and `PUT /api/partner-requests/{id}/respond`.
4. **Proposal UI:** Update allocation proposal client code to pass `{ requestId, resourceTypeId, requestedQuantity }` matching `ProposeAllocationRequest`.

---

## 5. Manual End-to-End Swagger / Postman Test Guide

*(Executable once the `CompositeAiProvider` DI registration fix is applied by the team)*

1. **Authenticate:** `POST /api/auth/login` with `{"email":"emergency_coordinator@reliefhub.org","password":"Demo@12345"}`. Copy `accessToken` into `Authorization: Bearer <token>`.
2. **Create Resource Type:** `POST /api/resource-types` -> `{"name":"Emergency Water Pack","category":"water","unit":"pack","isPerishable":false}` -> capture `resourceTypeId`.
3. **Create Warehouse:** `POST /api/warehouses` -> supply valid `organisationId` (from `GET /api/organisations`), `name`, `addressText`, `latitude`, `longitude` -> capture `warehouseId`.
4. **Add Inventory (100 units):** `POST /api/inventory` -> `{"resourceTypeId":"<id>","warehouseId":"<id>","quantityTotal":100,"reorderLevel":20}` -> capture `inventoryItemId` & `rowVersion`. Verify `Total=100, Reserved=0, Available=100`.
5. **Propose Allocation (60 units):** `POST /api/allocations/propose` -> `{"requestId":"<approved-request-id>","resourceTypeId":"<id>","requestedQuantity":60}` -> capture `aiRecommendationId`.
6. **Verify Pre-Approval Stock:** `GET /api/inventory/{inventoryItemId}` -> confirm `quantityReserved == 0`, `quantityAvailable == 100`.
7. **Approve Recommendation (HITL):** `POST /api/allocations/recommendations/{aiRecommendationId}/decision` -> `{"decision":"approve","reason":"Verified need"}` -> capture `allocations[0].id`.
8. **Verify Reserved Stock:** `GET /api/inventory/{inventoryItemId}` -> confirm `Total=100, Reserved=60, Available=40`.
9. **Schedule Dispatch:** `POST /api/dispatches` -> `{"resourceAllocationId":"<allocId>","vehicleDescription":"DMC Van-04","driverName":"Kamal","driverPhone":"+94771234567"}` -> capture `dispatchId`.
10. **Mark InTransit:** `PUT /api/dispatches/{dispatchId}/status` -> `{"status":"in_transit"}`. Verify stock stays `Total=100, Reserved=60, Available=40`.
11. **Complete Delivery:** `PUT /api/dispatches/{dispatchId}/status` -> `{"status":"delivered"}`.
12. **Verify Final Stock & Statuses:** `GET /api/inventory/{inventoryItemId}` -> `Total=40, Reserved=0, Available=40`. `GET /api/allocations/{allocId}` -> `delivered`. `GET /api/requests/{requestId}` -> `delivered`.
13. **Verify Summary & Audit:** `GET /api/logistics/summary` and `GET /api/admin/audit` -> confirm audit events (`ALLOCATION_PROPOSAL_CREATED`, `ALLOCATION_RECOMMENDATION_APPROVED`, `STOCK_RESERVED`, `DISPATCH_SCHEDULED`, `DISPATCH_STATUS_CHANGED`, `STOCK_CONSUMED`).
