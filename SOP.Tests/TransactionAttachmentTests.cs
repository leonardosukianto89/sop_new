using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOP.Services;
using SOPDB.Attachments;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Crm;

namespace SOP.Tests;

public sealed partial class AttachmentServiceTests
{
    [Fact]
    public async Task Attachment_upload_accepts_exactly_two_mb_and_reloads_the_configured_limit()
    {
        await using var db = CreateDatabase();
        var service = new AttachmentService(db, new AllowAllPermissionChecker(), new MemoryAttachmentStorage(),
            new CleanMalwareScanner(), Options.Create(new AttachmentPolicyOptions()));
        var principal = Principal();

        async Task<bool> Upload(int bytes)
        {
            var content = new byte[bytes];
            "%PDF-1.7"u8.CopyTo(content);
            await using var stream = new MemoryStream(content);
            return (await service.UploadAsync(principal,
                new(stream, "limit.pdf", "application/pdf", PermissionResources.Lead, Guid.NewGuid()))).Succeeded;
        }

        const int twoMb = 2 * AttachmentPolicyOptions.BytesPerMb;
        Assert.False(await Upload(twoMb + 1));
        Assert.Empty(await db.Attachments.ToListAsync());
        Assert.True(await Upload(twoMb));

        db.SystemSettings.Add(new SystemSetting { SettingKey = AttachmentPolicyOptions.MaximumFileMbKey, Value = "3" });
        await db.SaveChangesAsync();
        Assert.True(await Upload(twoMb + 1));
    }

    [Fact]
    public async Task Transaction_attachment_lookup_respects_owner_scope_and_document_link()
    {
        await using var db = CreateDatabase();
        var (company, users, _, storage) = await PresenceFixtureAsync(db);
        var role = await db.Roles.SingleAsync();
        var currency = await db.Currencies.SingleAsync();
        var branch = await db.Branches.SingleAsync();
        var employee = PrincipalFor(users[0]);
        var colleague = PrincipalFor(users[1]);
        db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Resource = PermissionResources.Lead, Action = PermissionActions.View, IsAllowed = true });
        db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Resource = PermissionResources.Lead, Action = PermissionActions.Edit, IsAllowed = true });
        foreach (var user in users.Take(2))
            db.UserRoleScopePolicies.Add(new UserRoleScopePolicy
            {
                UserId = user.Id, RoleId = role.Id, DimensionType = ScopeDimensions.Ownership, ScopeMode = ScopeModes.Own
            });
        var lead = new Lead { CompanyId = company.Id, BranchId = branch.Id, OwnerUserId = users[0].Id,
            CurrencyId = currency.Id, Number = "LEAD-A", Name = "Lead A", Email = "lead-a@example.test" };
        var another = new Lead { CompanyId = company.Id, BranchId = branch.Id, OwnerUserId = users[0].Id,
            CurrencyId = currency.Id, Number = "LEAD-B", Name = "Lead B", Email = "lead-b@example.test" };
        db.Leads.AddRange(lead, another);
        await db.SaveChangesAsync();

        await using var content = new MemoryStream("%PDF-1.7\nevidence"u8.ToArray());
        var upload = await storage.UploadAsync(employee, new(content, "evidence.pdf", "application/pdf",
            PermissionResources.Lead, lead.Id, Category: "Transaction"));
        Assert.True(upload.Succeeded);
        var files = new TransactionAttachments(db, new PermissionChecker(db), storage);
        Assert.Null(await files.ReadAsync(colleague, "lead", lead.Id, default));
        Assert.Null(await files.ReadAsync(employee, "quotation", lead.Id, default));

        var panel = await files.ReadAsync(employee, "lead", lead.Id, default);
        Assert.NotNull(panel);
        Assert.True(panel.CanUpload);
        Assert.False(panel.CanDelete);
        var item = Assert.Single(panel.Files);
        var target = await files.FindVisibleAsync(employee, "lead", another.Id, default);
        Assert.NotNull(target);
        Assert.False(await files.HasLinkAsync(target, another.Id, item.Id, default));
    }
}
