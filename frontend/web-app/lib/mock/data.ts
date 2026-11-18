// ============================================================
// ReliefHub — Mock Data for Development
// Realistic data for 3 Sri Lankan crisis events
// ============================================================

import type {
  CrisisEvent, AssistanceRequest, Shelter, Resource, ResourceDepot,
  ResourceAllocation, Volunteer, VolunteerTask, Donation, DonationCampaign,
  Communication, CommunicationTemplate, Organisation, PartnerRequest,
  AuditEvent, AppNotification, SystemService, KpiData, DemandForecast,
  AiRecommendation, HumanDecision, DuplicateFlag, Household, User,
  Priority, RequestStatus, RequestCategory,
} from '@/types';

// ─── Helper ────────────────────────────────────────────────

let _idCounter = 0;
function id(prefix: string) { return `${prefix}-${String(++_idCounter).padStart(3, '0')}`; }
function randomDate(daysBack: number) {
  const d = new Date();
  d.setDate(d.getDate() - Math.floor(Math.random() * daysBack));
  d.setHours(Math.floor(Math.random() * 24), Math.floor(Math.random() * 60));
  return d.toISOString();
}

// ─── Crisis Events ──────────────────────────────────────────

export const crisisEvents: CrisisEvent[] = [
  {
    id: 'crisis-001',
    name: 'Western Province Floods 2026',
    type: 'flood',
    description: 'Severe flooding affecting Colombo, Gampaha, and Kalutara districts following heavy monsoon rains.',
    location: { lat: 6.9271, lng: 79.8612, address: 'Colombo', district: 'Colombo', province: 'Western' },
    operationalArea: {
      type: 'polygon',
      coordinates: [
        { lat: 7.1, lng: 79.75 },
        { lat: 7.1, lng: 80.0 },
        { lat: 6.7, lng: 80.0 },
        { lat: 6.7, lng: 79.75 },
      ],
    },
    startDate: '2026-10-20T06:00:00Z',
    isActive: true,
    affectedPopulation: 125000,
    totalRequests: 42,
    resolvedRequests: 18,
  },
  {
    id: 'crisis-002',
    name: 'Sabaragamuwa Landslide',
    type: 'landslide',
    description: 'Multiple landslides in Ratnapura and Kegalle districts triggered by prolonged rainfall.',
    location: { lat: 6.6828, lng: 80.3992, address: 'Ratnapura', district: 'Ratnapura', province: 'Sabaragamuwa' },
    operationalArea: {
      type: 'circle',
      center: { lat: 6.6828, lng: 80.3992 },
      radiusKm: 35,
    },
    startDate: '2026-10-25T14:00:00Z',
    isActive: true,
    affectedPopulation: 32000,
    totalRequests: 12,
    resolvedRequests: 4,
  },
  {
    id: 'crisis-003',
    name: 'Batticaloa Earthquake',
    type: 'earthquake',
    description: 'Moderate earthquake (5.2 magnitude) affecting Batticaloa and Ampara districts in the Eastern Province.',
    location: { lat: 7.7310, lng: 81.6747, address: 'Batticaloa', district: 'Batticaloa', province: 'Eastern' },
    operationalArea: {
      type: 'circle',
      center: { lat: 7.7310, lng: 81.6747 },
      radiusKm: 50,
    },
    startDate: '2026-10-28T02:30:00Z',
    isActive: true,
    affectedPopulation: 45000,
    totalRequests: 8,
    resolvedRequests: 2,
  },
];

// ─── Shelters ───────────────────────────────────────────────

export const shelters: Shelter[] = [
  {
    id: 'shelter-001', name: 'Maligawatta Community Hall', crisisEventId: 'crisis-001',
    location: { lat: 6.9380, lng: 79.8730, address: 'Maligawatta Rd, Colombo 10', district: 'Colombo' },
    totalCapacity: 200, currentOccupancy: 156,
    facilities: ['Beds', 'Kitchen', 'Toilets', 'First Aid', 'Generator'],
    accessibilityFeatures: ['Wheelchair ramp', 'Ground floor access'],
    services: ['Meals 3x daily', 'Medical checkups', 'Child care'],
    contactPerson: 'Saman Kumara', contactPhone: '+94 11 234 5678', isActive: true,
  },
  {
    id: 'shelter-002', name: 'Kelaniya Temple Grounds', crisisEventId: 'crisis-001',
    location: { lat: 6.9537, lng: 79.9194, address: 'Kelaniya Raja Maha Viharaya', district: 'Gampaha' },
    totalCapacity: 350, currentOccupancy: 289,
    facilities: ['Tents', 'Water tanks', 'Toilets', 'Cooking area', 'Mobile clinic'],
    accessibilityFeatures: ['Flat terrain', 'Assisted walking paths'],
    services: ['Meals 2x daily', 'Psychosocial support', 'Child education tent'],
    contactPerson: 'Ruwan Bandara', contactPhone: '+94 11 345 6789', isActive: true,
  },
  {
    id: 'shelter-003', name: 'Kaduwela Municipal Sports Complex', crisisEventId: 'crisis-001',
    location: { lat: 6.9310, lng: 79.9835, address: 'Kaduwela Town', district: 'Colombo' },
    totalCapacity: 500, currentOccupancy: 412,
    facilities: ['Indoor halls', 'Showers', 'Toilets', 'Kitchen', 'Medical room', 'Generator'],
    accessibilityFeatures: ['Wheelchair accessible', 'Elevator', 'Braille signage'],
    services: ['Meals 3x daily', 'Medical care', 'Legal aid', 'Child care', 'Laundry'],
    contactPerson: 'Nimal Jayasekera', contactPhone: '+94 11 456 7890', isActive: true,
  },
  {
    id: 'shelter-004', name: 'Ratnapura District School', crisisEventId: 'crisis-002',
    location: { lat: 6.6920, lng: 80.3950, address: 'Central Ratnapura', district: 'Ratnapura' },
    totalCapacity: 150, currentOccupancy: 98,
    facilities: ['Classrooms', 'Kitchen', 'Toilets', 'Playground'],
    accessibilityFeatures: ['Ground floor rooms'],
    services: ['Meals 2x daily', 'First aid'],
    contactPerson: 'Pradeep Silva', contactPhone: '+94 45 222 3344', isActive: true,
  },
  {
    id: 'shelter-005', name: 'Batticaloa Community Centre', crisisEventId: 'crisis-003',
    location: { lat: 7.7250, lng: 81.6900, address: 'Batticaloa Town', district: 'Batticaloa' },
    totalCapacity: 250, currentOccupancy: 134,
    facilities: ['Hall', 'Kitchen', 'Toilets', 'Generator', 'Water supply'],
    accessibilityFeatures: ['Ramp access', 'Wide doorways'],
    services: ['Meals 3x daily', 'Medical support', 'Translation services'],
    contactPerson: 'Thilak Rajapakse', contactPhone: '+94 65 333 4455', isActive: true,
  },
];

// ─── Resource Depots ────────────────────────────────────────

