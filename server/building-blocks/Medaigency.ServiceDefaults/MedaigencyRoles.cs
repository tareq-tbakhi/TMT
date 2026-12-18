namespace Medaigency.ServiceDefaults;

/// <summary>Keycloak realm roles (D1.1 R01–R14 and the permission bundles). Keep in sync with infra/keycloak/realm.</summary>
public static class MedaigencyRoles
{
    public const string Citizen = "citizen";
    public const string CrisisCoordinator = "crisis-coordinator";
    public const string EocSupervisor = "eoc-supervisor";
    public const string HospitalCoordinator = "hospital-coordinator";
    public const string BloodBankOfficer = "blood-bank-officer";
    public const string CivilDefenceOfficer = "civil-defence-officer";
    public const string PoliceOfficer = "police-officer";
    public const string ResponseCrew = "response-crew";
    public const string ShelterFocalPoint = "shelter-focal-point";
    public const string DecisionMaker = "decision-maker";
    public const string SystemAdmin = "system-admin";
    public const string EthicsReviewer = "ethics-reviewer";
    public const string Volunteer = "volunteer";
    public const string ServiceProviderFocalPoint = "service-provider-focal-point";
    public const string OrgAdmin = "org-admin";
    public const string InformationOfficer = "information-officer";

    /// <summary>Every role except citizen. The default policy admits only these; citizen endpoints opt in explicitly.</summary>
    public static readonly string[] Staff =
    [
        CrisisCoordinator, EocSupervisor, HospitalCoordinator, BloodBankOfficer, CivilDefenceOfficer, PoliceOfficer,
        ResponseCrew, ShelterFocalPoint, DecisionMaker, SystemAdmin, EthicsReviewer, Volunteer, ServiceProviderFocalPoint,
        OrgAdmin, InformationOfficer,
    ];

    /// <summary>Roles that report incidents (D1.4 UC-17): coordinators and field responders.</summary>
    public static readonly string[] IncidentReporters =
    [
        CrisisCoordinator, EocSupervisor, CivilDefenceOfficer, PoliceOfficer, HospitalCoordinator, ResponseCrew,
    ];

    /// <summary>Roles that decide on incidents: request organisations, close, cancel.</summary>
    public static readonly string[] IncidentCoordinators = [CrisisCoordinator, EocSupervisor];
}
