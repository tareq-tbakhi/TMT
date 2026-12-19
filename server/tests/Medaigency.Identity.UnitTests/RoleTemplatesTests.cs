using Medaigency.Identity.Domain;

namespace Medaigency.Identity.UnitTests;

public sealed class RoleTemplatesTests
{
    private static readonly string[] NeverAssignable = ["system-admin", "eoc-supervisor", "ethics-reviewer", "citizen"];

    private static readonly string[] AllCapabilities =
        ["MedicalEmergency", "AmbulanceTransport", "HospitalBeds", "Blood", "FireAndRescue", "RoadAndPolice", "Shelter", "Food", "Water", "AnimalRescue",
         "DebrisClearing", "PrimaryCare", "PsychosocialSupport", "NonFoodItems", "MedicinesAndSupplies", "Evacuation", "ExplosiveOrdnance"];

    [Theory]
    [InlineData("Ministry")]
    [InlineData("Agency")]
    [InlineData("Facility")]
    [InlineData("FieldUnit")]
    [InlineData("Ngo")]
    [InlineData("CommunityGroup")]
    [InlineData("PrivateProvider")]
    [InlineData("LocalAuthority")]
    [InlineData("InternationalOrg")]
    public void Platform_roles_are_never_given_from_the_portal(string type)
    {
        Assert.DoesNotContain(RoleTemplates.Assignable(type, AllCapabilities, byPlatformAdmin: true), NeverAssignable.Contains);
        Assert.DoesNotContain(RoleTemplates.OrgAdmin, RoleTemplates.Assignable(type, AllCapabilities, byPlatformAdmin: false));
        Assert.Contains(RoleTemplates.OrgAdmin, RoleTemplates.Assignable(type, AllCapabilities, byPlatformAdmin: true));
    }

    [Fact]
    public void An_unknown_type_gives_no_roles() =>
        Assert.Empty(RoleTemplates.Assignable("Something", AllCapabilities, byPlatformAdmin: true));

    [Fact]
    public void An_ambulance_service_or_un_agency_cannot_create_police_accounts()
    {
        Assert.Equal(["response-crew"], RoleTemplates.Assignable("FieldUnit", ["AmbulanceTransport", "MedicalEmergency"], byPlatformAdmin: false));
        Assert.Equal(["crisis-coordinator", "information-officer"], RoleTemplates.Assignable("Agency", ["Shelter", "Food", "Water"], byPlatformAdmin: false));
        Assert.Equal(["blood-bank-officer"], RoleTemplates.Assignable("Facility", ["Blood"], byPlatformAdmin: false));
    }
}
