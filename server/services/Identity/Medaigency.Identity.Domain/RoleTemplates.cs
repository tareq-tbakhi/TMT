namespace Medaigency.Identity.Domain;

/// <summary>
/// Which roles an organisation may give its users (FR-ADMIN-10): the template for its type, narrowed to what it actually
/// does, so an ambulance service or a UN agency cannot create police accounts. Platform roles (system admin, EOC
/// supervisor, ethics reviewer) and the citizen role are never given here. Only the system admin gives org-admin.
/// </summary>
public static class RoleTemplates
{
    public const string OrgAdmin = "org-admin";
    public const string Volunteer = "volunteer";

    private static readonly Dictionary<string, string[]> ByType = new(StringComparer.Ordinal)
    {
        ["Ministry"] = ["crisis-coordinator", "decision-maker", "information-officer"],
        ["Agency"] = ["crisis-coordinator", "civil-defence-officer", "police-officer", "response-crew", "information-officer"],
        ["Facility"] = ["hospital-coordinator", "blood-bank-officer", "shelter-focal-point"],
        ["FieldUnit"] = ["response-crew", "civil-defence-officer", "police-officer"],
        ["Ngo"] = ["service-provider-focal-point", "shelter-focal-point", "volunteer"],
        ["CommunityGroup"] = ["volunteer", "shelter-focal-point"],
        ["PrivateProvider"] = ["service-provider-focal-point"],
        ["LocalAuthority"] = ["crisis-coordinator", "information-officer", "response-crew", "shelter-focal-point"],
        ["InternationalOrg"] = ["service-provider-focal-point", "shelter-focal-point", "information-officer"],
    };

    /// <summary>Operational roles need one of these capabilities (the Organizations service's capability names).</summary>
    private static readonly Dictionary<string, string[]> NeedsCapability = new(StringComparer.Ordinal)
    {
        ["police-officer"] = ["RoadAndPolice"],
        ["civil-defence-officer"] = ["FireAndRescue"],
        ["hospital-coordinator"] = ["HospitalBeds"],
        ["blood-bank-officer"] = ["Blood"],
        ["shelter-focal-point"] = ["Shelter"],
        ["response-crew"] = ["AmbulanceTransport", "FireAndRescue", "RoadAndPolice", "MedicalEmergency", "DebrisClearing", "Evacuation", "ExplosiveOrdnance"],
    };

    /// <summary>The roles a caller may give in an organisation of this type that offers these capabilities.</summary>
    public static IReadOnlyList<string> Assignable(string organizationType, IReadOnlyCollection<string> capabilities, bool byPlatformAdmin)
    {
        if (!ByType.TryGetValue(organizationType, out var roles))
        {
            return [];
        }

        var fitting = roles.Where(role => !NeedsCapability.TryGetValue(role, out var needed) || needed.Any(capabilities.Contains));
        return byPlatformAdmin ? [OrgAdmin, .. fitting] : [.. fitting];
    }
}

/// <summary>Platform roles that decide who manages members. Granted in Keycloak only, never from the portal.</summary>
public static class PlatformRoles
{
    public const string SystemAdmin = "system-admin";
    public const string EocSupervisor = "eoc-supervisor";
}
