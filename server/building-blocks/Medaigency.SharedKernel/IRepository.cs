namespace Medaigency.SharedKernel;

/// <summary>Loads an aggregate, tracked, in order to change it. Reading and writing are split so each repository declares only what it uses.</summary>
public interface IReadRepository<T>
    where T : Entity
{
    Task<T?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>Adds a new aggregate. <see cref="IUnitOfWork"/> saves it.</summary>
public interface IWriteRepository<in T>
    where T : Entity
{
    void Add(T entity);
}
