namespace Medaigency.Identity.Application;

public interface ICurrentUser
{
    string Subject { get; }

    IReadOnlyCollection<string> Roles { get; }
}
