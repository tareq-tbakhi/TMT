using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Organizations.Application;

public sealed record LookupDto(Guid Id, LookupKind Kind, string Code, string NameEn, string NameAr, Capability? Category, bool IsActive);

public sealed record CreateLookupCommand(LookupKind Kind, string Code, string NameEn, string NameAr, Capability? Category);

/// <summary>IsActive left out keeps the lookup as it is.</summary>
public sealed record UpdateLookupCommand(string NameEn, string NameAr, bool? IsActive = null);

public interface ILookupRepository : IReadRepository<Lookup>, IWriteRepository<Lookup>
{
    Task<IReadOnlyList<Lookup>> ListAsync(bool includeInactive, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(LookupKind kind, string code, CancellationToken cancellationToken);
}

/// <summary>Reference data: everyone signed in reads the active lookups; the System Administrator adds, renames and retires them.</summary>
public interface ILookupService
{
    Task<IReadOnlyList<LookupDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken);

    Task<Result<LookupDto>> CreateAsync(CreateLookupCommand command, CancellationToken cancellationToken);

    Task<Result<LookupDto>> UpdateAsync(Guid id, UpdateLookupCommand command, CancellationToken cancellationToken);
}

internal sealed class LookupService(ILookupRepository lookups, IUnitOfWork unitOfWork) : ILookupService
{
    public async Task<IReadOnlyList<LookupDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken) =>
        [.. (await lookups.ListAsync(includeInactive, cancellationToken)).Select(ToDto)];

    public async Task<Result<LookupDto>> CreateAsync(CreateLookupCommand command, CancellationToken cancellationToken)
    {
        var created = Lookup.Create(command.Kind, command.Code?.Trim(), command.NameEn, command.NameAr, command.Category);
        if (!created.IsSuccess)
        {
            return Result<LookupDto>.Failure(created.Error);
        }

        if (await lookups.ExistsAsync(created.Value.Kind, created.Value.Code, cancellationToken))
        {
            return Result<LookupDto>.Failure(Error.Conflict("This code is already used for this kind of lookup."));
        }

        lookups.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<LookupDto>.Success(ToDto(created.Value));
    }

    public async Task<Result<LookupDto>> UpdateAsync(Guid id, UpdateLookupCommand command, CancellationToken cancellationToken)
    {
        if (await lookups.GetForUpdateAsync(id, cancellationToken) is not { } lookup)
        {
            return Result<LookupDto>.Failure(Error.NotFound);
        }

        var renamed = lookup.Rename(command.NameEn, command.NameAr);
        if (!renamed.IsSuccess)
        {
            return Result<LookupDto>.Failure(renamed.Error);
        }

        if (command.IsActive is { } active)
        {
            lookup.SetActive(active);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<LookupDto>.Success(ToDto(lookup));
    }

    internal static LookupDto ToDto(Lookup lookup) =>
        new(lookup.Id, lookup.Kind, lookup.Code, lookup.NameEn, lookup.NameAr, lookup.Category, lookup.IsActive);
}
