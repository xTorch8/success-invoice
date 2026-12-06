using Moq;
using SuccessInvoice.Domain.Exceptions;
using SuccessInvoice.DTOs.Customers;
using SuccessInvoice.DTOs.Products;
using SuccessInvoice.Repositories.Interfaces;
using SuccessInvoice.Services.Interfaces;
using Xunit;

namespace SuccessInvoice.Tests;

public sealed class TenantIsolationAndSortingTests
{
    [Fact]
    public async Task CustomerService_EnforcesStrictTenantIsolation_AndPerColumnSorting()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();
        var auditMock = new Mock<IAuditLogService>();

        var fakeUserA = new FakeCurrentUserService { UserId = userA, Email = "a@test.com" };
        await using (var dbA = TestDbHelper.CreateDbContext(fakeUserA, dbName))
        {
            var svcA = new CustomerService(new CustomerRepository(dbA), auditMock.Object);
            await svcA.CreateAsync(userA, new CustomerRequest("C-002", "Zeta Corp", "z@test.com", null, null, null, new() { ["Tier"] = "Gold" }));
            await svcA.CreateAsync(userA, new CustomerRequest("C-001", "Alpha Ltd", "a@test.com", null, null, null, null));

            // Duplicate code within same tenant fails
            await Assert.ThrowsAsync<ConflictException>(() =>
                svcA.CreateAsync(userA, new CustomerRequest("C-001", "Alpha Duplicate", null, null, null, null, null)));
        }

        // User B can reuse code C-001 and must never see User A's customers
        var fakeUserB = new FakeCurrentUserService { UserId = userB, Email = "b@test.com" };
        await using (var dbB = TestDbHelper.CreateDbContext(fakeUserB, dbName))
        {
            var svcB = new CustomerService(new CustomerRepository(dbB), auditMock.Object);
            await svcB.CreateAsync(userB, new CustomerRequest("C-001", "Beta User B", null, null, null, null, null));

            var listB = await svcB.GetPagedAsync(userB, new CustomerQueryRequest());
            Assert.Single(listB.Items);
            Assert.Equal("Beta User B", listB.Items[0].FullName);
        }

        // Verify per-column ascending/descending sorting & pagination validation for User A
        await using (var dbA2 = TestDbHelper.CreateDbContext(fakeUserA, dbName))
        {
            var svcA = new CustomerService(new CustomerRepository(dbA2), auditMock.Object);

            var asc = await svcA.GetPagedAsync(userA, new CustomerQueryRequest
            {
                SortBy = "fullName",
                SortDirection = "asc",
                PageSize = 999 // Invalid pageSize must normalize to default 10
            });
            Assert.Equal(10, asc.PageSize);
            Assert.Equal(2, asc.TotalCount);
            Assert.Equal("Alpha Ltd", asc.Items[0].FullName);
            Assert.Equal("Zeta Corp", asc.Items[1].FullName);

            var desc = await svcA.GetPagedAsync(userA, new CustomerQueryRequest
            {
                SortBy = "customerCode",
                SortDirection = "desc",
                PageSize = 25
            });
            Assert.Equal(25, desc.PageSize);
            Assert.Equal("C-002", desc.Items[0].CustomerCode);
            Assert.Equal("C-001", desc.Items[1].CustomerCode);
        }
    }

    [Fact]
    public async Task ProductService_SortsByBasePriceAscendingAndDescending()
    {
        var userId = Guid.NewGuid();
        var fakeUser = new FakeCurrentUserService { UserId = userId };
        await using var db = TestDbHelper.CreateDbContext(fakeUser);
        var auditMock = new Mock<IAuditLogService>();
        var svc = new ProductService(new ProductRepository(db), auditMock.Object);

        await svc.CreateAsync(userId, new ProductRequest("P-1", "Cheap", null, "pcs", 2m, 10m, 0m, "USD", null));
        await svc.CreateAsync(userId, new ProductRequest("P-2", "Expensive", null, "pcs", 50m, 250m, 10m, "USD", null));
        await svc.CreateAsync(userId, new ProductRequest("P-3", "Medium", null, "box", 10m, 75m, 5m, "USD", null));

        var asc = await svc.GetPagedAsync(userId, new ProductQueryRequest { SortBy = "basePrice", SortDirection = "asc" });
        Assert.Equal([10m, 75m, 250m], asc.Items.Select(x => x.BasePrice).ToArray());

        var desc = await svc.GetPagedAsync(userId, new ProductQueryRequest { SortBy = "basePrice", SortDirection = "desc" });
        Assert.Equal([250m, 75m, 10m], desc.Items.Select(x => x.BasePrice).ToArray());
    }
}

