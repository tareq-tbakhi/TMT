namespace Medaigency.Organizations.Domain;

/// <summary>When the organisation can be activated.</summary>
public enum OperatingHours
{
    Always,
    OfficeHours,
    OnCall,
}

/// <summary>How much of the platform's data an organisation may see (set by BZU; enforced in a later step).</summary>
public enum DataSensitivity
{
    Public,
    Restricted,
    Confidential,
}

/// <summary>A person the platform can reach at the organisation.</summary>
public sealed record Contact(string Name, string Phone, string Email);

/// <summary>A branch, station or depot the organisation works from.</summary>
public sealed record Site(string Name, double Latitude, double Longitude, string? Hours = null);

/// <summary>Whether and how the organisation works in the field. TeamTypes are lookup codes.</summary>
public sealed record FieldWork(bool InField, IReadOnlyCollection<string>? TeamTypes = null, int? Staff = null, int? MobileUnits = null);

/// <summary>What BZU allows the organisation: modules, the regions and sensitivity of data it may see, and how many users it may have.</summary>
public sealed record OrganizationPermissions(
    IReadOnlyCollection<string> Modules, IReadOnlyCollection<string> Regions, DataSensitivity Sensitivity, int MaxUsers, int? PartnerAccountDays = null)
{
    public static readonly IReadOnlySet<string> KnownModules = new HashSet<string>(["incidents", "map", "tasks", "reports"], StringComparer.Ordinal);

    public const int MaxUsersLimit = 5_000;

    public const int DefaultMaxUsers = 25;
}

/// <summary>A stakeholder's request to change which services it offers or where; the EOC Supervisor approves or rejects it.</summary>
/// <remarks>Permissions are set only when the platform asked to change them.</remarks>
public sealed record ProfileChange(
    Capability[] Capabilities, Offering[] Offerings, string[] Coverage, OrganizationPermissions? Permissions, string RequestedBy, DateTimeOffset RequestedAt);
