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

public sealed class ServiceAssignmentServiceTests
{
    [Fact]
    public async Task Company_local_assignment_is_compared_to_UTC_work_order_window()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var zone = await BusinessDateClock.CompanyTimezoneAsync(db);
        var result = await Service(db).CreateAsync(new CreateServiceAssignmentCommand(seed.WorkOrder.Id, seed.Technician.Id,
            ServiceAssignmentRoles.Technician, "Local schedule", BusinessDateClock.ToCompanyLocal(seed.Start, zone),
            BusinessDateClock.ToCompanyLocal(seed.End, zone)), Principal(seed.Owner));
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        var saved = await db.ServiceAssignments.SingleAsync();
        Assert.Equal(seed.Start, saved.ScheduledStart); Assert.Equal(seed.End, saved.ScheduledEnd);
        Assert.Equal(DateTimeKind.Utc, saved.ScheduledStart.Kind);
    }

    [Fact]
    public async Task Create_update_accept_start_and_complete_assignment()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var created = await service.CreateAsync(
            new CreateServiceAssignmentCommand(
                seed.WorkOrder.Id,
                seed.Technician.Id,
                ServiceAssignmentRoles.Technician,
                "Diagnosis unit dan dokumentasikan hasil.",
                seed.Start,
                seed.End),
            Principal(seed.Owner));
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.Equal(1, created.SequenceNumber);

        var assignment = await db.ServiceAssignments.SingleAsync();
        var updated = await service.UpdateAsync(
            new UpdateServiceAssignmentCommand(
                assignment.Id,
                seed.Technician.Id,
                ServiceAssignmentRoles.LeadTechnician,
                "Pimpin diagnosis, repair, dan dokumentasi hasil.",
                seed.Start,
                seed.End,
                assignment.Version),
            Principal(seed.Owner));
        Assert.True(updated.Succeeded, string.Join("; ", updated.Errors ?? []));

        db.WorkOrderLineItems.Add(new WorkOrderLineItem
        {
            WorkOrderId = seed.WorkOrder.Id,
            LineNumber = 1,
            ItemType = WorkOrderLineItemTypes.Labor,
            Status = WorkOrderLineItemStatuses.Planned,
            Description = "Diagnosis dan perbaikan unit.",
            Uom = "HOUR",
            PlannedQuantity = 4m,
            UnitCost = 200000m,
            PlannedCost = 800000m,
            CreatedBy = seed.Owner.Id,
            UpdatedBy = seed.Owner.Id
        });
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

        await db.Entry(assignment).ReloadAsync();
        Assert.True((await service.ChangeStatusAsync(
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

        await db.Entry(assignment).ReloadAsync();
        Assert.True((await service.ChangeStatusAsync(
            new ChangeServiceAssignmentStatusCommand(
                assignment.Id,
                ServiceAssignmentStatuses.InProgress,
                null,
                assignment.Version),
            Principal(seed.Technician))).Succeeded);
        await db.Entry(assignment).ReloadAsync();
        var completed = await service.ChangeStatusAsync(
            new ChangeServiceAssignmentStatusCommand(
                assignment.Id,
                ServiceAssignmentStatuses.Completed,
                "Diagnosis dan repair selesai; unit lolos pengujian.",
                assignment.Version),
            Principal(seed.Technician));
        Assert.True(completed.Succeeded, string.Join("; ", completed.Errors ?? []));

        await db.Entry(assignment).ReloadAsync();
        Assert.Equal(ServiceAssignmentStatuses.Completed, assignment.Status);
        Assert.Equal(ServiceAssignmentRoles.LeadTechnician, assignment.Role);
        Assert.NotNull(assignment.ActualStart);
        Assert.NotNull(assignment.ActualEnd);
        Assert.Equal(5, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.ServiceAssignment));
    }

    [Fact]
    public async Task Duplicate_active_technician_is_rejected()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var command = Command(seed);

        Assert.True((await service.CreateAsync(
            command,
            Principal(seed.Owner))).Succeeded);
        var duplicate = await service.CreateAsync(
            command,
            Principal(seed.Owner));

        Assert.False(duplicate.Succeeded);
        Assert.Contains("sudah memiliki assignment aktif", string.Join("; ", duplicate.Errors ?? []));
    }

    [Fact]
    public async Task Assignment_schedule_must_fit_work_order_window()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);

        var result = await Service(db).CreateAsync(
            Command(seed) with { ScheduledEnd = seed.End.AddMinutes(1) },
            Principal(seed.Owner));

        Assert.False(result.Succeeded);
        Assert.Contains("dalam jadwal Work Order", string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Db_context_requires_terminal_outcome()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        db.ServiceAssignments.Add(new ServiceAssignment
        {
            WorkOrderId = seed.WorkOrder.Id,
            TechnicianUserId = seed.Technician.Id,
            SequenceNumber = 1,
            Role = ServiceAssignmentRoles.Technician,
            Status = ServiceAssignmentStatuses.Completed,
            Instructions = "Invalid assignment for invariant test.",
            ScheduledStart = seed.Start,
            ScheduledEnd = seed.End,
            ActualStart = seed.Start,
            CreatedBy = seed.Owner.Id,
            UpdatedBy = seed.Owner.Id
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("terminal", exception.Message);
    }

    private static CreateServiceAssignmentCommand Command(SeedState seed) => new(
        seed.WorkOrder.Id,
        seed.Technician.Id,
        ServiceAssignmentRoles.Technician,
        "Diagnosis dan perbaikan unit.",
        seed.Start,
        seed.End);

    private static ServiceAssignmentService Service(ApplicationDbContext db) => new(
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
        var owner = User("assignment.owner");
        var technician = User("assignment.technician");
        var partner = new BusinessPartner
        {
            Code = "BP-ASG-01",
            Name = "PT Assignment Customer",
            PartnerType = "Customer",
            IsActive = true
        };
        var branch = new Branch
        {
            CompanyId = Guid.NewGuid(),
            Code = "BR-ASG-01",
            Name = "Assignment Service Center",
            Address = "Jakarta",
            IsActive = true
        };
        var serviceCase = new ServiceCase
        {
            BusinessPartnerId = partner.Id,
            OwnerUserId = owner.Id,
            Number = "CASE00001",
            Subject = "Unit perlu perbaikan",
            Description = "Customer melaporkan unit gagal beroperasi.",
            Status = ServiceCaseStatuses.InProgress,
            Priority = ServiceCasePriorities.High,
            Origin = ServiceCaseOrigins.Phone,
            ReportedAt = DateTime.UtcNow,
            CreatedBy = owner.Id,
            UpdatedBy = owner.Id
        };
        var start = DateTime.UtcNow.AddHours(2);
        var end = start.AddHours(4);
        var workOrder = new WorkOrder
        {
            ServiceCaseId = serviceCase.Id,
            BranchId = branch.Id,
            OwnerUserId = owner.Id,
            Number = "WO00001",
            Subject = "Perbaikan unit",
            Description = "Diagnosis dan perbaikan di lokasi customer.",
            WorkType = WorkOrderTypes.Repair,
            Status = WorkOrderStatuses.Draft,
            Priority = ServiceCasePriorities.High,
            ServiceAddress = "Jl. Service No. 1",
            ScheduledStart = start,
            ScheduledEnd = end,
            CreatedBy = owner.Id,
            UpdatedBy = owner.Id
        };
        db.Users.AddRange(owner, technician);
        db.BusinessPartners.Add(partner);
        db.Branches.Add(branch);
        db.ServiceCases.Add(serviceCase);
        db.WorkOrders.Add(workOrder);
        await db.SaveChangesAsync();
        return new SeedState(owner, technician, workOrder, start, end);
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
        WorkOrder WorkOrder,
        DateTime Start,
        DateTime End);
}