export const resourceDepots: ResourceDepot[] = [
  { id: 'depot-001', name: 'Colombo Central Depot', location: { lat: 6.9271, lng: 79.8612, address: 'Colombo Fort' }, crisisEventId: 'crisis-001', totalItems: 15000 },
  { id: 'depot-002', name: 'Gampaha Distribution Centre', location: { lat: 7.0840, lng: 80.0098, address: 'Gampaha Town' }, crisisEventId: 'crisis-001', totalItems: 8500 },
  { id: 'depot-003', name: 'Ratnapura Supply Point', location: { lat: 6.6828, lng: 80.3992, address: 'Ratnapura' }, crisisEventId: 'crisis-002', totalItems: 4200 },
  { id: 'depot-004', name: 'Batticaloa Field Depot', location: { lat: 7.7310, lng: 81.6747, address: 'Batticaloa' }, crisisEventId: 'crisis-003', totalItems: 3800 },
];

// ─── Resources ──────────────────────────────────────────────

export const resources: Resource[] = [
  { id: 'res-001', name: 'Rice (25kg bags)', type: 'food', depotId: 'depot-001', depotName: 'Colombo Central Depot', depotLocation: { lat: 6.9271, lng: 79.8612 }, totalQuantity: 2000, allocatedQuantity: 1400, availableQuantity: 600, reorderLevel: 500, unit: 'bags', lastRestocked: '2026-10-30T10:00:00Z', crisisEventId: 'crisis-001' },
  { id: 'res-002', name: 'Drinking Water (5L)', type: 'water', depotId: 'depot-001', depotName: 'Colombo Central Depot', depotLocation: { lat: 6.9271, lng: 79.8612 }, totalQuantity: 5000, allocatedQuantity: 3800, availableQuantity: 1200, reorderLevel: 1000, unit: 'bottles', lastRestocked: '2026-10-31T08:00:00Z', crisisEventId: 'crisis-001' },
  { id: 'res-003', name: 'First Aid Kits', type: 'medicine', depotId: 'depot-001', depotName: 'Colombo Central Depot', depotLocation: { lat: 6.9271, lng: 79.8612 }, totalQuantity: 500, allocatedQuantity: 380, availableQuantity: 120, reorderLevel: 100, unit: 'kits', lastRestocked: '2026-10-29T14:00:00Z', crisisEventId: 'crisis-001' },
  { id: 'res-004', name: 'Emergency Blankets', type: 'blankets', depotId: 'depot-002', depotName: 'Gampaha Distribution Centre', depotLocation: { lat: 7.0840, lng: 80.0098 }, totalQuantity: 3000, allocatedQuantity: 2100, availableQuantity: 900, reorderLevel: 800, unit: 'pieces', lastRestocked: '2026-10-30T12:00:00Z', crisisEventId: 'crisis-001' },
  { id: 'res-005', name: 'Family Tents (4-person)', type: 'tents', depotId: 'depot-002', depotName: 'Gampaha Distribution Centre', depotLocation: { lat: 7.0840, lng: 80.0098 }, totalQuantity: 400, allocatedQuantity: 350, availableQuantity: 50, reorderLevel: 100, unit: 'units', lastRestocked: '2026-10-28T16:00:00Z', crisisEventId: 'crisis-001' },
  { id: 'res-006', name: 'Rice (25kg bags)', type: 'food', depotId: 'depot-003', depotName: 'Ratnapura Supply Point', depotLocation: { lat: 6.6828, lng: 80.3992 }, totalQuantity: 800, allocatedQuantity: 500, availableQuantity: 300, reorderLevel: 200, unit: 'bags', lastRestocked: '2026-10-29T10:00:00Z', crisisEventId: 'crisis-002' },
  { id: 'res-007', name: 'Medical Supplies', type: 'medicine', depotId: 'depot-003', depotName: 'Ratnapura Supply Point', depotLocation: { lat: 6.6828, lng: 80.3992 }, totalQuantity: 200, allocatedQuantity: 150, availableQuantity: 50, reorderLevel: 80, unit: 'boxes', lastRestocked: '2026-10-30T09:00:00Z', crisisEventId: 'crisis-002' },
  { id: 'res-008', name: 'Drinking Water (5L)', type: 'water', depotId: 'depot-004', depotName: 'Batticaloa Field Depot', depotLocation: { lat: 7.7310, lng: 81.6747 }, totalQuantity: 2000, allocatedQuantity: 800, availableQuantity: 1200, reorderLevel: 500, unit: 'bottles', lastRestocked: '2026-10-31T06:00:00Z', crisisEventId: 'crisis-003' },
  { id: 'res-009', name: 'Emergency Tarpaulins', type: 'tents', depotId: 'depot-004', depotName: 'Batticaloa Field Depot', depotLocation: { lat: 7.7310, lng: 81.6747 }, totalQuantity: 600, allocatedQuantity: 200, availableQuantity: 400, reorderLevel: 150, unit: 'sheets', lastRestocked: '2026-10-30T14:00:00Z', crisisEventId: 'crisis-003' },
  { id: 'res-010', name: 'Clothing Packs', type: 'clothing', depotId: 'depot-001', depotName: 'Colombo Central Depot', depotLocation: { lat: 6.9271, lng: 79.8612 }, totalQuantity: 1500, allocatedQuantity: 900, availableQuantity: 600, reorderLevel: 400, unit: 'packs', lastRestocked: '2026-10-29T11:00:00Z', crisisEventId: 'crisis-001' },
];

// ─── Assistance Requests (60 requests) ──────────────────────

