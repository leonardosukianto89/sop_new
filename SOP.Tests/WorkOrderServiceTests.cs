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

public sealed class WorkOrderServiceTests
{
    [Fact]
    public async Task Date_time_local_schedule_is_normalized_before_storage()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var start = new DateTime(2026, 11, 10, 9, 0, 0);
        var result = await Service(db).CreateAsync(new CreateWorkOrderCommand(seed.ServiceCase.Id, seed.Branch.Id,
            seed.Owner.Id, "Local schedule", "Timezone regression", WorkOrderTypes.Repair, ServiceCasePriorities.High,
            "Service address", start, start.AddHours(2)), Principal(seed.Owner));
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        var saved = await db.WorkOrders.SingleAsync();
        Assert.Equal(BusinessDateClock.ToUtc(start, await BusinessDateClock.CompanyTimezoneAsync(db)), saved.ScheduledStart);
        Assert.Equal(DateTimeKind.Utc, saved.ScheduledStart!.Value.Kind);
    }

    [Fact]
    public async Task Create_update_schedule_start_and_complete_work_order()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var start = DateTime.UtcNow.AddHours(2);

        var created = await service.CreateAsync(
            new CreateWorkOrderCommand(
                seed.ServiceCase.Id,
                seed.Branch.Id,
                seed.Owner.Id,
                "Perbaikan power supply",
                "Diagnosis dan ganti power supply mesin.",
                WorkOrderTypes.Repair,
                ServiceCasePriorities.High,
                "Jl. Industri No. 10",
                start,
                start.AddHours(3)),
            Principal(seed.Owner));
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.Equal("WO00001", created.Number);

        var workOrder = await db.WorkOrders.SingleAsync();
        var updated = await service.UpdateAsync(
            new UpdateWorkOrderCommand(
                workOrder.Id,
                seed.Branch.Id,
                seed.NewOwner.Id,
                "Perbaikan dan pengujian power supply",
                "Diagnosis, penggantian, dan load test power supply.",
                WorkOrderTypes.CorrectiveMaintenance,
                ServiceCasePriorities.Urgent,
                "Jl. Industri No. 10, Gedung Produksi",
                start,
                start.AddHours(4),
                workOrder.Version),
            Principal(seed.Owner));
        Assert.True(updated.Succeeded, string.Join("; ", updated.Errors ?? []));

        await db.Entry(workOrder).ReloadAsync();
        var assignment = new ServiceAssignment
        {
            WorkOrderId = workOrder.Id,
            TechnicianUserId = seed.NewOwner.Id,
            SequenceNumber = 1,
            Role = ServiceAssignmentRoles.LeadTechnician,
            Status = ServiceAssignmentStatuses.Assigned,
            Instructions = "Lakukan diagnosis dan penggantian power supply.",
            ScheduledStart = start,
            ScheduledEnd = start.AddHours(4),
            CreatedBy = seed.Owner.Id,
            UpdatedBy = seed.Owner.Id
        };
        var lineItem = new WorkOrderLineItem
        {
            WorkOrderId = workOrder.Id,
            LineNumber = 1,
            ItemType = WorkOrderLineItemTypes.Labor,
            Status = WorkOrderLineItemStatuses.Planned,
            Description = "Diagnosis dan perbaikan power supply.",
            Uom = "HOUR",
            PlannedQuantity = 2m,
            UnitCost = 250000m,
            PlannedCost = 500000m,
            CreatedBy = seed.Owner.Id,
            UpdatedBy = seed.Owner.Id
        };
        db.ServiceAssignments.Add(assignment);
        db.WorkOrderLineItems.Add(lineItem);
        await db.SaveChangesAsync();

        Assert.True((await service.ChangeStatusAsync(
            new ChangeWorkOrderStatusCommand(
                workOrder.Id,
                WorkOrderStatuses.Scheduled,
                null,
                workOrder.Version),
            Principal(seed.NewOwner))).Succeeded);

        await db.Entry(workOrder).ReloadAsync();
        var assignmentService = new ServiceAssignmentService(
            db,
            new AllowAllPermissionChecker(),
            new AuditService(db));
        Assert.True((await assignmentService.ChangeStatusAsync(
            new ChangeServiceAssignmentStatusCommand(
                assignment.Id,
                ServiceAssignmentStatuses.Accepted,
                null,
                assignment.Version),
            Principal(seed.NewOwner))).Succeeded);

        Assert.True((await service.ChangeStatusAsync(
            new ChangeWorkOrderStatusCommand(
                workOrder.Id,
                WorkOrderStatuses.InProgress,
                null,
                workOrder.Version),
            Principal(seed.NewOwner))).Succeeded);

        await db.Entry(lineItem).ReloadAsync();
        var lineItemService = new WorkOrderLineItemService(
            db,
            new AllowAllPermissionChecker(),
            new AuditService(db));
        Assert.True((await lineItemService.ChangeStatusAsync(
            new ChangeWorkOrderLineItemStatusCommand(
                lineItem.Id,
                WorkOrderLineItemStatuses.Completed,
                2m,
                "Diagnosis dan penggantian power supply selesai.",
                lineItem.Version),
            Principal(seed.NewOwner))).Succeeded);

        await db.Entry(workOrder).ReloadAsync();
        await db.Entry(assignment).ReloadAsync();
        Assert.True((await assignmentService.ChangeStatusAsync(
            new ChangeServiceAssignmentStatusCommand(
                assignment.Id,
                ServiceAssignmentStatuses.InProgress,
                null,
                assignment.Version),
            Principal(seed.NewOwner))).Succeeded);
        await db.Entry(assignment).ReloadAsync();
        Assert.True((await assignmentService.ChangeStatusAsync(
            new ChangeServiceAssignmentStatusCommand(
                assignment.Id,
                ServiceAssignmentStatuses.Completed,
                "Pekerjaan technician selesai.",
                assignment.Version),
            Principal(seed.NewOwner))).Succeeded);

        var completed = await service.ChangeStatusAsync(
            new ChangeWorkOrderStatusCommand(
                workOrder.Id,
                WorkOrderStatuses.Completed,
                "Power supply diganti dan load test berhasil.",
                workOrder.Version),
            Principal(seed.NewOwner));
        Assert.True(completed.Succeeded, string.Join("; ", completed.Errors ?? []));

        await db.Entry(workOrder).ReloadAsync();
        Assert.Equal(WorkOrderStatuses.Completed, workOrder.Status);
        Assert.Equal(seed.NewOwner.Id, workOrder.OwnerUserId);
        Assert.NotNull(workOrder.ActualStart);
        Assert.NotNull(workOrder.CompletedAt);
        Assert.Equal(5, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.WorkOrder));
    }

    [Fact]
    public async Task Scheduling_without_complete_window_is_rejected()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var workOrder = WorkOrder(seed);
        db.WorkOrders.Add(workOrder);
        await db.SaveChangesAsync();

        var result = await Service(db).ChangeStatusAsync(
            new ChangeWorkOrderStatusCommand(
                workOrder.Id,
                WorkOrderStatuses.Scheduled,
                null,
                workOrder.Version),
            Principal(seed.Owner));

        Assert.False(result.Succeeded);
        Assert.Contains("Scheduled Start", string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Case_cannot_resolve_while_work_order_is_active()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        db.WorkOrders.Add(WorkOrder(seed));
        await db.SaveChangesAsync();

        var caseService = new ServiceCaseService(
            db,
            new AllowAllPermissionChecker(),
            new TransactionNumberService(db),
            new AuditService(db));
        var result = await caseService.ChangeStatusAsync(
            new ChangeServiceCaseStatusCommand(
                seed.ServiceCase.Id,
                ServiceCaseStatuses.Resolved,
                "Case selesai.",
                seed.ServiceCase.Version),
            Principal(seed.Owner));

        Assert.False(result.Succeeded);
        Assert.Contains("Work Order aktif", string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Db_context_requires_completed_audit_and_note()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var workOrder = WorkOrder(seed);
        workOrder.Status = WorkOrderStatuses.Completed;
        workOrder.ActualStart = DateTime.UtcNow;
        db.WorkOrders.Add(workOrder);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("completion audit", exception.Message);
    }

    private static WorkOrderService Service(ApplicationDbContext db) => new(
        db,
        new AllowAllPermissionChecker(),
        new TransactionNumberService(db),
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
        var owner = User("wo.owner");
        var newOwner = User("wo.new.owner");
        var partner = new BusinessPartner
        {
            Code = "BP-WO-01",
            Name = "PT Work Order Customer",
            PartnerType = "Customer",
            IsActive = true
        };
        var branch = new Branch
        {
            CompanyId = Guid.NewGuid(),
            Code = "BR-WO-01",
            Name = "Service Center",
            Address = "Jakarta",
            IsActive = true
        };
        var serviceCase = new ServiceCase
        {
            BusinessPartnerId = partner.Id,
            OwnerUserId = owner.Id,
            Number = "CASE00001",
            Subject = "Mesin tidak menyala",
            Description = "Mesin customer gagal start.",
            Status = ServiceCaseStatuses.InProgress,
            Priority = ServiceCasePriorities.High,
            Origin = ServiceCaseOrigins.Phone,
            ReportedAt = DateTime.UtcNow,
            CreatedBy = owner.Id,
            UpdatedBy = owner.Id
        };
        db.Users.AddRange(owner, newOwner);
        db.BusinessPartners.Add(partner);
        db.Branches.Add(branch);
        db.ServiceCases.Add(serviceCase);
        await db.SaveChangesAsync();
        return new SeedState(owner, newOwner, partner, branch, serviceCase);
    }

    private static WorkOrder WorkOrder(SeedState seed) => new()
    {
        ServiceCaseId = seed.ServiceCase.Id,
        BranchId = seed.Branch.Id,
        OwnerUserId = seed.Owner.Id,
        Number = "WO00001",
        Subject = "Perbaikan mesin",
        Description = "Lakukan diagnosis dan perbaikan.",
        WorkType = WorkOrderTypes.Repair,
        Status = WorkOrderStatuses.Draft,
        Priority = ServiceCasePriorities.High,
        ServiceAddress = "Jl. Industri No. 10",
        CreatedBy = seed.Owner.Id,
        UpdatedBy = seed.Owner.Id
    };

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
        ApplicationUser NewOwner,
        BusinessPartner Partner,
        Branch Branch,
        ServiceCase ServiceCase);
}
