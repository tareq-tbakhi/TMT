using Medaigency.SharedKernel;

namespace Medaigency.Identity.Domain;

/// <summary>
/// A staff member of an organisation: the link between a Keycloak user and the organisation they work for, with the one
/// role their organisation gave them. Keycloak holds the credentials; this record holds the membership.
/// </summary>
public sealed class UserProfile : Entity
{
    public const int MaxNameLength = 100;
    public const int MaxEmailLength = 254;
    public const int MaxPhoneLength = 32;
    public const int MaxSkills = 10;

    /// <summary>End-dated accounts (volunteers, partners) run for at most a year before someone renews them.</summary>
    public const int MaxAccessDays = 366;

    /// <summary>Who disables an account whose end date has passed.</summary>
    public const string ExpiryActor = "system:expiry";

    private UserProfile()
    {
    }

    /// <summary>The Keycloak user id (the token's "sub" claim).</summary>
    public string Subject { get; private set; } = string.Empty;

    public Guid OrganizationId { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    /// <summary>The realm role given through the organisation's role template.</summary>
    public string Role { get; private set; } = string.Empty;

    public bool IsDisabled { get; private set; }

    /// <summary>A phone the field can be reached on.</summary>
    public string? Phone { get; private set; }

    /// <summary>The field team of the same organisation the member belongs to.</summary>
    public Guid? TeamId { get; private set; }

    /// <summary>Skill lookup codes, such as paramedic or driver.</summary>
    public string[] Skills { get; private set; } = [];

    /// <summary>Last day the account may be used; the expiry job disables it after that. Required for volunteers.</summary>
    public DateOnly? AccessUntil { get; private set; }

    public string CreatedBy { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public string? ChangedBy { get; private set; }

    public DateTimeOffset? ChangedAt { get; private set; }

    /// <summary>Checks a new member before the Keycloak account is made.</summary>
    public static Result Validate(string? email, string? firstName, string? lastName)
    {
        if (!IsName(firstName) || !IsName(lastName))
        {
            return Result.Failure(Error.Validation($"A first and last name of up to {MaxNameLength} characters are required."));
        }

        // Plain ASCII without quotes or spaces: no look-alike, invisible or right-to-left characters in sign-in names.
        var clean = email?.Trim();
        return string.IsNullOrEmpty(clean) || clean.Length > MaxEmailLength || !clean.All(c => c is > ' ' and < '\x7f' and not '"')
            || !System.Net.Mail.MailAddress.TryCreate(clean, out var parsed) || parsed.Address != clean
            ? Result.Failure(Error.Validation("A valid email address is required."))
            : Result.Success();
    }

    /// <summary>Checks the details a new member starts with (role, team, skills, phone, end date) before the account is made.</summary>
    public static Result ValidateDetails(MemberDetails details, DateTimeOffset now) => new UserProfile().ApplyDetails(details, now);

    public static UserProfile Create(string subject, Guid organizationId, string email, string firstName, string lastName, MemberDetails details, string createdBy, DateTimeOffset now)
    {
        var member = new UserProfile
        {
            Subject = subject,
            OrganizationId = organizationId,
            Email = email.Trim().ToLowerInvariant(),
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            CreatedBy = createdBy,
            CreatedAt = now,
        };
        var applied = member.ApplyDetails(details, now);
        return applied.IsSuccess ? member : throw new ArgumentException(applied.Error.Message, nameof(details));
    }

    public Result SetDisabled(bool disabled, string actor, DateTimeOffset now)
    {
        if (actor == Subject)
        {
            return Result.Failure(Error.Conflict("You cannot disable or enable your own account."));
        }

        if (IsDisabled == disabled)
        {
            return Result.Failure(Error.Conflict(disabled ? "The account is already disabled." : "The account is already enabled."));
        }

        if (!disabled && HasExpired(now))
        {
            return Result.Failure(Error.Conflict("The account's end date has passed: extend it first."));
        }

        IsDisabled = disabled;
        ChangedBy = actor;
        ChangedAt = now;
        return Result.Success();
    }

    /// <summary>
    /// Role, team, skills, phone and end date, set by an admin. Nobody changes their own account here, so an admin can
    /// neither raise nor lock out themselves. Team and skills are checked against the organisation by the caller.
    /// </summary>
    public Result UpdateDetails(MemberDetails details, string actor, DateTimeOffset now)
    {
        if (actor == Subject)
        {
            return Result.Failure(Error.Conflict("You cannot change your own account."));
        }

        var applied = ApplyDetails(details, now);
        if (applied.IsSuccess)
        {
            ChangedBy = actor;
            ChangedAt = now;
        }

        return applied;
    }

    private Result ApplyDetails(MemberDetails details, DateTimeOffset now)
    {
        var phone = details.Phone?.Trim();
        if (phone is { Length: > 0 } && (phone.Length > MaxPhoneLength || phone.Count(char.IsAsciiDigit) < 6
            || !phone.All(c => char.IsAsciiDigit(c) || c is '+' or ' ' or '-' or '(' or ')')))
        {
            return Result.Failure(Error.Validation("The phone may hold digits, spaces, + - ( ) and at least 6 digits."));
        }

        var skills = (details.Skills ?? []).Distinct(StringComparer.Ordinal).ToArray();
        if (skills.Length > MaxSkills || skills.Any(s => s is not { Length: > 0 and <= 64 }))
        {
            return Result.Failure(Error.Validation($"Up to {MaxSkills} skills."));
        }

        var today = DateOnly.FromDateTime(now.UtcDateTime);
        if (details.AccessUntil is { } until && (until < today || until > today.AddDays(MaxAccessDays)))
        {
            return Result.Failure(Error.Validation($"The end date must be between today and {MaxAccessDays} days from now."));
        }

        if (details.AccessUntil is null && details.Role == RoleTemplates.Volunteer)
        {
            return Result.Failure(Error.Validation("Volunteer accounts need an end date."));
        }

        Role = details.Role;
        TeamId = details.TeamId;
        Skills = skills;
        Phone = phone is { Length: > 0 } ? phone : null;
        AccessUntil = details.AccessUntil;
        return Result.Success();
    }

    public bool HasExpired(DateTimeOffset now) => AccessUntil is { } until && until < DateOnly.FromDateTime(now.UtcDateTime);

    /// <summary>The expiry job disables an account the day after its end date.</summary>
    public void Expire(DateTimeOffset now)
    {
        IsDisabled = true;
        ChangedBy = ExpiryActor;
        ChangedAt = now;
    }

    /// <summary>A new one-time password and authenticator were required; who asked is recorded.</summary>
    public Result RecordSignInReset(string actor, DateTimeOffset now)
    {
        if (actor == Subject)
        {
            return Result.Failure(Error.Conflict("You cannot reset your own sign-in here."));
        }

        ChangedBy = actor;
        ChangedAt = now;
        return Result.Success();
    }

    private static bool IsName(string? value) =>
        value?.Trim() is { Length: > 0 and <= MaxNameLength } clean && !clean.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
}

/// <summary>What an admin sets on a member after adding them.</summary>
public sealed record MemberDetails(string Role, Guid? TeamId, IReadOnlyCollection<string>? Skills, string? Phone, DateOnly? AccessUntil);
