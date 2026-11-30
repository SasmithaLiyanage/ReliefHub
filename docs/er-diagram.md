# ReliefHub Entity Relationship Diagram

```mermaid
erDiagram
	User {
		Guid Id PK
		string Email UK
		string FullName
		UserRole Role
		Guid OrganisationId FK
		bool IsActive
		DateTime CreatedAtUtc
	}
	Organisation {
		Guid Id PK
		string Name
		string Type
		string Country
		bool IsActive
	}
	RefreshToken {
		Guid Id PK
		Guid UserId FK
		string TokenHash UK
		DateTime CreatedAtUtc
		DateTime ExpiresAtUtc
	}
	AuditEvent {
		Guid Id PK
		Guid ActorUserId FK
		DateTime TimestampUtc
		string Action
		string EntityType
	}
	CrisisEvent {
		Guid Id PK
		string Name
		CrisisType Type
		Severity Severity
		CrisisStatus Status
		Guid CreatedByUserId FK
		DateTime CreatedAtUtc
	}
	OperationalArea {
		Guid Id PK
		Guid CrisisEventId FK
		string Name
		decimal CenterLatitude
		decimal CenterLongitude
		decimal RadiusKm
		Guid ManagedByOrganisationId FK
	}
	CrisisOrganisation {
		Guid CrisisEventId PK, FK
		Guid OrganisationId PK, FK
		string ParticipationRole
		DateTime JoinedAtUtc
	}
	Permission {
		Guid Id PK
		string Code UK
		string Description
	}
	RolePermission {
		UserRole Role PK
		Guid PermissionId PK, FK
	}
	HouseholdProfile {
		Guid Id PK
		Guid UserId FK, UK
		string HouseholdName
		int MemberCount
		decimal Latitude
		decimal Longitude
	}
	AssistanceRequest {
		Guid Id PK
		string ReferenceNumber UK
		Guid RequesterUserId FK
		Guid HouseholdProfileId FK
		Guid CrisisEventId FK
		Guid OperationalAreaId FK
		RequestCategory Category
		Urgency DeclaredUrgency
		RequestStatus Status
		byte RowVersion
		DateTime CreatedAtUtc
	}
	RequestEvidence {
		Guid Id PK
		Guid RequestId FK
		string OriginalFileName
		DateTime UploadedAtUtc
	}
	RequestHistory {
		Guid Id PK
		Guid RequestId FK
		RequestStatus FromStatus
		RequestStatus ToStatus
		Guid ChangedByUserId FK
		DateTime TimestampUtc
	}
	DuplicateCandidate {
		Guid Id PK
		Guid RequestId FK
		Guid CandidateRequestId FK
		decimal SimilarityScore
		DuplicateStatus Status
	}
	AssistanceFeedback {
		Guid Id PK
		Guid RequestId FK, UK
		int Rating
		DateTime CreatedAtUtc
	}
	AiRecommendation {
		Guid Id PK
		AiRecommendationType Type
		Guid TargetEntityId
		Guid RequestId FK
		decimal ConfidenceScore
		RecommendationStatus Status
		DateTime CreatedAtUtc
	}
	HumanDecision {
		Guid Id PK
		Guid AiRecommendationId FK
		DecisionType Decision
		Guid DecidedByUserId FK
		DateTime DecidedAtUtc
	}
	Shelter {
		Guid Id PK
		string Name
		Guid OrganisationId FK
		Guid OperationalAreaId FK
		decimal Latitude
		decimal Longitude
		int Capacity
		int CurrentOccupancy
		ShelterStatus Status
		byte RowVersion
	}
	ShelterFacility {
		Guid Id PK
		Guid ShelterId FK
		FacilityType Type
		bool IsAvailable
	}
	ShelterAllocation {
		Guid Id PK
		Guid ShelterId FK
		Guid HouseholdProfileId FK
		Guid RequestId FK
		int PeopleCount
		AllocationStatus Status
		Guid AiRecommendationId FK
		Guid AllocatedByUserId FK
	}
	ResourceType {
		Guid Id PK
		string Name UK
		ResourceCategory Category
		string Unit
		bool IsPerishable
	}
	Warehouse {
		Guid Id PK
		string Name
		Guid OrganisationId FK
		decimal Latitude
		decimal Longitude
		bool IsActive
	}
	InventoryItem {
		Guid Id PK
		Guid ResourceTypeId FK
		Guid WarehouseId FK
		decimal QuantityTotal
		decimal QuantityReserved
		decimal QuantityAvailable
		byte RowVersion
	}
	ResourceAllocation {
		Guid Id PK
		Guid RequestId FK
		Guid InventoryItemId FK
		decimal Quantity
		ResourceAllocationStatus Status
		Guid AlternativeOfAllocationId FK
		Guid AiRecommendationId FK
	}
	DispatchRecord {
		Guid Id PK
		Guid ResourceAllocationId FK
		DispatchStatus Status
		decimal RouteDistanceKm
		DateTime DispatchedAtUtc
	}
	PartnerResourceRequest {
		Guid Id PK
		Guid RequestingOrganisationId FK
		Guid PartnerOrganisationId FK
		Guid ResourceTypeId FK
		decimal Quantity
		PartnerRequestStatus Status
		Guid CrisisEventId FK
		Guid CreatedByUserId FK
	}
	Volunteer {
		Guid Id PK
		Guid UserId FK, UK
		string Phone
		decimal HomeLatitude
		decimal HomeLongitude
		VolunteerStatus Status
		bool IsVerified
	}
	Skill {
		Guid Id PK
		string Name UK
		string Category
	}
	VolunteerSkill {
		Guid VolunteerId PK, FK
		Guid SkillId PK, FK
		int Level
	}
	VolunteerAvailability {
		Guid Id PK
		Guid VolunteerId FK
		DateTime StartUtc
		DateTime EndUtc
	}
	VolunteerTask {
		Guid Id PK
		Guid CrisisEventId FK
		Guid OperationalAreaId FK
		Guid RequestId FK
		Guid RequiredSkillId FK
		string Title
		VolunteerTaskStatus Status
		DateTime StartsAtUtc
		DateTime EndsAtUtc
	}
	TaskAssignment {
		Guid Id PK
		Guid VolunteerTaskId FK
		Guid VolunteerId FK
		AssignmentStatus Status
		Guid AiRecommendationId FK
		decimal MatchScore
	}
	Donor {
		Guid Id PK
		Guid UserId FK
		Guid OrganisationId FK
		string DisplayName
		string Email
		bool IsAnonymous
	}
	Campaign {
		Guid Id PK
		string Name
		Guid CrisisEventId FK
		decimal TargetAmount
		string Currency
		CampaignStatus Status
		Guid CreatedByUserId FK
	}
	Donation {
		Guid Id PK
		Guid DonorId FK
		Guid CampaignId FK
		DonationType Type
		decimal Amount
		Guid ResourceTypeId FK
		DonationStatus Status
		string IdempotencyKey UK
	}
	DonationAllocation {
		Guid Id PK
		Guid DonationId FK
		Guid CrisisEventId FK
		Guid ResourceAllocationId FK
		decimal Amount
		Guid ApprovedByUserId FK
	}
	Expenditure {
		Guid Id PK
		Guid CampaignId FK
		decimal Amount
		string Category
		Guid RecordedByUserId FK
	}
	Notification {
		Guid Id PK
		Guid RecipientUserId FK
		NotificationChannel Channel
		Guid EventId
		NotificationStatus Status
		DateTime ScheduledAtUtc
	}
	EmergencyAnnouncement {
		Guid Id PK
		Guid CrisisEventId FK
		Guid OperationalAreaId FK
		string Title
		Severity Severity
		Guid CreatedByUserId FK
		Guid ApprovedByUserId FK
	}
	OutboxMessage {
		Guid Id PK
		string Type
		string IdempotencyKey UK
		DateTime OccurredAtUtc
		DateTime ProcessedAtUtc
	}
	ServiceArea {
		Guid Id PK
		Guid CrisisEventId FK
		string Name
		decimal CenterLatitude
		decimal CenterLongitude
		string Type
	}
	RouteCache {
		Guid Id PK
		decimal OriginLatitude
		decimal OriginLongitude
		decimal DestinationLatitude
		decimal DestinationLongitude
		decimal DistanceKm
		DateTime ExpiresAtUtc
	}
	KpiSnapshot {
		Guid Id PK
		Guid CrisisEventId FK
		DateTime CapturedAtUtc
		string MetricName
		decimal Value
	}

	Organisation ||--o{ User : employs
	User ||--o{ RefreshToken : owns
	User ||--o{ AuditEvent : creates
	User ||--o{ CrisisEvent : creates
	CrisisEvent ||--o{ OperationalArea : contains
	Organisation ||--o{ OperationalArea : manages
	CrisisEvent ||--o{ CrisisOrganisation : includes
	Organisation ||--o{ CrisisOrganisation : participates
	Permission ||--o{ RolePermission : grants
	User ||--o| HouseholdProfile : has
	User ||--o{ AssistanceRequest : submits
	HouseholdProfile ||--o{ AssistanceRequest : supports
	CrisisEvent ||--o{ AssistanceRequest : receives
	OperationalArea ||--o{ AssistanceRequest : locates
	AssistanceRequest ||--o{ RequestEvidence : has
	AssistanceRequest ||--o{ RequestHistory : records
	User ||--o{ RequestHistory : changes
	AssistanceRequest ||--o{ DuplicateCandidate : source
	AssistanceRequest ||--o{ DuplicateCandidate : candidate
	AssistanceRequest ||--o| AssistanceFeedback : receives
	AssistanceRequest ||--o{ AiRecommendation : informs
	AiRecommendation ||--o{ HumanDecision : receives
	User ||--o{ HumanDecision : decides

	Organisation ||--o{ Shelter : operates
	OperationalArea ||--o{ Shelter : contains
	User ||--o{ Shelter : manages
	Shelter ||--o{ ShelterFacility : provides
	Shelter ||--o{ ShelterAllocation : hosts
	HouseholdProfile ||--o{ ShelterAllocation : receives
	AssistanceRequest ||--o{ ShelterAllocation : relates
	AiRecommendation ||--o{ ShelterAllocation : recommends
	User ||--o{ ShelterAllocation : allocates
	ResourceType ||--o{ InventoryItem : defines
	Warehouse ||--o{ InventoryItem : stores
	Organisation ||--o{ Warehouse : operates
	AssistanceRequest ||--o{ ResourceAllocation : needs
	InventoryItem ||--o{ ResourceAllocation : supplies
	ResourceAllocation ||--o{ ResourceAllocation : alternatives
	AiRecommendation ||--o{ ResourceAllocation : recommends
	User ||--o{ ResourceAllocation : approves
	ResourceAllocation ||--o{ DispatchRecord : dispatched
	Organisation ||--o{ PartnerResourceRequest : requests
	Organisation ||--o{ PartnerResourceRequest : supplies
	ResourceType ||--o{ PartnerResourceRequest : describes
	CrisisEvent ||--o{ PartnerResourceRequest : relates
	User ||--o{ PartnerResourceRequest : creates
	User ||--o| Volunteer : profile
	Volunteer ||--o{ VolunteerSkill : has
	Skill ||--o{ VolunteerSkill : classifies
	Volunteer ||--o{ VolunteerAvailability : schedules
	CrisisEvent ||--o{ VolunteerTask : creates
	OperationalArea ||--o{ VolunteerTask : locates
	AssistanceRequest ||--o{ VolunteerTask : supports
	Skill ||--o{ VolunteerTask : requires
	VolunteerTask ||--o{ TaskAssignment : has
	Volunteer ||--o{ TaskAssignment : accepts
	AiRecommendation ||--o{ TaskAssignment : recommends

	User ||--o{ Donor : identifies
	Organisation ||--o{ Donor : represents
	CrisisEvent ||--o{ Campaign : funds
	User ||--o{ Campaign : creates
	Donor ||--o{ Donation : makes
	Campaign ||--o{ Donation : receives
	ResourceType ||--o{ Donation : describes
	Donation ||--o{ DonationAllocation : funds
	CrisisEvent ||--o{ DonationAllocation : supports
	ResourceAllocation ||--o{ DonationAllocation : links
	User ||--o{ DonationAllocation : approves
	Campaign ||--o{ Expenditure : records
	User ||--o{ Expenditure : records
	User ||--o{ Notification : receives
	CrisisEvent ||--o{ EmergencyAnnouncement : announces
	OperationalArea ||--o{ EmergencyAnnouncement : targets
	User ||--o{ EmergencyAnnouncement : creates
	User ||--o{ EmergencyAnnouncement : approves
	CrisisEvent ||--o{ ServiceArea : defines
	CrisisEvent ||--o{ KpiSnapshot : measures
```

## Notes

- Enum properties are persisted as strings with a maximum length of 40 characters.
- `InventoryItem.QuantityAvailable` is computed in the domain and is not persisted.
- Foreign keys use restrictive deletion by default; pure child rows use cascade where configured.
- Composite and filtered unique indexes are documented by `PK`/`UK` markers and enforced in the EF Core configurations.
