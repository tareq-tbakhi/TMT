export const organizationTypes = ['Ministry', 'Agency', 'Facility', 'FieldUnit', 'Ngo', 'CommunityGroup', 'PrivateProvider'] as const;
export const capabilities = [
  'MedicalEmergency', 'AmbulanceTransport', 'HospitalBeds', 'Blood', 'FireAndRescue',
  'RoadAndPolice', 'Shelter', 'Food', 'Water', 'AnimalRescue',
] as const;
export const governorates = [
  'jenin', 'tubas', 'tulkarm', 'nablus', 'qalqilya', 'salfit', 'ramallah-al-bireh', 'jericho-al-aghwar',
  'jerusalem', 'bethlehem', 'hebron', 'north-gaza', 'gaza', 'deir-al-balah', 'khan-yunis', 'rafah',
] as const;

export type OrganizationType = (typeof organizationTypes)[number];
export type Capability = (typeof capabilities)[number];
export type Governorate = (typeof governorates)[number];
export type OrganizationStatus = 'Pending' | 'Approved' | 'Rejected' | 'Suspended';

/** Status decisions the EOC Supervisor takes. Reject and suspend need a reason. */
export type Decision = 'approve' | 'reject' | 'suspend' | 'reinstate';

const decisionResults: Record<Decision, OrganizationStatus> = {
  approve: 'Approved',
  reject: 'Rejected',
  suspend: 'Suspended',
  reinstate: 'Approved',
};

/** The organisation as the server stores it after a successful decision, so screens update without reloading. */
export function applyDecision(organization: Organization, decision: Decision, reason: string | null): Organization {
  return { ...organization, status: decisionResults[decision], statusReason: reason, decidedAt: new Date().toISOString() };
}

export interface Organization {
  id: string;
  name: string;
  type: OrganizationType;
  parentId: string | null;
  status: OrganizationStatus;
  capabilities: Capability[];
  coverage: Governorate[];
  contactName: string;
  contactPhone: string;
  contactEmail: string;
  registrationNumber: string | null;
  latitude: number | null;
  longitude: number | null;
  offerings: Offering[];
  registeredAt: string;
  decidedAt: string | null;
  statusReason: string | null;
}

export interface RegisterOrganization {
  name: string;
  type: OrganizationType;
  parentId: string | null;
  capabilities: Capability[];
  coverage: Governorate[];
  contactName: string;
  contactPhone: string;
  contactEmail: string;
  registrationNumber: string | null;
  latitude: number | null;
  longitude: number | null;
  offerings: Offering[];
}

/** What an organisation offers for one of its capabilities. */
export interface Offering {
  capability: Capability;
  description: string;
  capacity: number | null;
}