const requestTemplates: Array<{
  cat: RequestCategory; title: string; desc: string; priority: Priority;
}> = [
  { cat: 'food', title: 'Family of 6 needs emergency food supplies', desc: 'We have been without food for 2 days. 4 children including a 6-month-old infant. Our house was completely flooded and all stored food was destroyed.', priority: 'critical' },
  { cat: 'water', title: 'Clean drinking water urgently needed', desc: 'Our well has been contaminated by floodwater. 12 families in our area have no access to clean water.', priority: 'critical' },
  { cat: 'medical', title: 'Elderly person requires medication', desc: 'My grandmother (78) has diabetes and hypertension. Her medications were lost in the flood. She needs insulin and blood pressure medication urgently.', priority: 'critical' },
  { cat: 'shelter', title: 'Homeless family seeking temporary shelter', desc: 'Our home collapsed due to flooding. Family of 5 with 2 small children currently staying under a roadside shelter. Need safe accommodation.', priority: 'critical' },
  { cat: 'medical', title: 'Child with breathing difficulties', desc: '4-year-old daughter having difficulty breathing after exposure to contaminated water. Need medical attention immediately.', priority: 'critical' },
  { cat: 'food', title: 'Need baby formula and diapers', desc: 'I have a 3-month-old baby and have run out of formula. No shops are open in our area. Also need diapers urgently.', priority: 'high' },
  { cat: 'water', title: 'Water purification tablets needed', desc: 'Our community of 50 families is using river water. Need purification tablets to prevent waterborne diseases.', priority: 'high' },
  { cat: 'shelter', title: 'Roof damaged, need tarpaulins', desc: 'Strong winds damaged our roof. Rain is coming in and we have elderly parents. Need tarpaulins or temporary roofing material.', priority: 'high' },
  { cat: 'clothing', title: 'Clothing for children', desc: 'Three children (ages 3, 7, 11) lost all clothing in the flood. Need basic clothing and school uniforms.', priority: 'medium' },
  { cat: 'sanitation', title: 'Sanitation supplies needed', desc: 'Toilet facilities are not working after flooding. Need portable sanitation supplies for a community of 30 families.', priority: 'high' },
  { cat: 'medical', title: 'Pregnant woman needs prenatal checkup', desc: '7 months pregnant and haven\'t been able to reach the hospital. Need prenatal care and vitamins.', priority: 'high' },
  { cat: 'food', title: 'Community kitchen supplies needed', desc: 'We are running a community kitchen serving 200 displaced people. Running low on rice, lentils, and cooking gas.', priority: 'high' },
  { cat: 'transport', title: 'Need transport to hospital', desc: 'Father had a heart attack. Roads are flooded and ambulance cannot reach us. Need emergency transport.', priority: 'critical' },
  { cat: 'psychosocial', title: 'Children showing signs of trauma', desc: 'Several children in our shelter are not eating or sleeping. They seem traumatized. Need counseling support.', priority: 'medium' },
  { cat: 'education', title: 'School supplies for displaced children', desc: '15 children in our area haven\'t been to school in 2 weeks. Need books, stationery, and a temporary learning space.', priority: 'low' },
  { cat: 'food', title: 'Special dietary needs - celiac patient', desc: 'Family member has celiac disease. Most relief food contains gluten. Need gluten-free food options.', priority: 'medium' },
  { cat: 'shelter', title: 'Need safe shelter for disabled person', desc: 'Wheelchair-bound family member. Current shelter is not accessible. Need wheelchair-accessible accommodation.', priority: 'high' },
  { cat: 'water', title: 'Well cleaning supplies needed', desc: 'Floodwater has receded but our well is contaminated. Need bleach and well-cleaning equipment.', priority: 'medium' },
  { cat: 'medical', title: 'Wound care supplies needed', desc: 'Several people in our community have minor cuts and wounds from debris. Need antiseptic and bandages.', priority: 'medium' },
  { cat: 'other', title: 'Generator needed for medical equipment', desc: 'Power has been out for 5 days. A family member requires a CPAP machine at night. Need a small generator.', priority: 'high' },
];

const colomboLocations = [
  { lat: 6.9271, lng: 79.8612, address: 'Colombo Fort', district: 'Colombo' },
  { lat: 6.9147, lng: 79.8627, address: 'Slave Island, Colombo 2', district: 'Colombo' },
  { lat: 6.9344, lng: 79.8428, address: 'Pettah, Colombo 11', district: 'Colombo' },
  { lat: 6.9040, lng: 79.8713, address: 'Bambalapitiya, Colombo 4', district: 'Colombo' },
  { lat: 6.8880, lng: 79.8611, address: 'Wellawatte, Colombo 6', district: 'Colombo' },
  { lat: 6.9497, lng: 79.8605, address: 'Kotahena, Colombo 13', district: 'Colombo' },
  { lat: 6.9356, lng: 79.8772, address: 'Maligawatta, Colombo 10', district: 'Colombo' },
  { lat: 6.9167, lng: 79.8878, address: 'Kirulapone, Colombo 5', district: 'Colombo' },
  { lat: 6.9535, lng: 79.9195, address: 'Kelaniya', district: 'Gampaha' },
  { lat: 6.9802, lng: 79.9404, address: 'Kadawatha', district: 'Gampaha' },
  { lat: 7.0840, lng: 80.0098, address: 'Gampaha Town', district: 'Gampaha' },
  { lat: 6.9611, lng: 79.8997, address: 'Peliyagoda', district: 'Gampaha' },
  { lat: 6.8419, lng: 79.9962, address: 'Homagama', district: 'Colombo' },
  { lat: 6.8018, lng: 79.9489, address: 'Piliyandala', district: 'Colombo' },
  { lat: 6.9310, lng: 79.9835, address: 'Kaduwela', district: 'Colombo' },
  { lat: 6.7850, lng: 79.8889, address: 'Moratuwa', district: 'Colombo' },
  { lat: 6.7350, lng: 79.9050, address: 'Panadura', district: 'Kalutara' },
  { lat: 6.5856, lng: 79.9620, address: 'Kalutara', district: 'Kalutara' },
  { lat: 6.6310, lng: 80.0540, address: 'Bandaragama', district: 'Kalutara' },
  { lat: 6.8950, lng: 79.9230, address: 'Malabe', district: 'Colombo' },
];

const ratnapuraLocations = [
  { lat: 6.6828, lng: 80.3992, address: 'Ratnapura Town', district: 'Ratnapura' },
  { lat: 6.7120, lng: 80.3850, address: 'Eheliyagoda', district: 'Ratnapura' },
  { lat: 6.6500, lng: 80.4200, address: 'Kuruwita', district: 'Ratnapura' },
  { lat: 6.7400, lng: 80.3600, address: 'Kiriella', district: 'Ratnapura' },
  { lat: 7.2500, lng: 80.3500, address: 'Kegalle Town', district: 'Kegalle' },
  { lat: 7.1920, lng: 80.3680, address: 'Mawanella', district: 'Kegalle' },
];

const batticaloaLocations = [
  { lat: 7.7310, lng: 81.6747, address: 'Batticaloa Town', district: 'Batticaloa' },
  { lat: 7.7580, lng: 81.6920, address: 'Kaluwanchikudy', district: 'Batticaloa' },
  { lat: 7.5130, lng: 81.7880, address: 'Kalmunai', district: 'Ampara' },
  { lat: 7.3650, lng: 81.8290, address: 'Ampara Town', district: 'Ampara' },
];

const statuses: RequestStatus[] = ['submitted', 'under_review', 'verified', 'approved', 'allocated', 'dispatched', 'delivered', 'closed', 'escalated'];

