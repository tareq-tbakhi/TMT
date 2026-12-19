using Medaigency.SharedKernel;

namespace Medaigency.Organizations.Domain;

public enum LookupKind
{
    /// <summary>A kind of service within a capability, such as an advanced life support ambulance.</summary>
    ServiceKind,
    CapacityUnit,
    TeamType,
    Skill,
}

/// <summary>
/// Reference data both the platform and stakeholders pick from, kept by the System Administrator instead of code.
/// The code never changes once in use; a lookup is retired by deactivating it, so stored references stay valid.
/// </summary>
public sealed class Lookup : Entity
{
    public const int MaxCodeLength = 48;
    public const int MaxNameLength = 100;

    private Lookup()
    {
    }

    public LookupKind Kind { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    public string NameAr { get; private set; } = string.Empty;

    /// <summary>The capability a service kind belongs to; null for every other kind.</summary>
    public Capability? Category { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static Result<Lookup> Create(LookupKind kind, string? code, string? nameEn, string? nameAr, Capability? category)
    {
        if (!Enum.IsDefined(kind))
        {
            return Result<Lookup>.Failure(Error.Validation("Unknown kind of lookup."));
        }

        if ((kind == LookupKind.ServiceKind) != (category is not null) || (category is { } c && !Enum.IsDefined(c)))
        {
            return Result<Lookup>.Failure(Error.Validation("A service kind needs a capability; other lookups have none."));
        }

        if (!Text.IsCode(code))
        {
            return Result<Lookup>.Failure(Error.Validation($"The code is lower-case letters, digits and hyphens, up to {MaxCodeLength} characters."));
        }

        var lookup = new Lookup { Kind = kind, Code = code!, Category = category };
        var named = lookup.Rename(nameEn, nameAr);
        return named.IsSuccess ? Result<Lookup>.Success(lookup) : Result<Lookup>.Failure(named.Error);
    }

    public Result Rename(string? nameEn, string? nameAr)
    {
        var en = Text.Clean(nameEn, MaxNameLength);
        var ar = Text.Clean(nameAr, MaxNameLength);
        if (en is null || ar is null)
        {
            return Result.Failure(Error.Validation($"An English and an Arabic name of up to {MaxNameLength} characters are required."));
        }

        NameEn = en;
        NameAr = ar;
        return Result.Success();
    }

    public void SetActive(bool active) => IsActive = active;
}
