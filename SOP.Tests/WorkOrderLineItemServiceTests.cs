using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Service;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Service;

namespace SOP.Tests;

public sealed class WorkOrderLineItemServiceTests
{
    [Fact]
    public async Task Create_update_start_and_complete_nonstock_line_item()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var created = await service.CreateAsync(
            new CreateWorkOrderLineItemCommand(
                seed.WorkOrder.Id,
                seed.Product.Id,
                WorkOrderLineItemTypes.Material,
                "Power supply replacement",
                "EA",
                2.5m,
                40m),
            Principal(seed.Owner));
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.Equal(1, created.LineNumber);

        var line = await db.WorkOrderLineItems.SingleAsync();
        Assert.Equal(100m, line.PlannedCost);
        var updated = await service.UpdateAsync(
            new UpdateWorkOrderLineItemCommand(
                line.Id,
                seed.Product.Id,
                WorkOrderLineItemTypes.Material,
                "Power supply dan konektor replacement",
                "EA",
                3m,
                45.55m,
                line.Version),
            Principal(seed.Owner));
        Assert.True(updated.Succeeded, string.Join("; ", updated.Errors ?? []));

        await db.Entry(line).ReloadAsync();
        Assert.Equal(136.65m, line.PlannedCost);
        var assignment = new ServiceAssignment
        {
            WorkOrderId = seed.WorkOrder.Id,
            TechnicianUserId = seed.Technician.Id,
            SequenceNumber = 1,
            Role = ServiceAssignmentRoles.Technician,
            Status = ServiceAssignmentStatuses.Assigned,
            Instructions = "Pasang dan uji komponen pengganti.",
            ScheduledStart = seed.WorkOrder.ScheduledStart!.Value,
            ScheduledEnd = seed.WorkOrder.ScheduledEnd!.Value,
            CreatedBy = seed.Owner.Id,
            UpdatedBy = seed.Owner.Id
        };
        db.ServiceAssignments.Add(assignment);
        await db.SaveChangesAsync();

        var workOrderService = new WorkOrderService(
            db,
            new AllowAllPermissionChecker(),
            new TransactionNumberService(db),
            new AuditService(db));
        await db.Entry(seed.WorkOrder).ReloadAsync();
        Assert.True((await workOrderService.ChangeStatusAsync(
            new ChangeWorkOrderStatusCommand(
                seed.WorkOrder.Id,
                WorkOrderStatuses.Scheduled,
                null,
                seed.WorkOrder.Version),
            Principal(seed.Owner))).Succeeded);

        var assignmentService = new ServiceAssignmentService(
            db,
            new AllowAllPermissionChecker(),
            new AuditService(db));
        await db.Entry(assignment).ReloadAsync();
        Assert.True((await assignmentService.ChangeStatusAsync(
            new ChangeServiceAssignmentStatusCommand(
                assignment.Id,
                ServiceAssignmentStatuses.Accepted,
                null,
                assignment.Version),
            Principal(seed.Technician))).Succeeded);

        await db.Entry(seed.WorkOrder).ReloadAsync();
        Assert.True((await workOrderService.ChangeStatusAsync(
            new ChangeWorkOrderStatusCommand(
                seed.WorkOrder.Id,
                WorkOrderStatuses.InProgress,
                null,
                seed.WorkOrder.Version),
            Principal(seed.Owner))).Succeeded);

        await db.Entry(line).ReloadAsync();
        Assert.True((await service.ChangeStatusAsync(
            new ChangeWorkOrderLineItemStatusCommand(
                line.Id,
                WorkOrderLineItemStatuses.InProgress,
                null,
                null,
                line.Version),
            Principal(seed.Owner))).Succeeded);
        await db.Entry(line).ReloadAsync();
        var completed = await service.ChangeStatusAsync(
            new ChangeWorkOrderLineItemStatusCommand(
                line.Id,
                WorkOrderLineItemStatuses.Completed,
                2.75m,
                "Komponen terpasang dan lolos pengujian beban.",
                line.Version),
            Principal(seed.Owner));
        Assert.True(completed.Succeeded, string.Join("; ", completed.Errors ?? []));

