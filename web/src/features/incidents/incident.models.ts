import type { Capability } from '../organizations/organization.models';

export type Severity = 'Low' | 'Medium' | 'High' | 'Critical';
export type IncidentStatus = 'Open' | 'Active' | 'Closed' | 'Cancelled';
export type AssignmentStatus = 'Proposed' | 'Requested';

export interface Assignment {
  id: string;
  organizationId: string;
  organizationName: string;
  capability: Capability;
  score: number;
  rank: number;
  status: AssignmentStatus;
  requestedAt: string | null;
}

export interface Incident {
  id: string;
  number: string;
  title: string;
  description: string;
  latitude: number;
  longitude: number;
  governorate: string;
  incidentType: string;
  severity: Severity;
  confidence: number;
  needsReview: boolean;
  model: string;
  status: IncidentStatus;
  reportedAt: string;
  statusReason: string | null;
  assignments: Assignment[];
}

/** An incident with the router's full output as a JSON string. */
export interface IncidentDetail {
  incident: Incident;
  routingJson: string;
}

export interface ReportIncident {
  title: string;
  description: string;
  latitude: number;
  longitude: number;
}

/** The router's output (protobuf JSON of RouteReply). Optional fields are left out when not set. */
export interface RouterOutput {
  classification?: {
    incidentType: string;
    severity: Severity;
    neededCapabilities: Capability[];
    confidence: number;
    matchedTerms: string[];
    needsReview: boolean;
    model: string;
  };
  governorate?: string;
  routes?: {
    capability: Capability;
    candidates: {
      organizationId: string;
      name: string;
      type: string;
      score: number;
      distanceKm?: number;
      coversArea: boolean;
      offering: string;
      capacity?: number;
      contactName: string;
      contactPhone: string;
      reasons: { code: string; value: string }[];
    }[];
  }[];
}

/** Marker colours: the TMT console's severity scale (light theme of tmt-theme.css). Leaflet needs literal colours. */
export const severityTones: Record<Severity, string> = {
  Critical: '#c11f2f',
  High: '#b03a06',
  Medium: '#855c00',
  Low: '#1d4ed8',
};

/** Reads the stored router output; an empty or broken value gives an empty result rather than an error. */
export function parseRouterOutput(json: string): RouterOutput {
  try {
    const value: unknown = JSON.parse(json);
    return value && typeof value === 'object' ? (value as RouterOutput) : {};
  } catch {
    return {};
  }
}
