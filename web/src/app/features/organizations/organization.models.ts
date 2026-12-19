export const organizationTypes = [
  'Ministry', 'Agency', 'LocalAuthority', 'Facility', 'FieldUnit', 'Ngo', 'InternationalOrg', 'CommunityGroup', 'PrivateProvider',
] as const;
export const capabilities = [
  'MedicalEmergency', 'AmbulanceTransport', 'HospitalBeds', 'PrimaryCare', 'Blood', 'MedicinesAndSupplies', 'PsychosocialSupport',
  'FireAndRescue', 'DebrisClearing', 'ExplosiveOrdnance', 'Evacuation', 'RoadAndPolice', 'Shelter', 'Food', 'Water', 'NonFoodItems', 'AnimalRescue',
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
export function applyDecision<T extends { status: OrganizationStatus }>(organization: T, decision: Decision, reason: string | null): T {
  return { ...organization, status: decisionResults[decision], statusReason: reason, decidedAt: new Date().toISOString() };
}

export const operatingHours = ['Always', 'OfficeHours', 'OnCall'] as const;
export const languages = ['ar', 'en'] as const;
export const modules = ['incidents', 'map', 'tasks', 'reports'] as const;
export const sensitivities = ['Public', 'Restricted', 'Confidential'] as const;

export type OperatingHours = (typeof operatingHours)[number];
export type DataSensitivity = (typeof sensitivities)[number];

/** A person the platform can reach at the organisation. */
export interface Contact {
  name: string;
  phone: string;
  email: string;
}

/** A branch, station or depot, on the map. */
export interface Site {
  name: string;
  latitude: number;
  longitude: number;
  hours: string | null;
}

/** Whether and how the organisation works in the field; team types are lookup codes. */
export interface FieldWork {
  inField: boolean;
  teamTypes: string[];
  staff: number | null;
  mobileUnits: number | null;
}

/** What BZU allows the organisation. */
export interface Permissions {
  modules: string[];
  regions: Governorate[];
  sensitivity: DataSensitivity;
  maxUsers: number;
  partnerAccountDays: number | null;
}

/** The profile BZU records when it adds or edits a stakeholder. */
export interface OrganizationProfile {
  name: string;
  nameAr: string | null;
  briefDescription: string;
  briefDescriptionAr: string | null;
  description: string | null;
  capabilities: Capability[];
  coverage: Governorate[];
  hours: OperatingHours;
  activation: string | null;
  responseMinutes: number | null;
  languages: string[];
  contactName: string;
  contactPhone: string;
  contactEmail: string;
  adminContact: Contact | null;
  escalationContact: Contact | null;
  registrationNumber: string | null;
  latitude: number | null;
  longitude: number | null;
  offerings: Offering[];
  sites: Site[];
  fieldWork: FieldWork;
  permissions: Permissions;
}

/** Services, governorates or permissions someone asked to change, waiting for a second person to approve. */
export interface ProfileChange {
  capabilities: Capability[];
  offerings: Offering[];
  coverage: Governorate[];
  permissions: Permissions | null;
  requestedAt: string;
}

/** What lists carry: enough for the tree, the map and pickers. The full profile is read by id. */
export interface OrganizationSummary {
  id: string;
  name: string;
  nameAr: string | null;
  type: OrganizationType;
  parentId: string | null;
  status: OrganizationStatus;
  briefDescription: string;
  briefDescriptionAr: string | null;
  capabilities: Capability[];
  coverage: Governorate[];
  latitude: number | null;
  longitude: number | null;
  offerings: Offering[];
  contactName: string;
  contactPhone: string;
  contactEmail: string;
  hasPendingChange: boolean;
}

/** The full profile. Staff outside the platform and the organisation get it without contacts, vetting data, permissions or requests. */
export interface Organization extends Omit<OrganizationProfile, 'permissions'> {
  permissions: Permissions | null;
  id: string;
  type: OrganizationType;
  parentId: string | null;
  status: OrganizationStatus;
  registeredAt: string;
  decidedAt: string | null;
  statusReason: string | null;
  changedAt: string | null;
  pendingChange: ProfileChange | null;
  changeRejectionReason: string | null;
}

export interface RegisterOrganization extends OrganizationProfile {
  type: OrganizationType;
  parentId: string | null;
}

/** One service the organisation offers within a capability; kind and unit are lookup codes. */
export interface Offering {
  capability: Capability;
  description: string;
  capacity: number | null;
  kind: string | null;
  unit: string | null;
}
