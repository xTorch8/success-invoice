using Microsoft.EntityFrameworkCore;
using SuccessInvoice.Infrastructure.Data;
using SuccessInvoice.Infrastructure.Identity;

namespace SuccessInvoice.Tests;

public sealed class FakeCurrentUserService : ICurrentUserService
{
    public Guid? UserId { get; set; }
    public string? Email { get; set; }
    public bool IsAuthenticated => UserId.HasValue;
    public bool IsAdmin { get; set; }
    public string? IpAddress { get; set; } = "127.0.0.1";
    public string CorrelationId { get; set; } = "test-correlation-id";
}

public static class TestDbHelper
{
    public static ApplicationDbContext CreateDbContext(FakeCurrentUserService? currentUser = null, string? dbName = null)
    {
        var user = currentUser ?? new FakeCurrentUserService { UserId = Guid.NewGuid(), Email = "user@test.com" };
        var interceptor = new AuditingSaveChangesInterceptor(user);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(dbName ?? Guid.NewGuid().ToString("N"))
            .AddInterceptors(interceptor)
            .Options;

        return new ApplicationDbContext(options, user);
    }
}

