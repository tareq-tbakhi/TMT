/** Keycloak realm roles (D1.1 R01–R14). Mirrors MedaigencyRoles in the back end. */
export const Roles = {
  eocSupervisor: 'eoc-supervisor',
  systemAdmin: 'system-admin',
  crisisCoordinator: 'crisis-coordinator',
  hospitalCoordinator: 'hospital-coordinator',
  bloodBankOfficer: 'blood-bank-officer',
  civilDefenceOfficer: 'civil-defence-officer',
  policeOfficer: 'police-officer',
  responseCrew: 'response-crew',
  shelterFocalPoint: 'shelter-focal-point',
  decisionMaker: 'decision-maker',
  ethicsReviewer: 'ethics-reviewer',
  volunteer: 'volunteer',
  serviceProviderFocalPoint: 'service-provider-focal-point',
  orgAdmin: 'org-admin',
  informationOfficer: 'information-officer',
} as const;

/** Every role except citizen: the portal is for staff only. */
export const staffRoles: readonly string[] = Object.values(Roles);

export const organizationManagers: readonly string[] = [Roles.eocSupervisor, Roles.systemAdmin];

/** See organisation users; the system admin and organisation admins also add and disable them. Mirrors MemberEndpoints. */
/** Keep the lookups everyone picks from. Mirrors the lookup endpoints. */
export const lookupKeepers: readonly string[] = [Roles.systemAdmin];

export const userViewers: readonly string[] = [Roles.systemAdmin, Roles.orgAdmin, Roles.eocSupervisor];

/** Report incidents (D1.4 UC-17) and the coordinators who triage them. Mirrors the Incidents service. */
export const incidentReporters: readonly string[] = [
  Roles.crisisCoordinator, Roles.eocSupervisor, Roles.civilDefenceOfficer, Roles.policeOfficer, Roles.hospitalCoordinator, Roles.responseCrew,
];

/** Request organisations for an incident, close and cancel it. */
export const incidentCoordinators: readonly string[] = [Roles.crisisCoordinator, Roles.eocSupervisor];
