using Medaigency.Identity.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Medaigency.Identity.UnitTests;

public sealed class IdentitySchemaTests
{
    [Fact]
    public void The_migrations_match_the_model()
    {
        using var db = new IdentityServiceDbContext(new DbContextOptionsBuilder<IdentityServiceDbContext>().UseNpgsql("Host=unused").Options);

        Assert.False(db.Database.HasPendingModelChanges());
    }
}