function makeRequest(index: number): AssistanceRequest {
  const template = requestTemplates[index % requestTemplates.length];
  let loc;
  let crisisId;

  if (index < 40) {
    loc = colomboLocations[index % colomboLocations.length];
    crisisId = 'crisis-001';
  } else if (index < 52) {
    loc = ratnapuraLocations[(index - 40) % ratnapuraLocations.length];
    crisisId = 'crisis-002';
  } else {
    loc = batticaloaLocations[(index - 52) % batticaloaLocations.length];
    crisisId = 'crisis-003';
  }

  // Add some jitter to coordinates
  const jitter = () => (Math.random() - 0.5) * 0.02;
  const status = statuses[Math.min(index % statuses.length, statuses.length - 1)];
  const urgency = template.priority === 'critical' ? 85 + Math.floor(Math.random() * 15) :
                  template.priority === 'high' ? 60 + Math.floor(Math.random() * 25) :
                  template.priority === 'medium' ? 35 + Math.floor(Math.random() * 25) :
                  10 + Math.floor(Math.random() * 25);
  const confidence = 70 + Math.floor(Math.random() * 28);
  const reqId = `REQ-${String(index + 1).padStart(4, '0')}`;
  const createdAt = randomDate(10);

  const request: AssistanceRequest = {
    id: reqId,
    crisisEventId: crisisId,
    citizenId: `citizen-${String(index + 1).padStart(3, '0')}`,
    citizenName: sriLankanNames[index % sriLankanNames.length],
    category: template.cat,
    priority: template.priority,
    urgencyScore: urgency,
    status,
    title: template.title,
    description: template.desc,
    location: { lat: loc.lat + jitter(), lng: loc.lng + jitter(), address: loc.address, district: loc.district },
    evidence: index % 3 === 0 ? [
      { id: `ev-${reqId}-1`, type: 'image', url: '/placeholder-evidence.jpg', thumbnailUrl: '/placeholder-evidence-thumb.jpg', description: 'Photo of damage', uploadedAt: createdAt },
    ] : [],
    householdSize: 2 + Math.floor(Math.random() * 6),
    specialNeeds: index % 5 === 0 ? ['Wheelchair user', 'Elderly care'] : index % 7 === 0 ? ['Infant nutrition'] : undefined,
    statusHistory: [
      { status: 'submitted', timestamp: createdAt, userId: `citizen-${String(index + 1).padStart(3, '0')}`, userName: sriLankanNames[index % sriLankanNames.length] },
      ...(status !== 'submitted' ? [{ status: 'under_review' as RequestStatus, timestamp: new Date(new Date(createdAt).getTime() + 3600000).toISOString(), userId: 'user-cm-001', userName: 'Dilani Fernando', note: 'Case assigned for review' }] : []),
    ],
    createdAt,
    updatedAt: new Date(new Date(createdAt).getTime() + 7200000).toISOString(),
    aiRecommendation: {
      id: `ai-rec-${reqId}`,
      requestId: reqId,
      recommendedPriority: template.priority,
      urgencyScore: urgency,
      confidence,
      rationale: [
        `Household size of ${2 + Math.floor(Math.random() * 6)} indicates ${template.priority} need for ${template.cat}`,
        `Location in ${loc.district} district is within active crisis zone`,
        template.priority === 'critical' ? 'Immediate life-threatening conditions detected' : 'Non-life-threatening but time-sensitive situation',
        `${confidence}% confidence based on similar past cases in the region`,
      ],
      suggestedResources: [{
        resourceId: 'res-001', resourceName: 'Rice (25kg bags)', depotId: 'depot-001',
        depotName: 'Colombo Central Depot', quantity: 2, distance: 3.5 + Math.random() * 10,
        estimatedDeliveryMins: 30 + Math.floor(Math.random() * 90),
        constraints: {
          distance: { value: 3.5, met: true, label: 'Within 15km radius' },
          stock: { value: 600, met: true, label: 'Sufficient stock available' },
        },
      }],
      suggestedShelter: index % 4 === 0 ? {
        shelterId: 'shelter-001', shelterName: 'Maligawatta Community Hall',
        distance: 2.1, suitabilityScore: 85, availableCapacity: 44,
        constraints: {
          distance: { value: 2.1, met: true, label: 'Within 5km' },
          capacity: { value: 44, met: true, label: 'Space available' },
          accessibility: { value: true, met: true, label: 'Wheelchair accessible' },
        },
      } : undefined,
      createdAt,
      modelVersion: 'reliefhub-ai-v2.1',
    },
    duplicateFlags: index % 12 === 0 ? [{
      id: `dup-${reqId}`,
      requestId: reqId,
      duplicateRequestId: `REQ-${String((index + 3) % 60 + 1).padStart(4, '0')}`,
      similarity: 72 + Math.floor(Math.random() * 20),
      matchedFields: ['location', 'category', 'description'],
      status: 'pending',
    }] : undefined,
  };

  return request;
}

const sriLankanNames = [
  'Kumara Perera', 'Nimali Silva', 'Saman Jayawardena', 'Chandrika Bandara',
  'Rohan Fernando', 'Mala Wickremasinghe', 'Ajith Gunawardena', 'Sriyani Herath',
  'Nuwan Dissanayake', 'Kamala Rajapaksa', 'Thisara Weerasinghe', 'Padma Senanayake',
  'Lahiru Karunaratne', 'Renuka Samarawickrama', 'Dinesh Munasinghe', 'Gayathri Liyanage',
  'Pradeep Amarasinghe', 'Sumithra Wijesinghe', 'Kasun Madushanka', 'Anusha Ranatunga',
  'Mahesh Pathirana', 'Nilanthi Kumaratunga', 'Chaminda Vaas', 'Sachini de Mel',
  'Buddhika Weerakoon', 'Harshini Tillakaratne', 'Janaka Ratnayake', 'Niranjala Mendis',
  'Thilaka Nandasiri', 'Deepika Samaranayake', 'Asanka Gunasekara', 'Ramani Fonseka',
  'Tharindu Madushan', 'Vishaka Abeyratne', 'Isuru Udayanga', 'Chathurika Jayasuriya',
  'Damith Wickremaratne', 'Sanduni Mallikarachchi', 'Chathura Atapattu', 'Nelum Jayathilaka',
  'Ruwan Kalpage', 'Hasanthi Karunadasa', 'Heshan Wijeratne', 'Nadeeka Gunathilaka',
  'Sampath Dias', 'Ruwanthika de Alwis', 'Manoj Abeysinghe', 'Sewwandi Kulathunga',
  'Lakmal Paranawithana', 'Chamari Atapattu', 'Dhananjaya Cooray', 'Hiruni Jayasinghe',
  'Supun Warnakulasuriya', 'Dilhani Ekanayake', 'Kavinda Abeysekara', 'Tharushi Pieris',
  'Nipun Vidanagamage', 'Lakmini Rathnayake', 'Indika Gallage', 'Manori Gamage',
];

export const assistanceRequests: AssistanceRequest[] = Array.from({ length: 60 }, (_, i) => makeRequest(i));

// ─── Resource Allocations ───────────────────────────────────

