using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Workflow;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Workflow;

namespace SOP.Tests;

public sealed class TaskNotificationServiceTests
{
    [Fact]
    public async Task Local_task_dates_and_checklist_dates_are_stored_as_UTC()
    {
        await using var db = CreateDatabase(); var creator = User("local-time");
        db.Users.Add(creator); await db.SaveChangesAsync();
        var local = new DateTime(2026, 11, 10, 9, 0, 0);
        var command = new CreateTaskCommand("Local schedule", null, TaskSourceTypes.Manual, TaskPriorities.Normal,
            local, local.AddHours(2), [creator.Id], [], [new("Checklist", false, creator.Id, local.AddHours(1))]);
        var result = await WorkTaskService(db).CreateAsync(Principal(creator), command);
        Assert.True(result.Succeeded, result.Error);
        var task = await db.WorkTasks.SingleAsync();
        Assert.Equal(BusinessDateClock.ToUtc(local,"Asia/Jakarta"), task.StartAt);
        Assert.Equal(DateTimeKind.Utc, task.DueAt!.Value.Kind);
        Assert.Equal(BusinessDateClock.ToUtc(local.AddHours(1),"Asia/Jakarta"), (await db.TaskChecklists.SingleAsync()).DueAt);
    }

    [Fact]
    public async Task Create_expands_assignees_and_complete_requires_checklist()
    {
        await using var db = CreateDatabase();
        var creator = User("creator");
        var first = User("first");
        var second = User("second");
        db.Users.AddRange(creator, first, second);
        await db.SaveChangesAsync();

        var service = WorkTaskService(db);
        var created = await service.CreateAsync(
            Principal(creator),
            new CreateTaskCommand(
                "Review quotation",
                "Pastikan harga dan termin benar.",
                TaskSourceTypes.Manual,
                TaskPriorities.High,
                DateTime.UtcNow,
                DateTime.UtcNow.AddDays(2),
                [first.Id, second.Id],
                [],
                [
                    new CreateChecklistItem(
                        "Verifikasi harga",
                        true,
                        first.Id,
                        null)
                ]));

        Assert.True(created.Succeeded);
        Assert.Equal(2, await db.TaskAssignees.CountAsync());
        Assert.Equal(2, await db.Notifications.CountAsync());

        var blocked = await service.CompleteAsync(
            Principal(first),
            created.TaskId!.Value,
            created.Version!.Value);
        Assert.False(blocked.Succeeded);
        Assert.Contains("Required", blocked.Error);

        var checklistId = await db.TaskChecklists
            .Select(x => x.Id)
            .SingleAsync();
        var checkedResult = await service.SetChecklistAsync(
            Principal(first),
            created.TaskId.Value,
            checklistId,
            true,
            created.Version.Value);
        Assert.True(checkedResult.Succeeded);
        var checklist = await db.TaskChecklists.AsNoTracking().SingleAsync(x => x.Id == checklistId);
        Assert.NotNull(checklist.CompletedAt);
        Assert.Equal(first.Id, checklist.CompletedBy);

        var completed = await service.CompleteAsync(
            Principal(first),
            created.TaskId.Value,
            checkedResult.Version!.Value);
        Assert.True(completed.Succeeded);

        var task = await db.WorkTasks.SingleAsync();
        Assert.Equal(TaskStatuses.Done, task.Status);
        Assert.Equal(first.Id, task.CompletedBy);
        Assert.NotNull(task.CompletedAt);
        Assert.Equal(4, await db.Notifications.CountAsync());
    }

    [Fact]
    public async Task Stale_version_and_non_assignee_are_rejected()
    {
        await using var db = CreateDatabase();
        var creator = User("creator");
        var assignee = User("assignee");
        var outsider = User("outsider");
        db.Users.AddRange(creator, assignee, outsider);
        await db.SaveChangesAsync();

        var service = WorkTaskService(db);
        var created = await service.CreateAsync(
            Principal(creator),
            Command([assignee.Id]));

        var stale = await service.StartAsync(
            Principal(assignee),
            created.TaskId!.Value,
            expectedVersion: 99);
        Assert.False(stale.Succeeded);
        Assert.StartsWith("VERSION_CONFLICT:", stale.Error);

        var outsiderResult = await service.StartAsync(
            Principal(outsider),
            created.TaskId.Value,
            created.Version!.Value);
        Assert.False(outsiderResult.Succeeded);
        Assert.Contains("bukan assignee", outsiderResult.Error);
    }

    [Fact]
    public async Task Task_comment_retains_body_author_and_timestamp()
    {
        await using var db = CreateDatabase();
        var author = User("author");
        db.Users.Add(author);
        await db.SaveChangesAsync();
        var service = WorkTaskService(db);
        var actor = Principal(author);
        var task = await service.CreateAsync(actor, Command([author.Id]));
        Assert.True(task.Succeeded, task.Error);
        var before = DateTime.UtcNow;
        var result = await service.AddCommentAsync(
            actor, task.TaskId!.Value, "  QA review completed.  ", task.Version!.Value);
        Assert.True(result.Succeeded, result.Error);
        var comment = await db.TaskComments.AsNoTracking().SingleAsync();
        Assert.Equal(task.TaskId.Value, comment.TaskId);
        Assert.Equal(author.Id, comment.CreatedBy);
        Assert.Equal("QA review completed.", comment.Body);
        Assert.InRange(comment.CreatedAt, before, DateTime.UtcNow);
    }

