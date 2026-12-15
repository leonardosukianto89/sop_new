using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Tests;

public sealed class AuditTrailTests
{
    [Fact]
    public async Task Audit_events_are_hash_chained_and_append_only()
    {
        await using var db = CreateDatabase();
        db.AuditLogs.Add(new AuditLog
        {
            Action = "CREATE",
            Resource = "TEST",
            Summary = "First"
        });
        await db.SaveChangesAsync();
        db.AuditLogs.Add(new AuditLog
        {
            Action = "UPDATE",
            Resource = "TEST",
            Summary = "Second"
        });
        await db.SaveChangesAsync();

        var events = await db.AuditLogs.OrderBy(x => x.Id).ToListAsync();
        Assert.Equal(2, events.Count);
        Assert.Equal(64, events[0].EventHash?.Length);
        Assert.Equal(events[0].EventHash, events[1].PreviousHash);

        events[0].Summary = "Tampered";
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Structured_payload_redacts_credentials()
    {
        await using var db = CreateDatabase();
        var service = new AuditService(db);

        await service.WriteAsync(
            null,
            "CONFIG_TEST",
            "SETTING",
            "smtp",
            "Test configuration",
            before: new { Username = "mailer", Password = "secret-value" },
            after: new { ApiToken = "raw-token", Host = "smtp.example.test" });

        var audit = await db.AuditLogs.SingleAsync();
        Assert.DoesNotContain("secret-value", audit.BeforeJson);
        Assert.DoesNotContain("raw-token", audit.AfterJson);
        Assert.Contains("[REDACTED]", audit.BeforeJson);
        Assert.Contains("[REDACTED]", audit.AfterJson);
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }
}