        await db.Entry(line).ReloadAsync();
        Assert.Equal(WorkOrderLineItemStatuses.Completed, line.Status);
        Assert.Equal(2.75m, line.ActualQuantity);
        Assert.Equal(125.26m, line.ActualCost);
        Assert.NotNull(line.ActualStart);
        Assert.NotNull(line.ActualEnd);
        Assert.Equal(4, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.WorkOrderLineItem));
    }

    [Fact]
    public async Task Material_or_service_requires_active_product()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);

        var result = await Service(db).CreateAsync(
            new CreateWorkOrderLineItemCommand(
                seed.WorkOrder.Id,
                null,
                WorkOrderLineItemTypes.Service,
                "Field service",
                "JOB",
                1m,
                100000m),
            Principal(seed.Owner));

        Assert.False(result.Succeeded);
        Assert.Contains("Product wajib", string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Duplicate_active_description_is_rejected()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var command = new CreateWorkOrderLineItemCommand(
            seed.WorkOrder.Id,
            null,
            WorkOrderLineItemTypes.Labor,
            "Diagnosis unit",
            "HOUR",
            2m,
            150000m);

        Assert.True((await service.CreateAsync(
            command,
            Principal(seed.Owner))).Succeeded);
        var duplicate = await service.CreateAsync(
            command with { Description = " diagnosis UNIT " },
            Principal(seed.Owner));

        Assert.False(duplicate.Succeeded);
        Assert.Contains("description yang sama", string.Join("; ", duplicate.Errors ?? []));
    }

    [Fact]
    public async Task Db_context_requires_terminal_outcome()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        db.WorkOrderLineItems.Add(new WorkOrderLineItem
        {
            WorkOrderId = seed.WorkOrder.Id,
            LineNumber = 1,
            ItemType = WorkOrderLineItemTypes.Labor,
            Status = WorkOrderLineItemStatuses.Completed,
            Description = "Invalid completed line",
            Uom = "HOUR",
            PlannedQuantity = 1m,
            ActualQuantity = 1m,
            UnitCost = 100m,
            PlannedCost = 100m,
            ActualCost = 100m,
            ActualStart = DateTime.UtcNow,
            CreatedBy = seed.Owner.Id,
            UpdatedBy = seed.Owner.Id
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("terminal", exception.Message);
    }

    private static WorkOrderLineItemService Service(ApplicationDbContext db) => new(
        db,
        new AllowAllPermissionChecker(),
        new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedState> SeedAsync(ApplicationDbContext db)
    {
        var owner = User("line.owner");
        owner.IsBuiltinAdmin = true;
        var technician = User("line.technician");
        var partner = new BusinessPartner
        {
            Code = "BP-LINE-01",
            Name = "PT Line Item Customer",
            PartnerType = "Customer",
            IsActive = true
        };
        var branch = new Branch
        {
            CompanyId = Guid.NewGuid(),
            Code = "BR-LINE-01",
            Name = "Line Item Service Center",
            Address = "Jakarta",
            IsActive = true
        };
        var product = new Product
        {
            Code = "SP-LINE-01",
            Name = "Power Supply",
            ProductType = "NonStock",
            IsInventoryItem = false,
            DefaultUom = "EA",
            IsActive = true
        };
        var serviceCase = new ServiceCase
        {
            BusinessPartnerId = partner.Id,
            OwnerUserId = owner.Id,
            Number = "CASE00001",
            Subject = "Unit gagal start",
            Description = "Unit customer membutuhkan penggantian komponen.",
            Status = ServiceCaseStatuses.InProgress,
            Priority = ServiceCasePriorities.High,
            Origin = ServiceCaseOrigins.Phone,
            ReportedAt = DateTime.UtcNow,
            CreatedBy = owner.Id,
            UpdatedBy = owner.Id
        };
        var start = DateTime.UtcNow.AddHours(2);
        var workOrder = new WorkOrder
        {
            ServiceCaseId = serviceCase.Id,
            BranchId = branch.Id,
            OwnerUserId = owner.Id,
            Number = "WO00001",
            Subject = "Ganti power supply",
            Description = "Diagnosis, penggantian, dan pengujian komponen.",
            WorkType = WorkOrderTypes.Repair,
            Status = WorkOrderStatuses.Draft,
            Priority = ServiceCasePriorities.High,
            ServiceAddress = "Jl. Industri No. 10",
            ScheduledStart = start,
            ScheduledEnd = start.AddHours(4),
            CreatedBy = owner.Id,
            UpdatedBy = owner.Id
        };
        db.Users.AddRange(owner, technician);
        db.BusinessPartners.Add(partner);
        db.Branches.Add(branch);
        db.Products.Add(product);
        db.ServiceCases.Add(serviceCase);
        db.WorkOrders.Add(workOrder);
        await db.SaveChangesAsync();
        return new SeedState(owner, technician, product, workOrder);
    }

    private static ApplicationUser User(string name) => new()
    {
        Id = Guid.NewGuid(),
        UserName = name,
        Email = name + "@example.co.id",
        FullName = name,
        Status = UserStatuses.Active
    };

    private static ClaimsPrincipal Principal(ApplicationUser user) => new(
        new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName)
            ],
            "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }

    private sealed record SeedState(
        ApplicationUser Owner,
        ApplicationUser Technician,
        Product Product,
        WorkOrder WorkOrder);
}
