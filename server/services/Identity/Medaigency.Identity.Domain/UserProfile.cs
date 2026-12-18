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

    public static UserProfile Create(string subject, Guid organizationId, string email, string firstName, string lastName, string role, string createdBy, DateTimeOffset now) => new()
    {
        Subject = subject,
        OrganizationId = organizationId,
        Email = email.Trim().ToLowerInvariant(),
        FirstName = firstName.Trim(),
        LastName = lastName.Trim(),
        Role = role,
        CreatedBy = createdBy,
        CreatedAt = now,
    };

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

        IsDisabled = disabled;
        ChangedBy = actor;
        ChangedAt = now;
        return Result.Success();
    }

    private static bool IsName(string? value) =>
        value?.Trim() is { Length: > 0 and <= MaxNameLength } clean && !clean.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
}