export const resourceAllocations: ResourceAllocation[] = [
  { id: 'alloc-001', resourceId: 'res-001', resourceName: 'Rice (25kg bags)', requestId: 'REQ-0001', quantity: 3, status: 'delivered', allocatedBy: 'Rajitha Bandara', allocatedAt: '2026-10-28T10:00:00Z', dispatchedAt: '2026-10-28T12:00:00Z', deliveredAt: '2026-10-28T16:00:00Z' },
  { id: 'alloc-002', resourceId: 'res-002', resourceName: 'Drinking Water (5L)', requestId: 'REQ-0002', quantity: 20, status: 'dispatched', allocatedBy: 'Rajitha Bandara', allocatedAt: '2026-10-29T08:00:00Z', dispatchedAt: '2026-10-29T10:00:00Z' },
  { id: 'alloc-003', resourceId: 'res-003', resourceName: 'First Aid Kits', requestId: 'REQ-0003', quantity: 2, status: 'allocated', allocatedBy: 'Rajitha Bandara', allocatedAt: '2026-10-30T09:00:00Z' },
  { id: 'alloc-004', resourceId: 'res-005', resourceName: 'Family Tents (4-person)', requestId: 'REQ-0004', quantity: 1, status: 'requested', allocatedBy: 'Rajitha Bandara', allocatedAt: '2026-10-31T07:00:00Z' },
  { id: 'alloc-005', resourceId: 'res-004', resourceName: 'Emergency Blankets', requestId: 'REQ-0006', quantity: 5, status: 'delivered', allocatedBy: 'Rajitha Bandara', allocatedAt: '2026-10-28T14:00:00Z', dispatchedAt: '2026-10-28T16:00:00Z', deliveredAt: '2026-10-29T08:00:00Z' },
  { id: 'alloc-006', resourceId: 'res-001', resourceName: 'Rice (25kg bags)', requestId: 'REQ-0012', quantity: 10, status: 'dispatched', allocatedBy: 'Rajitha Bandara', allocatedAt: '2026-10-30T11:00:00Z', dispatchedAt: '2026-10-30T14:00:00Z' },
  { id: 'alloc-007', resourceId: 'res-007', resourceName: 'Medical Supplies', requestId: 'REQ-0041', quantity: 5, status: 'allocated', allocatedBy: 'Rajitha Bandara', allocatedAt: '2026-10-31T08:00:00Z' },
  { id: 'alloc-008', resourceId: 'res-008', resourceName: 'Drinking Water (5L)', requestId: 'REQ-0053', quantity: 30, status: 'requested', allocatedBy: 'Rajitha Bandara', allocatedAt: '2026-10-31T10:00:00Z' },
];

// ─── Volunteers ─────────────────────────────────────────────

export const volunteers: Volunteer[] = [
  { id: 'vol-001', name: 'Kasun Madushanka', email: 'kasun@vol.lk', phone: '+94 77 111 2233', location: { lat: 6.9350, lng: 79.8700 }, skills: ['First Aid', 'Driving', 'Cooking'], availability: [{ dayOfWeek: 1, startTime: '08:00', endTime: '18:00' }], status: 'on_task', verificationStatus: 'verified', currentTaskId: 'task-001', completedTasks: 12, rating: 4.8, crisisEventId: 'crisis-001' },
  { id: 'vol-002', name: 'Sachini de Mel', email: 'sachini@vol.lk', phone: '+94 77 222 3344', location: { lat: 6.9500, lng: 79.9100 }, skills: ['Translation', 'Counseling', 'First Aid'], availability: [{ dayOfWeek: 1, startTime: '09:00', endTime: '17:00' }], status: 'available', verificationStatus: 'verified', completedTasks: 8, rating: 4.9, crisisEventId: 'crisis-001' },
  { id: 'vol-003', name: 'Tharindu Madushan', email: 'tharindu@vol.lk', phone: '+94 77 333 4455', location: { lat: 6.9100, lng: 79.8800 }, skills: ['Driving', 'Heavy Lifting', 'Construction'], availability: [{ dayOfWeek: 1, startTime: '06:00', endTime: '20:00' }], status: 'available', verificationStatus: 'verified', completedTasks: 15, rating: 4.7, crisisEventId: 'crisis-001' },
  { id: 'vol-004', name: 'Dilhani Ekanayake', email: 'dilhani@vol.lk', phone: '+94 77 444 5566', location: { lat: 6.6900, lng: 80.4000 }, skills: ['Nursing', 'First Aid', 'Child Care'], availability: [{ dayOfWeek: 1, startTime: '08:00', endTime: '16:00' }], status: 'on_task', verificationStatus: 'verified', currentTaskId: 'task-002', completedTasks: 6, rating: 4.6, crisisEventId: 'crisis-002' },
  { id: 'vol-005', name: 'Supun Warnakulasuriya', email: 'supun@vol.lk', phone: '+94 77 555 6677', location: { lat: 7.7400, lng: 81.6800 }, skills: ['Translation (Tamil)', 'Logistics', 'Cooking'], availability: [{ dayOfWeek: 1, startTime: '07:00', endTime: '19:00' }], status: 'available', verificationStatus: 'verified', completedTasks: 4, rating: 4.5, crisisEventId: 'crisis-003' },
  { id: 'vol-006', name: 'Hiruni Jayasinghe', email: 'hiruni@vol.lk', phone: '+94 77 666 7788', location: { lat: 6.9600, lng: 79.8500 }, skills: ['Medical', 'Counseling'], availability: [{ dayOfWeek: 1, startTime: '10:00', endTime: '18:00' }], status: 'unavailable', verificationStatus: 'pending', completedTasks: 0, rating: 0, crisisEventId: 'crisis-001' },
  { id: 'vol-007', name: 'Nipun Vidanagamage', email: 'nipun@vol.lk', phone: '+94 77 777 8899', location: { lat: 6.9000, lng: 79.9200 }, skills: ['IT Support', 'Data Entry', 'Photography'], availability: [{ dayOfWeek: 6, startTime: '08:00', endTime: '17:00' }], status: 'available', verificationStatus: 'verified', completedTasks: 3, rating: 4.4, crisisEventId: 'crisis-001' },
  { id: 'vol-008', name: 'Lakmini Rathnayake', email: 'lakmini@vol.lk', phone: '+94 77 888 9900', location: { lat: 7.0800, lng: 80.0100 }, skills: ['Teaching', 'Child Care', 'Sinhala'], availability: [{ dayOfWeek: 1, startTime: '09:00', endTime: '15:00' }], status: 'available', verificationStatus: 'verified', completedTasks: 7, rating: 4.8, crisisEventId: 'crisis-001' },
];

// ─── Volunteer Tasks ────────────────────────────────────────

export const volunteerTasks: VolunteerTask[] = [
  { id: 'task-001', volunteerId: 'vol-001', volunteerName: 'Kasun Madushanka', requestId: 'REQ-0001', title: 'Deliver food supplies to Maligawatta', description: 'Deliver 3 bags of rice and water to the Perera family', location: { lat: 6.9356, lng: 79.8772 }, status: 'in_progress', assignedAt: '2026-10-31T08:00:00Z', acceptedAt: '2026-10-31T08:15:00Z' },
  { id: 'task-002', volunteerId: 'vol-004', volunteerName: 'Dilhani Ekanayake', requestId: 'REQ-0041', title: 'Medical assistance at Ratnapura School shelter', description: 'Provide first aid and basic medical care at the shelter', location: { lat: 6.6920, lng: 80.3950 }, status: 'in_progress', assignedAt: '2026-10-31T07:00:00Z', acceptedAt: '2026-10-31T07:30:00Z' },
  { id: 'task-003', volunteerId: 'vol-003', volunteerName: 'Tharindu Madushan', title: 'Transport supplies from Colombo Depot to Kelaniya Shelter', description: 'Load and transport 50 blankets and 20 food packs', location: { lat: 6.9537, lng: 79.9194 }, status: 'completed', assignedAt: '2026-10-30T06:00:00Z', acceptedAt: '2026-10-30T06:10:00Z', completedAt: '2026-10-30T12:00:00Z' },
];

// ─── Donations & Campaigns ──────────────────────────────────

