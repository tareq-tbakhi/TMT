using Medaigency.SharedKernel;

namespace Medaigency.Identity.Application;

/// <summary>
/// A new account in the identity provider. The user must change the password and set up an authenticator at first
/// sign-in. OrganizationId goes into the token as org_id, so every service knows the caller's organisation.
/// </summary>
public sealed record NewAccount(string Email, string FirstName, string LastName, string Role, string TemporaryPassword, Guid OrganizationId);

/// <summary>
/// The roles given to an account directly in the identity provider: realm roles other than the realm's default set, and
/// whether any client role was given (such as realm-management, which only platform staff hold).
/// </summary>
public sealed record AccountRoles(IReadOnlyList<string> Realm, bool HasClientRoles);

/// <summary>Port to Keycloak's admin API, implemented in Infrastructure.</summary>
public interface IIdentityProvider
{
    /// <summary>Creates the account with the role; returns its id, or Conflict when the email is already taken.</summary>
    Task<Result<string>> CreateAccountAsync(NewAccount account, CancellationToken cancellationToken);

    /// <summary>Best effort: removes an account whose membership could not be saved.</summary>
    Task DeleteAccountAsync(string subject, CancellationToken cancellationToken);

    /// <summary>
    /// The account's roles as Keycloak holds them: a role given in Keycloak alone (system-admin, say) never shows in our
    /// records. Null when the account no longer exists.
    /// </summary>
    Task<AccountRoles?> GetRolesAsync(string subject, CancellationToken cancellationToken);

    /// <summary>Enables or disables the account; disabling also ends its sessions. Disabling an account Keycloak no longer has succeeds.</summary>
    Task SetEnabledAsync(string subject, bool enabled, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces one realm role with another and ends the sessions, so the new role applies from the next sign-in. The
    /// old role goes first: a failure part-way leaves less access, never both roles. Calling it again with the roles
    /// swapped undoes it.
    /// </summary>
    Task ChangeRoleAsync(string subject, string oldRole, string newRole, CancellationToken cancellationToken);

    /// <summary>
    /// Sets a one-time password, removes the authenticator and requires both again at the next sign-in; ends the
    /// sessions. For a lost phone or a forgotten password.
    /// </summary>
    Task ResetSignInAsync(string subject, string temporaryPassword, CancellationToken cancellationToken);
}
