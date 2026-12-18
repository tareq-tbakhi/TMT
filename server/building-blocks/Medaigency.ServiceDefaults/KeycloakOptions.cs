namespace Medaigency.ServiceDefaults;

public sealed class KeycloakOptions
{
    public const string SectionName = "Keycloak";

    /// <summary>The realm URL as browsers see it; it is the token issuer (for example http://localhost:8080/realms/medaigency).</summary>
    public string Authority { get; init; } = string.Empty;

    public string Audience { get; init; } = string.Empty;

    /// <summary>
    /// Optional: where this service fetches the realm metadata and signing keys when that address differs from the issuer,
    /// as inside Docker (http://keycloak:8080/realms/medaigency/.well-known/openid-configuration).
    /// </summary>
    public string? MetadataAddress { get; init; }
}