export const donationCampaigns: DonationCampaign[] = [
  { id: 'campaign-001', name: 'Flood Relief Fund 2026', description: 'Emergency fund for Western Province flood victims', goalAmount: 50000000, raisedAmount: 32500000, donorCount: 1245, startDate: '2026-10-21T00:00:00Z', isActive: true, crisisEventId: 'crisis-001' },
  { id: 'campaign-002', name: 'Landslide Recovery Support', description: 'Supporting families affected by Sabaragamuwa landslides', goalAmount: 20000000, raisedAmount: 8750000, donorCount: 412, startDate: '2026-10-26T00:00:00Z', isActive: true, crisisEventId: 'crisis-002' },
  { id: 'campaign-003', name: 'Batticaloa Earthquake Aid', description: 'Rebuilding lives after the Eastern Province earthquake', goalAmount: 30000000, raisedAmount: 5200000, donorCount: 289, startDate: '2026-10-29T00:00:00Z', isActive: true, crisisEventId: 'crisis-003' },
];

export const donations: Donation[] = [
  { id: 'don-001', donorId: 'donor-001', donorName: 'Lanka Holdings PLC', type: 'monetary', amount: 5000000, currency: 'LKR', campaignId: 'campaign-001', campaignName: 'Flood Relief Fund 2026', status: 'allocated', isSuspicious: false, createdAt: '2026-10-22T10:00:00Z', crisisEventId: 'crisis-001' },
  { id: 'don-002', donorId: 'donor-002', donorName: 'Cargills Ceylon', type: 'material', items: [{ name: 'Rice Packs', quantity: 500, unit: 'bags' }, { name: 'Canned Food', quantity: 2000, unit: 'cans' }], campaignId: 'campaign-001', campaignName: 'Flood Relief Fund 2026', status: 'utilized', isSuspicious: false, createdAt: '2026-10-23T14:00:00Z', crisisEventId: 'crisis-001' },
  { id: 'don-003', donorId: 'donor-003', donorName: 'Anonymous Donor', type: 'monetary', amount: 15000000, currency: 'LKR', campaignId: 'campaign-001', campaignName: 'Flood Relief Fund 2026', status: 'received', isSuspicious: true, suspiciousReason: 'Unusually large anonymous donation from unknown source', createdAt: '2026-10-25T09:00:00Z', crisisEventId: 'crisis-001' },
  { id: 'don-004', donorId: 'donor-004', donorName: 'Japan International Cooperation Agency', type: 'monetary', amount: 10000000, currency: 'LKR', campaignId: 'campaign-001', campaignName: 'Flood Relief Fund 2026', status: 'allocated', isSuspicious: false, createdAt: '2026-10-24T08:00:00Z', crisisEventId: 'crisis-001' },
  { id: 'don-005', donorId: 'donor-005', donorName: 'Australian Red Cross', type: 'monetary', amount: 3000000, currency: 'LKR', campaignId: 'campaign-002', campaignName: 'Landslide Recovery Support', status: 'allocated', isSuspicious: false, createdAt: '2026-10-27T11:00:00Z', crisisEventId: 'crisis-002' },
  { id: 'don-006', donorId: 'donor-006', donorName: 'Local Community Group', type: 'material', items: [{ name: 'Clothing', quantity: 300, unit: 'packs' }, { name: 'Blankets', quantity: 150, unit: 'pieces' }], status: 'utilized', isSuspicious: false, createdAt: '2026-10-26T15:00:00Z', crisisEventId: 'crisis-001' },
];

// ─── Communications ─────────────────────────────────────────

export const communications: Communication[] = [
  { id: 'comm-001', type: 'sms', subject: 'Flood Warning Update', body: 'ALERT: Water levels rising in Kelani River. Evacuate low-lying areas immediately. Nearest shelter: Maligawatta Community Hall.', recipientCount: 15000, sentAt: '2026-10-30T06:00:00Z', status: 'sent', deliveredCount: 14200, failedCount: 800, isDuplicateSuppressed: false, language: 'en', crisisEventId: 'crisis-001' },
  { id: 'comm-002', type: 'email', subject: 'Relief Distribution Schedule', body: 'Dear community members, food and water distribution will take place at Kaduwela Sports Complex from 8 AM to 4 PM daily.', recipientCount: 8500, sentAt: '2026-10-29T18:00:00Z', status: 'sent', deliveredCount: 8200, failedCount: 300, isDuplicateSuppressed: true, language: 'en', crisisEventId: 'crisis-001' },
  { id: 'comm-003', type: 'push', subject: 'New shelter opened', body: 'A new emergency shelter has been opened at Kelaniya Temple Grounds. Capacity: 350 people.', recipientCount: 25000, sentAt: '2026-10-28T10:00:00Z', status: 'sent', deliveredCount: 22000, failedCount: 3000, isDuplicateSuppressed: false, language: 'en', crisisEventId: 'crisis-001' },
  { id: 'comm-004', type: 'sms', subject: 'Landslide Warning', body: 'WARNING: High landslide risk in Ratnapura district. Avoid hillside areas. Report any cracks or unusual ground movement.', recipientCount: 5000, sentAt: '2026-10-31T05:00:00Z', status: 'sent', deliveredCount: 4800, failedCount: 200, isDuplicateSuppressed: false, language: 'si', crisisEventId: 'crisis-002' },
  { id: 'comm-005', type: 'email', subject: 'Earthquake Safety Guidelines', body: 'Important safety information following the Batticaloa earthquake. Do not enter damaged buildings.', recipientCount: 12000, sentAt: '2026-10-28T04:00:00Z', status: 'failed', deliveredCount: 0, failedCount: 12000, isDuplicateSuppressed: false, language: 'en', crisisEventId: 'crisis-003' },
];

export const communicationTemplates: CommunicationTemplate[] = [
  { id: 'tmpl-001', name: 'Evacuation Alert', type: 'sms', subject: 'EVACUATION ALERT', body: 'ALERT: Immediate evacuation required in {{area}}. Move to nearest shelter: {{shelter_name}} at {{shelter_address}}.', language: 'en', variables: ['area', 'shelter_name', 'shelter_address'] },
  { id: 'tmpl-002', name: 'Relief Distribution', type: 'email', subject: 'Relief Distribution Schedule - {{date}}', body: 'Dear {{recipient_name}}, relief distribution for {{items}} will be held at {{location}} from {{start_time}} to {{end_time}}.', language: 'en', variables: ['recipient_name', 'items', 'location', 'start_time', 'end_time', 'date'] },
  { id: 'tmpl-003', name: 'Status Update', type: 'push', subject: 'Request Update: {{request_id}}', body: 'Your assistance request {{request_id}} has been updated to: {{status}}. {{additional_info}}', language: 'en', variables: ['request_id', 'status', 'additional_info'] },
];

// ─── Organisations ──────────────────────────────────────────

