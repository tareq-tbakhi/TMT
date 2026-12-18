using Medaigency.SharedKernel;

namespace Medaigency.Organizations.Domain;

/// <summary>A stakeholder: ministry, agency, facility, field unit, NGO... Organisations form a tree through ParentId.</summary>
public sealed class Organization : Entity
{
    public const int MaxNameLength = 200;
    public const int MaxPhoneLength = 32;
    public const int MaxEmailLength = 254;
    public const int MaxRegistrationNumberLength = 64;
    public const int MaxReasonLength = 500;
    public const int MaxOfferingLength = 200;
    public const int MaxOfferingCapacity = 1_000_000;
    public const int MaxBriefLength = 160;
    public const int MaxDescriptionLength = 2_000;
    public const int MaxShortTextLength = 200;
    public const int MaxResponseMinutes = 1_440;
    public const int MaxListLength = 50;

    private static readonly IReadOnlySet<string> KnownLanguages = new HashSet<string>(["ar", "en"], StringComparer.Ordinal);

    private Organization()
    {
    }

    public string Name { get; private set; } = string.Empty;

    /// <summary>The legal name in Arabic.</summary>
    public string? NameAr { get; private set; }

    /// <summary>One line, shown on the map and next to routing proposals.</summary>
    public string BriefDescription { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public OperatingHours Hours { get; private set; }

    /// <summary>How to activate it: hotline, dispatch number or request channel.</summary>
    public string? Activation { get; private set; }

    /// <summary>The response time it commits to, in minutes.</summary>
    public int? ResponseMinutes { get; private set; }

    public string[] Languages { get; private set; } = [];

    public OrganizationType Type { get; private set; }

    public Guid? ParentId { get; private set; }

    public OrganizationStatus Status { get; private set; } = OrganizationStatus.Pending;

    /// <summary>What the organisation can do. Incidents are routed by these, not by organisation.</summary>
    public Capability[] Capabilities { get; private set; } = [];

    /// <summary>Governorate codes the organisation covers (see <see cref="Governorates"/>).</summary>
    public string[] Coverage { get; private set; } = [];

    /// <summary>Base location (headquarters, station or facility). Used to rank responders by distance.</summary>
    public double? Latitude { get; private set; }

    public double? Longitude { get; private set; }

    /// <summary>What the organisation offers, per capability. Shown to coordinators when an incident is routed.</summary>
    public Offering[] Offerings { get; private set; } = [];

    /// <summary>Focal point the EOC contacts to vet and coordinate.</summary>
    public string ContactName { get; private set; } = string.Empty;

    public string ContactPhone { get; private set; } = string.Empty;

    public string ContactEmail { get; private set; } = string.Empty;

    public Contact? AdminContact { get; private set; }

    public Contact? EscalationContact { get; private set; }

    /// <summary>Branches, stations and depots, each on the map.</summary>
    public Site[] Sites { get; private set; } = [];

    public bool WorksInField { get; private set; }

    /// <summary>Lookup codes of the field team types it runs.</summary>
    public string[] FieldTeamTypes { get; private set; } = [];

    public int? FieldStaff { get; private set; }

    public int? MobileUnits { get; private set; }

    public string[] PermittedModules { get; private set; } = [];

    /// <summary>Governorates whose data the organisation may see.</summary>
    public string[] PermittedRegions { get; private set; } = [];

    public DataSensitivity Sensitivity { get; private set; } = DataSensitivity.Restricted;

    public int MaxUsers { get; private set; }

    /// <summary>How long volunteer and partner accounts last before they must be renewed.</summary>
    public int? PartnerAccountDays { get; private set; }

    /// <summary>Licence or official registration number, when the organisation has one.</summary>
    public string? RegistrationNumber { get; private set; }

    /// <summary>Keycloak subject of the person who registered it. That person cannot approve it.</summary>
    public string RegisteredBy { get; private set; } = string.Empty;

    public DateTimeOffset RegisteredAt { get; private set; }

    /// <summary>Who made the last status decision, when, and why (required for reject and suspend).</summary>
    public string? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? StatusReason { get; private set; }

    /// <summary>Who last edited the profile after registration, and when.</summary>
    public string? ChangedBy { get; private set; }

    public DateTimeOffset? ChangedAt { get; private set; }

    /// <summary>Registers a new organisation as Pending. Under a parent, the parent must already be approved.</summary>
    public static Result<Organization> Register(
        OrganizationProfile profile, Organization? parent, string registeredBy, DateTimeOffset now, OrganizationPermissions? permissions = null)
    {
        if (!Enum.IsDefined(profile.Type))
        {
            return Result<Organization>.Failure(Error.Validation("Unknown organisation type."));
        }

        if (parent is { Status: not OrganizationStatus.Approved })
        {
            return Result<Organization>.Failure(Error.Conflict("The parent organisation must be approved first."));
        }

        var organization = new Organization { Type = profile.Type, ParentId = parent?.Id, RegisteredBy = registeredBy, RegisteredAt = now };
        var applied = organization.Apply(profile);
        if (applied.IsSuccess)
        {
            applied = organization.SetPermissions(permissions ?? new OrganizationPermissions(
                ["incidents", "map"], organization.Coverage, DataSensitivity.Restricted, MaxUsers: 25));
        }

        return applied.IsSuccess ? Result<Organization>.Success(organization) : Result<Organization>.Failure(applied.Error);
    }

    /// <summary>The platform edits the profile after registration. Type and parent stay: role templates and the tree depend on them.</summary>
    public Result UpdateProfile(OrganizationProfile profile, string actor, DateTimeOffset now)
    {
        var applied = Apply(profile);
        if (applied.IsSuccess)
        {
            ChangedBy = actor;
            ChangedAt = now;
        }

        return applied;
    }

    /// <summary>BZU sets what the organisation may use and see. Regions are governorate codes.</summary>
    public Result SetPermissions(OrganizationPermissions permissions)
    {
        if (permissions.Modules is null || permissions.Modules.Any(m => m is null || !OrganizationPermissions.KnownModules.Contains(m))
            || permissions.Regions is null || permissions.Regions.Any(r => r is null || !Governorates.Codes.Contains(r))
            || !Enum.IsDefined(permissions.Sensitivity)
            || permissions.MaxUsers is < 1 or > OrganizationPermissions.MaxUsersLimit
            || permissions.PartnerAccountDays is < 1 or > 365)
        {
            return Result.Failure(Error.Validation(
                $"Permissions need known modules and governorates, a sensitivity, 1 to {OrganizationPermissions.MaxUsersLimit} users and partner accounts of 1 to 365 days."));
        }

        PermittedModules = [.. permissions.Modules.Distinct()];
        PermittedRegions = [.. permissions.Regions.Distinct()];
        Sensitivity = permissions.Sensitivity;
        MaxUsers = permissions.MaxUsers;
        PartnerAccountDays = permissions.PartnerAccountDays;
        return Result.Success();
    }

    /// <summary>Checks the whole profile first and changes nothing unless all of it is valid.</summary>
    private Result Apply(OrganizationProfile profile)
    {
        var capabilities = profile.Capabilities ?? [];
        if (capabilities.Count > Enum.GetValues<Capability>().Length || capabilities.Any(capability => !Enum.IsDefined(capability)))
        {
            return Invalid("Unknown capability.");
        }

        var coverage = profile.Coverage ?? [];
        if (coverage.Count == 0 || coverage.Count > Governorates.Codes.Count || coverage.Any(code => code is null || !Governorates.Codes.Contains(code)))
        {
            return Invalid("Coverage needs at least one known governorate code.");
        }

        var name = Text.Clean(profile.Name, MaxNameLength);
        var contactName = Text.Clean(profile.ContactName, MaxNameLength);
        if (name is null || contactName is null)
        {
            return Invalid($"The name and the focal point's name are required, up to {MaxNameLength} characters, plain text.");
        }

        var brief = Text.Clean(profile.BriefDescription, MaxBriefLength);
        if (brief is null)
        {
            return Invalid($"A brief description of up to {MaxBriefLength} characters is required: it is shown on the map and in routing.");
        }

        if (!Text.TryOptional(profile.NameAr, MaxNameLength, out var nameAr)
            || !Text.TryOptional(profile.Description, MaxDescriptionLength, out var description)
            || !Text.TryOptional(profile.Activation, MaxShortTextLength, out var activation)
            || !Text.TryOptional(profile.RegistrationNumber, MaxRegistrationNumberLength, out var registrationNumber))
        {
            return Invalid($"The Arabic name, description (up to {MaxDescriptionLength}), activation (up to {MaxShortTextLength}) and registration number must be plain text within their limits.");
        }

        var phone = profile.ContactPhone?.Trim();
        var email = profile.ContactEmail?.Trim();
        if (!Text.IsPhone(phone) || !Text.IsEmail(email))
        {
            return Invalid("A valid phone number and email address are required for the focal point.");
        }

        if (!Enum.IsDefined(profile.Hours) || profile.ResponseMinutes is < 0 or > MaxResponseMinutes)
        {
            return Invalid($"Hours must be 24/7, office hours or on call; the response time is 0 to {MaxResponseMinutes} minutes.");
        }

        var languages = profile.Languages ?? [];
        if (languages.Any(l => l is null || !KnownLanguages.Contains(l)))
        {
            return Invalid("Languages are ar and en.");
        }

        if (profile.Location is { IsInsideServiceExtent: false })
        {
            return Invalid("The location must be inside the West Bank or the Gaza Strip.");
        }

        var offerings = profile.Offerings ?? [];
        if (offerings.Count > MaxListLength
            || offerings.Any(o => o is null || !capabilities.Contains(o.Capability) || o.Capacity is < 0 or > MaxOfferingCapacity
                || (o.Kind is not null && !Text.IsCode(o.Kind)) || (o.Unit is not null && !Text.IsCode(o.Unit)))
            || offerings.DistinctBy(o => (o.Capability, o.Kind)).Count() != offerings.Count)
        {
            return Invalid("Each service must belong to one of the organisation's capabilities, once per kind, with a capacity between 0 and 1,000,000.");
        }

        Offering[] cleanOfferings = [.. offerings.Select(o => o with { Description = Text.Clean(o.Description, MaxOfferingLength) ?? string.Empty })];
        if (cleanOfferings.Any(o => o.Description.Length == 0))
        {
            return Invalid($"Each service needs a description of up to {MaxOfferingLength} characters.");
        }

        if (!TryContact(profile.AdminContact, out var adminContact) || !TryContact(profile.EscalationContact, out var escalationContact))
        {
            return Invalid("Each extra contact needs a name, a valid phone number and a valid email address.");
        }

        var sites = profile.Sites ?? [];
        var siteRule = $"Up to {MaxListLength} sites, each with a name and hours of up to {MaxShortTextLength} characters and a point inside the West Bank or the Gaza Strip.";
        if (sites.Count > MaxListLength)
        {
            return Invalid(siteRule);
        }

        var cleanSites = new List<Site>(sites.Count);
        foreach (var site in sites)
        {
            var siteName = Text.Clean(site?.Name, MaxShortTextLength);
            if (site is null || siteName is null || !Text.TryOptional(site.Hours, MaxShortTextLength, out var siteHours)
                || !new GeoPoint(site.Latitude, site.Longitude).IsInsideServiceExtent)
            {
                return Invalid(siteRule);
            }

            cleanSites.Add(new Site(siteName, site.Latitude, site.Longitude, siteHours));
        }

        var field = profile.FieldWork ?? new FieldWork(false);
        var teamTypes = field.InField ? field.TeamTypes ?? [] : [];
        if (teamTypes.Count > MaxListLength || teamTypes.Any(t => !Text.IsCode(t)) || field.Staff is < 0 or > 100_000 || field.MobileUnits is < 0 or > 10_000)
        {
            return Invalid("Field work: team types are lookup codes; staff up to 100,000 and mobile units up to 10,000.");
        }

        Name = name;
        NameAr = nameAr;
        BriefDescription = brief;
        Description = description;
        Capabilities = [.. capabilities.Distinct()];
        Coverage = [.. coverage.Distinct()];
        Hours = profile.Hours;
        Activation = activation;
        ResponseMinutes = profile.ResponseMinutes;
        Languages = [.. languages.Distinct()];
        ContactName = contactName;
        ContactPhone = phone!;
        ContactEmail = email!;
        AdminContact = adminContact;
        EscalationContact = escalationContact;
        RegistrationNumber = registrationNumber;
        Latitude = profile.Location?.Latitude;
        Longitude = profile.Location?.Longitude;
        Offerings = cleanOfferings;
        Sites = [.. cleanSites];
        WorksInField = field.InField;
        FieldTeamTypes = [.. teamTypes.Distinct()];
        FieldStaff = field.InField ? field.Staff : null;
        MobileUnits = field.InField ? field.MobileUnits : null;
        return Result.Success();
    }

    private static bool TryContact(Contact? contact, out Contact? clean)
    {
        clean = null;
        if (contact is null)
        {
            return true;
        }

        var name = Text.Clean(contact.Name, MaxNameLength);
        var phone = contact.Phone?.Trim();
        var email = contact.Email?.Trim();
        if (name is null || !Text.IsPhone(phone) || !Text.IsEmail(email))
        {
            return false;
        }

        clean = new Contact(name, phone!, email!);
        return true;
    }

    private static Result Invalid(string message) => Result.Failure(Error.Validation(message));

    /// <summary>EOC Supervisor approves a pending organisation. Not the person who registered it, and only under an approved parent.</summary>
    public Result Approve(Organization? parent, string actor, DateTimeOffset now)
    {
        if (actor == RegisteredBy)
        {
            return Result.Failure(Error.Conflict("The person who registered an organisation cannot approve it."));
        }

        return ParentIsApproved(parent) ? Decide(OrganizationStatus.Pending, OrganizationStatus.Approved, actor, now, null) : ParentConflict;
    }

    public Result Reject(string reason, string actor, DateTimeOffset now) =>
        Decide(OrganizationStatus.Pending, OrganizationStatus.Rejected, actor, now, reason);

    public Result Suspend(string reason, string actor, DateTimeOffset now) =>
        Decide(OrganizationStatus.Approved, OrganizationStatus.Suspended, actor, now, reason);

    /// <summary>Undoes a suspension. The parent must still be approved.</summary>
    public Result Reinstate(Organization? parent, string actor, DateTimeOffset now) =>
        ParentIsApproved(parent) ? Decide(OrganizationStatus.Suspended, OrganizationStatus.Approved, actor, now, null) : ParentConflict;

    private static Result ParentConflict => Result.Failure(Error.Conflict("The parent organisation must be approved first."));

    private bool ParentIsApproved(Organization? parent) =>
        ParentId is null || (parent is { Status: OrganizationStatus.Approved } && parent.Id == ParentId);

    private Result Decide(OrganizationStatus from, OrganizationStatus to, string actor, DateTimeOffset now, string? reason)
    {
        if (Status != from)
        {
            return Result.Failure(Error.Conflict($"Only a {from} organisation can become {to}."));
        }

        string? cleanReason = null;
        if (to is OrganizationStatus.Rejected or OrganizationStatus.Suspended && (cleanReason = Text.Clean(reason, MaxReasonLength)) is null)
        {
            return Result.Failure(Error.Validation($"A reason of up to {MaxReasonLength} characters is required."));
        }

        Status = to;
        DecidedBy = actor;
        DecidedAt = now;
        StatusReason = cleanReason;
        return Result.Success();
    }
}
