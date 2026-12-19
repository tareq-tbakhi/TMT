using Medaigency.Organizations.Domain;

namespace Medaigency.Organizations.UnitTests;

internal static class TestData
{
    public const string Registrant = "registrant-sub";
    public const string Supervisor = "supervisor-sub";
    public static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    public static OrganizationProfile Profile(string name = "Civil Defence", string[]? coverage = null) =>
        new(name, OrganizationType.Agency, [Capability.FireAndRescue], coverage ?? ["hebron"],
            "Rana Saleh", "+970 59 123 4567", "focal@example.org", "PS-12345", BriefDescription: "Fire and rescue for Hebron.", NameAr: "الدفاع المدني");

    public static Organization Registered(string name = "Civil Defence", Organization? parent = null) =>
        Organization.Register(Profile(name), parent, Registrant, Now).Value!;

    public static Organization Approved(string name = "Ministry of Health")
    {
        var organization = Registered(name);
        organization.Approve(null, Supervisor, Now);
        return organization;
    }
}