export const organisations: Organisation[] = [
  { id: 'org-001', name: 'National Disaster Management Centre', type: 'government', contactPerson: 'Nishantha Silva', contactEmail: 'info@ndmc.gov.lk', contactPhone: '+94 11 267 0002', location: { lat: 6.9271, lng: 79.8612, address: 'Colombo' }, isActive: true, memberCount: 150 },
  { id: 'org-002', name: 'Sri Lanka Red Cross Society', type: 'ngo', contactPerson: 'Dilani Fernando', contactEmail: 'info@redcross.lk', contactPhone: '+94 11 269 1095', location: { lat: 6.9100, lng: 79.8600, address: 'Colombo 7' }, isActive: true, memberCount: 85 },
  { id: 'org-003', name: 'Municipal Council - Colombo', type: 'government', contactPerson: 'Chaminda Jayawardena', contactEmail: 'info@cmc.lk', contactPhone: '+94 11 232 2327', location: { lat: 6.9340, lng: 79.8440, address: 'Colombo' }, isActive: true, memberCount: 200 },
  { id: 'org-004', name: 'UNICEF Sri Lanka', type: 'international', contactPerson: 'Anura Dissanayake', contactEmail: 'colombo@unicef.org', contactPhone: '+94 11 255 9000', location: { lat: 6.9050, lng: 79.8700, address: 'Colombo 5' }, isActive: true, memberCount: 45 },
  { id: 'org-005', name: 'World Food Programme', type: 'international', contactPerson: 'Sarah Chen', contactEmail: 'lka@wfp.org', contactPhone: '+94 11 258 9200', location: { lat: 6.9150, lng: 79.8650, address: 'Colombo 4' }, isActive: true, memberCount: 30 },
  { id: 'org-006', name: 'Sarvodaya Shramadana', type: 'ngo', contactPerson: 'Vinya Ariyaratne', contactEmail: 'info@sarvodaya.org', contactPhone: '+94 11 264 7159', location: { lat: 6.8900, lng: 79.9100, address: 'Moratuwa' }, isActive: true, memberCount: 120 },
];

export const partnerRequests: PartnerRequest[] = [
  { id: 'pr-001', fromOrganisationId: 'org-001', fromOrganisationName: 'NDMC', toOrganisationId: 'org-005', toOrganisationName: 'World Food Programme', type: 'resource_request', description: 'Request for 5000 emergency food packs for Western Province flood victims', status: 'accepted', createdAt: '2026-10-22T10:00:00Z', respondedAt: '2026-10-22T14:00:00Z' },
  { id: 'pr-002', fromOrganisationId: 'org-002', fromOrganisationName: 'Sri Lanka Red Cross', toOrganisationId: 'org-004', toOrganisationName: 'UNICEF Sri Lanka', type: 'personnel_request', description: 'Request for child protection specialists for shelters', status: 'pending', createdAt: '2026-10-30T09:00:00Z' },
  { id: 'pr-003', fromOrganisationId: 'org-001', fromOrganisationName: 'NDMC', toOrganisationId: 'org-006', toOrganisationName: 'Sarvodaya Shramadana', type: 'coordination', description: 'Joint coordination for Ratnapura landslide response', status: 'accepted', createdAt: '2026-10-26T08:00:00Z', respondedAt: '2026-10-26T10:00:00Z' },
];

// ─── Audit Events ───────────────────────────────────────────

export const auditEvents: AuditEvent[] = [
  { id: 'audit-001', userId: 'user-cm-001', userName: 'Dilani Fernando', userRole: 'case_manager', action: 'AI recommendation approved', entityType: 'AssistanceRequest', entityId: 'REQ-0001', details: 'Approved AI priority classification: Critical. Confidence: 92%', timestamp: '2026-10-30T10:15:00Z', aiRelated: true, originalValue: 'Critical (AI)', newValue: 'Critical (Approved)' },
  { id: 'audit-002', userId: 'user-cm-001', userName: 'Dilani Fernando', userRole: 'case_manager', action: 'AI recommendation modified', entityType: 'AssistanceRequest', entityId: 'REQ-0009', details: 'Modified AI priority from Medium to High. Reason: Elderly person with chronic illness present in household', timestamp: '2026-10-30T11:30:00Z', aiRelated: true, originalValue: 'Medium (AI)', newValue: 'High (Modified)' },
  { id: 'audit-003', userId: 'user-ec-001', userName: 'Nishantha Silva', userRole: 'emergency_coordinator', action: 'AI recommendation rejected', entityType: 'AssistanceRequest', entityId: 'REQ-0015', details: 'Rejected AI classification. Reason: Duplicate request already being processed', timestamp: '2026-10-30T14:00:00Z', aiRelated: true, originalValue: 'Low (AI)', newValue: 'Rejected' },
  { id: 'audit-004', userId: 'user-rm-001', userName: 'Rajitha Bandara', userRole: 'resource_manager', action: 'Resource allocated', entityType: 'ResourceAllocation', entityId: 'alloc-001', details: 'Allocated 3 bags of rice to REQ-0001 from Colombo Central Depot', timestamp: '2026-10-28T10:00:00Z', aiRelated: false },
  { id: 'audit-005', userId: 'user-sa-001', userName: 'Chaminda Jayawardena', userRole: 'shelter_admin', action: 'Shelter household allocated', entityType: 'Shelter', entityId: 'shelter-001', details: 'Allocated family of 5 (Perera household) to Maligawatta Community Hall', timestamp: '2026-10-28T09:00:00Z', aiRelated: false },
  { id: 'audit-006', userId: 'user-ec-001', userName: 'Nishantha Silva', userRole: 'emergency_coordinator', action: 'Request escalated', entityType: 'AssistanceRequest', entityId: 'REQ-0013', details: 'Escalated to district-level coordination. Reason: Requires emergency medical transport', timestamp: '2026-10-31T06:00:00Z', aiRelated: false },
  { id: 'audit-007', userId: 'user-cm-001', userName: 'Dilani Fernando', userRole: 'case_manager', action: 'Duplicate merged', entityType: 'AssistanceRequest', entityId: 'REQ-0024', details: 'Merged REQ-0024 into REQ-0001 (87% similarity). Kept REQ-0001 as primary.', timestamp: '2026-10-30T15:00:00Z', aiRelated: true, originalValue: 'REQ-0024 (separate)', newValue: 'Merged into REQ-0001' },
  { id: 'audit-008', userId: 'user-admin-001', userName: 'System Administrator', userRole: 'system_admin', action: 'Crisis event created', entityType: 'CrisisEvent', entityId: 'crisis-003', details: 'Created Batticaloa Earthquake crisis event', timestamp: '2026-10-28T03:00:00Z', aiRelated: false },
  { id: 'audit-009', userId: 'user-vc-001', userName: 'Sathya Rajakaruna', userRole: 'volunteer_coordinator', action: 'Volunteer task assigned', entityType: 'VolunteerTask', entityId: 'task-001', details: 'Assigned food delivery task to Kasun Madushanka', timestamp: '2026-10-31T08:00:00Z', aiRelated: false },
  { id: 'audit-010', userId: 'user-do-001', userName: 'Priya Wickramasinghe', userRole: 'donor_officer', action: 'Suspicious donation flagged', entityType: 'Donation', entityId: 'don-003', details: 'Flagged anonymous donation of LKR 15,000,000 for review', timestamp: '2026-10-25T10:00:00Z', aiRelated: true, originalValue: 'Received', newValue: 'Under Review' },
];