    [Fact]
    public async Task Only_creator_or_builtin_admin_can_cancel()
    {
        await using var db = CreateDatabase();
        var creator = User("creator");
        var assignee = User("assignee");
        var administrator = User("administrator");
        administrator.IsBuiltinAdmin = true;
        db.Users.AddRange(creator, assignee, administrator);
        await db.SaveChangesAsync();

        var service = WorkTaskService(db);
        var created = await service.CreateAsync(
            Principal(creator),
            Command([assignee.Id]));

        var blocked = await service.CancelAsync(
            Principal(assignee),
            created.TaskId!.Value,
            created.Version!.Value);
        Assert.False(blocked.Succeeded);

        var cancelled = await service.CancelAsync(
            Principal(administrator),
            created.TaskId.Value,
            created.Version.Value);
        Assert.True(cancelled.Succeeded);
        Assert.Equal(
            TaskStatuses.Cancelled,
            (await db.WorkTasks.SingleAsync()).Status);
        Assert.Equal(2, await db.Notifications.CountAsync());
    }

    [Fact]
    public async Task Assignment_group_is_snapshotted_and_duplicates_are_removed()
    {
        await using var db = CreateDatabase();
        var creator = User("creator");
        var first = User("first");
        var second = User("second");
        var group = new AssignmentGroup
        {
            Code = "GRP001",
            Name = "Finance",
            CreatedBy = creator.Id
        };
        db.Users.AddRange(creator, first, second);
        db.AssignmentGroups.Add(group);
        db.AssignmentGroupMembers.AddRange(
            new AssignmentGroupMember
            {
                AssignmentGroupId = group.Id,
                UserId = first.Id,
                AddedBy = creator.Id
            },
            new AssignmentGroupMember
            {
                AssignmentGroupId = group.Id,
                UserId = second.Id,
                AddedBy = creator.Id
            });
        await db.SaveChangesAsync();

        var created = await WorkTaskService(db).CreateAsync(
            Principal(creator),
            new CreateTaskCommand(
                "Close period",
                null,
                TaskSourceTypes.Manual,
                TaskPriorities.Normal,
                null,
                null,
                [first.Id],
                [group.Id],
                []));

        Assert.True(created.Succeeded);
        var assignees = await db.TaskAssignees.ToListAsync();
        Assert.Equal(2, assignees.Count);
        Assert.All(assignees, x => Assert.Equal(group.Id, x.AssignmentGroupId));
    }

    [Fact]
    public async Task Notification_honors_preferences_but_mandatory_events_bypass_them()
    {
        await using var db = CreateDatabase();
        var user = User("recipient");
        db.Users.Add(user);
        db.NotificationPreferences.AddRange(
            new NotificationPreference
            {
                UserId = user.Id,
                EventCode = "NEWS",
                InAppEnabled = false
            },
            new NotificationPreference
            {
                UserId = user.Id,
                EventCode = "APPROVAL",
                InAppEnabled = false
            });
        await db.SaveChangesAsync();
        var service = new NotificationService(db);

        Assert.False(await service.CreateAsync(
            Notification(user.Id, "NEWS", "news:1")));
        Assert.True(await service.CreateAsync(
            Notification(user.Id, "APPROVAL", "approval:1")));
        Assert.True(await service.CreateAsync(
            Notification(user.Id, "APPROVAL_REQUESTED", "approval:2")));
        Assert.False(await service.CreateAsync(
            Notification(user.Id, "APPROVAL", "approval:1")));
        Assert.Equal(2, db.Notifications.Count());
    }

    [Fact]
    public async Task Notification_state_can_only_be_changed_by_its_recipient()
    {
        await using var db = CreateDatabase();
        var owner = User("owner");
        var outsider = User("outsider");
        db.Users.AddRange(owner, outsider);
        await db.SaveChangesAsync();
        var service = new NotificationService(db);
        await service.CreateAsync(Notification(owner.Id, "NEWS", "news:2"));
        var notificationId = await db.Notifications.Select(x => x.Id).SingleAsync();

        Assert.False(await service.MarkReadAsync(
            Principal(outsider), notificationId));
        Assert.True(await service.MarkReadAsync(
            Principal(owner), notificationId));
        Assert.True(await service.DismissAsync(
            Principal(owner), notificationId));

        var item = await db.Notifications.SingleAsync();
        Assert.NotNull(item.ReadAt);
        Assert.NotNull(item.DismissedAt);
    }

    private static CreateTaskCommand Command(
        IReadOnlyCollection<Guid> assignees) => new(
        "Demo task",
        null,
        TaskSourceTypes.Manual,
        TaskPriorities.Normal,
        null,
        DateTime.UtcNow.AddDays(1),
        assignees,
        [],
        []);

    private static CreateNotificationCommand Notification(
        Guid recipientId,
        string eventCode,
        string key) => new(
        recipientId,
        eventCode,
        "Notification title",
        "Notification message",
        NotificationSeverities.Info,
        key);

    private static WorkTaskService WorkTaskService(
        ApplicationDbContext db) => new(
        db,
        new AllowAllPermissionChecker(),
        new TransactionNumberService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static ApplicationUser User(string name) => new()
    {
        Id = Guid.NewGuid(),
        UserName = name,
        NormalizedUserName = name.ToUpperInvariant(),
        Email = $"{name}@example.test",
        NormalizedEmail = $"{name}@example.test".ToUpperInvariant(),
        EmailCanonical = $"{name}@example.test",
        FullName = name,
        Status = UserStatuses.Active
    };

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }
}
