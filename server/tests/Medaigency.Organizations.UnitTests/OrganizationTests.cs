using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;
using static Medaigency.Organizations.UnitTests.TestData;

namespace Medaigency.Organizations.UnitTests;

public sealed class OrganizationTests
{
    [Fact]
    public void Register_starts_pending_and_records_who_and_when()
    {
        var organization = Registered();

        Assert.Equal(OrganizationStatus.Pending, organization.Status);
        Assert.Equal(Registrant, organization.RegisteredBy);
        Assert.Equal(Now, organization.RegisteredAt);
    }

    [Fact]
    public void Register_trims_text_and_removes_duplicates()
    {
        var profile = Profile("  Civil Defence  ", ["hebron", "hebron"]) with { Capabilities = [Capability.Water, Capability.Water] };

        var organization = Organization.Register(profile, null, Registrant, Now).Value!;

        Assert.Equal("Civil Defence", organization.Name);
        Assert.Equal(["hebron"], organization.Coverage);
        Assert.Equal([Capability.Water], organization.Capabilities);
    }

    [Theory]
    [InlineData("name", "")]
    [InlineData("name", "Civil\u202EDefence")]
    [InlineData("phone", "12")]
    [InlineData("phone", "+970 59 ABC 4567")]
    [InlineData("email", "not-an-email")]
    [InlineData("email", "Rana <focal@example.org>")]
    public void Register_rejects_invalid_details(string field, string value)
    {
        var profile = field switch
        {
            "name" => Profile(value),
            "phone" => Profile() with { ContactPhone = value },
            _ => Profile() with { ContactEmail = value },
        };

        Assert.Equal(Error.ValidationCode, Organization.Register(profile, null, Registrant, Now).Error?.Code);
    }

    [Fact]
    public void Register_rejects_a_name_over_the_limit() =>
        Assert.Equal(Error.ValidationCode, Organization.Register(Profile(new string('a', Organization.MaxNameLength + 1)), null, Registrant, Now).Error?.Code);

    [Fact]
    public void Register_rejects_an_unknown_governorate() =>
        Assert.Equal(Error.ValidationCode, Organization.Register(Profile(coverage: ["atlantis"]), null, Registrant, Now).Error?.Code);

    [Fact]
    public void Register_under_a_parent_that_is_not_approved_is_a_conflict() =>
        Assert.Equal(Error.ConflictCode, Organization.Register(Profile("Rafidia Hospital"), Registered("Ministry of Health"), Registrant, Now).Error?.Code);

    [Fact]
    public void Register_under_an_approved_parent_links_the_parent()
    {
        var parent = Approved();

        Assert.Equal(parent.Id, Registered("Rafidia Hospital", parent).ParentId);
    }

    [Fact]
    public void The_registrant_cannot_approve_their_own_registration() =>
        Assert.Equal(Error.ConflictCode, Registered().Approve(null, Registrant, Now).Error?.Code);

    [Fact]
    public void Approve_suspend_and_reinstate_follow_the_lifecycle()
    {
        var organization = Registered();

        Assert.True(organization.Approve(null, Supervisor, Now).IsSuccess);
        Assert.Equal(Error.ConflictCode, organization.Approve(null, Supervisor, Now).Error?.Code);
        Assert.True(organization.Suspend("Duplicate of another record", Supervisor, Now).IsSuccess);
        Assert.Equal("Duplicate of another record", organization.StatusReason);
        Assert.True(organization.Reinstate(null, Supervisor, Now).IsSuccess);
        Assert.Equal(OrganizationStatus.Approved, organization.Status);
        Assert.Null(organization.StatusReason);
        Assert.Equal(Supervisor, organization.DecidedBy);
    }

    [Fact]
    public void Suspend_and_reject_need_a_reason()
    {
        Assert.Equal(Error.ValidationCode, Approved().Suspend(" ", Supervisor, Now).Error?.Code);
        Assert.Equal(Error.ValidationCode, Registered().Reject("", Supervisor, Now).Error?.Code);
    }

    [Fact]
    public void Reject_closes_a_pending_registration()
    {
        var organization = Registered();

        Assert.True(organization.Reject("Not a licensed provider", Supervisor, Now).IsSuccess);
        Assert.Equal(Error.ConflictCode, organization.Approve(null, Supervisor, Now).Error?.Code);
    }

    [Fact]
    public void A_child_cannot_be_approved_or_reinstated_under_a_suspended_parent()
    {
        var parent = Approved();
        var child = Registered("Rafidia Hospital", parent);
        parent.Suspend("Under review", Supervisor, Now);

        Assert.Equal(Error.ConflictCode, child.Approve(parent, Supervisor, Now).Error?.Code);
        Assert.Equal(Error.ConflictCode, child.Approve(null, Supervisor, Now).Error?.Code);
    }

    [Fact]
    public void Register_needs_a_brief_description_and_sets_default_permissions()
    {
        Assert.Equal(Error.ValidationCode, Organization.Register(Profile() with { BriefDescription = " " }, null, Registrant, Now).Error?.Code);

        var organization = Registered();
        Assert.Equal(["incidents", "map"], organization.PermittedModules);
        Assert.Equal(["hebron"], organization.PermittedRegions);
        Assert.Equal(25, organization.MaxUsers);
    }

    [Theory]
    [InlineData("site-outside")]
    [InlineData("contact-email")]
    [InlineData("language")]
    [InlineData("response")]
    [InlineData("duplicate-kind")]
    [InlineData("bad-code")]
    public void Register_rejects_an_invalid_profile_part(string part)
    {
        var profile = part switch
        {
            "site-outside" => Profile() with { Sites = [new Site("Station", 40.0, 35.2)] },
            "contact-email" => Profile() with { AdminContact = new Contact("Lina", "+970 59 111 1111", "lina​@example.org") },
            "language" => Profile() with { Languages = ["xx"] },
            "response" => Profile() with { ResponseMinutes = 5000 },
            "duplicate-kind" => Profile() with { Offerings = [new(Capability.FireAndRescue, "A", 1, "fire-engine"), new(Capability.FireAndRescue, "B", 2, "fire-engine")] },
            _ => Profile() with { FieldWork = new FieldWork(true, ["Rescue Team"]) },
        };

        Assert.Equal(Error.ValidationCode, Organization.Register(profile, null, Registrant, Now).Error?.Code);
    }

    [Fact]
    public void Field_details_are_dropped_when_the_organisation_does_not_work_in_the_field()
    {
        var organization = Organization.Register(Profile() with { FieldWork = new FieldWork(false, ["rescue-team"], 40, 5) }, null, Registrant, Now).Value!;

        Assert.False(organization.WorksInField);
        Assert.Empty(organization.FieldTeamTypes);
        Assert.Null(organization.FieldStaff);
    }

    [Fact]
    public void A_failed_update_changes_nothing()
    {
        var organization = Registered();

        var result = organization.UpdateProfile(Profile("New name") with { ContactEmail = "bad" }, Supervisor, Now);

        Assert.False(result.IsSuccess);
        Assert.Equal("Civil Defence", organization.Name);
        Assert.Null(organization.ChangedBy);
    }

    [Fact]
    public void Suspend_a_pending_organisation_is_a_conflict() =>
        Assert.Equal(Error.ConflictCode, Registered().Suspend("Reason", Supervisor, Now).Error?.Code);
}
