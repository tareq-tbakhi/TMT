using System.Globalization;
using System.Net.Mail;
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

    private Organization()
    {
    }

    public string Name { get; private set; } = string.Empty;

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

    /// <summary>Licence or official registration number, when the organisation has one.</summary>
    public string? RegistrationNumber { get; private set; }

    /// <summary>Keycloak subject of the person who registered it. That person cannot approve it.</summary>
    public string RegisteredBy { get; private set; } = string.Empty;

    public DateTimeOffset RegisteredAt { get; private set; }

    /// <summary>Who made the last status decision, when, and why (required for reject and suspend).</summary>
    public string? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? StatusReason { get; private set; }

    /// <summary>Registers a new organisation as Pending. Under a parent, the parent must already be approved.</summary>
    public static Result<Organization> Register(OrganizationProfile profile, Organization? parent, string registeredBy, DateTimeOffset now)
    {
        if (!Enum.IsDefined(profile.Type))
        {
            return Result<Organization>.Failure(Error.Validation("Unknown organisation type."));
        }

        if (parent is { Status: not OrganizationStatus.Approved })
        {
            return Result<Organization>.Failure(Error.Conflict("The parent organisation must be approved first."));
        }

        var capabilities = profile.Capabilities ?? [];
        if (capabilities.Count > Enum.GetValues<Capability>().Length || capabilities.Any(capability => !Enum.IsDefined(capability)))
        {
            return Result<Organization>.Failure(Error.Validation("Unknown capability."));
        }

        var coverage = profile.Coverage ?? [];
        if (coverage.Count == 0 || coverage.Count > Governorates.Codes.Count || coverage.Any(code => code is null || !Governorates.Codes.Contains(code)))
        {
            return Result<Organization>.Failure(Error.Validation("Coverage needs at least one known governorate code."));
        }

        var name = CleanText(profile.Name, MaxNameLength);
        var contactName = CleanText(profile.ContactName, MaxNameLength);
        if (name is null || contactName is null)
        {
            return Result<Organization>.Failure(Error.Validation($"The name and the focal point's name are required, up to {MaxNameLength} characters, plain text."));
        }

        var phone = profile.ContactPhone?.Trim();
        if (phone is null || phone.Length > MaxPhoneLength || phone.Count(char.IsAsciiDigit) < 6 || !phone.All(c => char.IsAsciiDigit(c) || c is '+' or ' ' or '-' or '(' or ')'))
        {
            return Result<Organization>.Failure(Error.Validation("A valid phone number is required."));
        }

        var email = profile.ContactEmail?.Trim();
        if (email is null || email.Length > MaxEmailLength || !MailAddress.TryCreate(email, out var address) || address.Address != email)
        {
            return Result<Organization>.Failure(Error.Validation("A valid email address is required."));
        }

        if (profile.Location is { IsInsideServiceExtent: false })
        {
            return Result<Organization>.Failure(Error.Validation("The location must be inside the West Bank or the Gaza Strip."));
        }

        var offerings = profile.Offerings ?? [];
        if (offerings.Count > capabilities.Count
            || offerings.Any(o => o is null || !capabilities.Contains(o.Capability) || o.Capacity is < 0 or > MaxOfferingCapacity)
            || offerings.DistinctBy(o => o.Capability).Count() != offerings.Count)
        {
            return Result<Organization>.Failure(Error.Validation("Each offering must belong to one of the organisation's capabilities, once, with a capacity between 0 and 1,000,000."));
        }

        Offering[] cleanOfferings = [.. offerings.Select(o => o with { Description = CleanText(o.Description, MaxOfferingLength) ?? string.Empty })];
        if (cleanOfferings.Any(o => o.Description.Length == 0))
        {
            return Result<Organization>.Failure(Error.Validation($"Each offering needs a description of up to {MaxOfferingLength} characters."));
        }

        string? registrationNumber = null;
        if (!string.IsNullOrWhiteSpace(profile.RegistrationNumber)
            && (registrationNumber = CleanText(profile.RegistrationNumber, MaxRegistrationNumberLength)) is null)
        {
            return Result<Organization>.Failure(Error.Validation($"The registration number can have up to {MaxRegistrationNumberLength} characters."));
        }

        return Result<Organization>.Success(new Organization
        {
            Name = name,
            Type = profile.Type,
            ParentId = parent?.Id,
            Capabilities = [.. capabilities.Distinct()],
            Coverage = [.. coverage.Distinct()],
            ContactName = contactName,
            ContactPhone = phone,
            ContactEmail = email,
            RegistrationNumber = registrationNumber,
            Latitude = profile.Location?.Latitude,
            Longitude = profile.Location?.Longitude,
            Offerings = cleanOfferings,
            RegisteredBy = registeredBy,
            RegisteredAt = now,
        });
    }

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
        if (to is OrganizationStatus.Rejected or OrganizationStatus.Suspended && (cleanReason = CleanText(reason, MaxReasonLength)) is null)
        {
            return Result.Failure(Error.Validation($"A reason of up to {MaxReasonLength} characters is required."));
        }

        Status = to;
        DecidedBy = actor;
        DecidedAt = now;
        StatusReason = cleanReason;
        return Result.Success();
    }

    /// <summary>Trimmed text within the limit, without control or invisible formatting characters (such as bidi overrides); otherwise null.</summary>
    private static string? CleanText(string? value, int maxLength)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text)
            || text.Length > maxLength
            || text.Any(c => char.IsControl(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format)
            ? null
            : text;
    }
}