// ─── Notifications ──────────────────────────────────────────

export const notifications: AppNotification[] = [
  { id: 'notif-001', type: 'critical', title: 'Critical Request', message: 'New critical assistance request REQ-0061 from Colombo 10', read: false, actionUrl: '/dashboard', createdAt: new Date().toISOString() },
  { id: 'notif-002', type: 'warning', title: 'Resource shortage', message: 'Family Tents stock below reorder level at Gampaha Distribution Centre', read: false, actionUrl: '/resources', createdAt: new Date(Date.now() - 1800000).toISOString() },
  { id: 'notif-003', type: 'info', title: 'Volunteer assigned', message: 'Kasun Madushanka accepted delivery task for REQ-0001', read: true, actionUrl: '/volunteers', createdAt: new Date(Date.now() - 3600000).toISOString() },
  { id: 'notif-004', type: 'success', title: 'Delivery confirmed', message: 'Food supplies delivered to Perera family (REQ-0001)', read: true, actionUrl: '/dashboard', createdAt: new Date(Date.now() - 7200000).toISOString() },
  { id: 'notif-005', type: 'warning', title: 'Possible duplicate', message: 'REQ-0024 flagged as 87% similar to REQ-0001', read: false, actionUrl: '/dashboard', createdAt: new Date(Date.now() - 5400000).toISOString() },
];

// ─── System Services ────────────────────────────────────────

export const systemServices: SystemService[] = [
  { id: 'svc-001', name: 'AI Classification Engine', status: 'operational', lastChecked: new Date().toISOString(), responseTimeMs: 245 },
  { id: 'svc-002', name: 'Google Maps API', status: 'operational', lastChecked: new Date().toISOString(), responseTimeMs: 120 },
  { id: 'svc-003', name: 'SMS Gateway (Dialog)', status: 'degraded', lastChecked: new Date().toISOString(), responseTimeMs: 1500, fallbackMessage: 'SMS delivery delayed. Using email as fallback.' },
  { id: 'svc-004', name: 'Email Service (SendGrid)', status: 'operational', lastChecked: new Date().toISOString(), responseTimeMs: 350 },
  { id: 'svc-005', name: 'Push Notification Service', status: 'operational', lastChecked: new Date().toISOString(), responseTimeMs: 180 },
  { id: 'svc-006', name: 'Database (PostgreSQL)', status: 'operational', lastChecked: new Date().toISOString(), responseTimeMs: 15 },
];

// ─── KPI Data ───────────────────────────────────────────────

export const kpiData: KpiData = {
  openCases: 42,
  overdueCases: 7,
  escalatedCases: 3,
  criticalCases: 12,
  avgResponseTimeHrs: 4.2,
  resourceUtilisation: 78,
  shelterOccupancyRate: 74,
  aiOverrideRate: 18,
  resolvedToday: 8,
  newToday: 15,
};

// ─── Demand Forecast ────────────────────────────────────────

export const demandForecast: DemandForecast[] = Array.from({ length: 14 }, (_, i) => {
  const d = new Date();
  d.setDate(d.getDate() - 7 + i);
  const base = 15 + Math.sin(i / 2) * 8;
  return {
    date: d.toISOString().split('T')[0],
    predicted: Math.round(base + Math.random() * 5),
    actual: i < 7 ? Math.round(base + (Math.random() - 0.5) * 10) : undefined,
    lowerBound: Math.round(base - 5),
    upperBound: Math.round(base + 10),
  };
});

// ─── Households ─────────────────────────────────────────────

export const households: Household[] = [
  {
    id: 'hh-001', headOfHousehold: 'Kumara Perera',
    members: [
      { id: 'hm-001', name: 'Kumara Perera', age: 42, gender: 'male', relationship: 'Head' },
      { id: 'hm-002', name: 'Nimali Perera', age: 38, gender: 'female', relationship: 'Spouse' },
      { id: 'hm-003', name: 'Kasun Perera', age: 14, gender: 'male', relationship: 'Son' },
      { id: 'hm-004', name: 'Sachini Perera', age: 10, gender: 'female', relationship: 'Daughter' },
      { id: 'hm-005', name: 'Baby Perera', age: 0, gender: 'male', relationship: 'Son', specialNeeds: ['Infant nutrition'] },
    ],
    address: { lat: 6.9356, lng: 79.8772, address: 'Maligawatta, Colombo 10', district: 'Colombo' },
    contactPhone: '+94 77 123 4567',
    specialNeeds: ['Infant nutrition'],
    registeredAt: '2026-10-21T08:00:00Z',
  },
];

// ─── Users list for admin ───────────────────────────────────

export const users: User[] = [
  { id: 'user-citizen-001', email: 'kumara@example.lk', name: 'Kumara Perera', role: 'citizen', phone: '+94 77 123 4567', isActive: true, createdAt: '2026-09-01T08:00:00Z' },
  { id: 'user-ec-001', email: 'nishantha@ndmc.gov.lk', name: 'Nishantha Silva', role: 'emergency_coordinator', organisation: 'NDMC', organisationId: 'org-001', isActive: true, createdAt: '2026-01-15T08:00:00Z' },
  { id: 'user-cm-001', email: 'dilani@redcross.lk', name: 'Dilani Fernando', role: 'case_manager', organisation: 'Sri Lanka Red Cross', organisationId: 'org-002', isActive: true, createdAt: '2026-02-20T08:00:00Z' },
  { id: 'user-rm-001', email: 'rajitha@logistics.gov.lk', name: 'Rajitha Bandara', role: 'resource_manager', organisation: 'NDMC', organisationId: 'org-001', isActive: true, createdAt: '2026-03-10T08:00:00Z' },
  { id: 'user-sa-001', email: 'chaminda@shelters.lk', name: 'Chaminda Jayawardena', role: 'shelter_admin', organisation: 'Municipal Council', organisationId: 'org-003', isActive: true, createdAt: '2026-04-05T08:00:00Z' },
  { id: 'user-vc-001', email: 'sathya@volunteer.lk', name: 'Sathya Rajakaruna', role: 'volunteer_coordinator', organisation: 'Sri Lanka Red Cross', organisationId: 'org-002', isActive: true, createdAt: '2026-05-12T08:00:00Z' },
  { id: 'user-do-001', email: 'priya@funding.lk', name: 'Priya Wickramasinghe', role: 'donor_officer', organisation: 'NDMC', organisationId: 'org-001', isActive: true, createdAt: '2026-06-01T08:00:00Z' },
  { id: 'user-po-001', email: 'anura@unicef.org', name: 'Anura Dissanayake', role: 'partner_officer', organisation: 'UNICEF Sri Lanka', organisationId: 'org-004', isActive: true, createdAt: '2026-07-15T08:00:00Z' },
  { id: 'user-admin-001', email: 'admin@reliefhub.lk', name: 'System Administrator', role: 'system_admin', organisation: 'ReliefHub', isActive: true, createdAt: '2026-01-01T00:00:00Z' },
];
