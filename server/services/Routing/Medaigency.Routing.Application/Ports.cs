using Medaigency.Routing.Domain;

namespace Medaigency.Routing.Application;

/// <summary>Turns report text into an incident type, severity and needed capabilities. Today a rule-based simulation; later the AI service.</summary>
public interface IIncidentClassifier
{
    Classification Classify(string text);
}

/// <summary>Approved organisations with the profile ranking needs. Implementations cache it.</summary>
public interface IResponderDirectory
{
    Task<IReadOnlyList<ResponderProfile>> GetApprovedAsync(CancellationToken cancellationToken);
}
