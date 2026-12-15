using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Configuration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Configuration;

namespace SOPDB.Configuration;

public sealed class CustomFieldIndexMaintenanceService(
    ApplicationDbContext db,
    CustomFieldRuntimeService runtime) :
    ICustomFieldIndexMaintenanceService
{
    public async Task<int> ProcessPendingAsync(
        CancellationToken cancellationToken = default)
    {
        var pending = await (
            from version in db.CustomFieldVersions
            join definition in db.CustomFieldDefinitions
                on version.CustomFieldDefinitionId equals definition.Id
            where version.Status == CustomFieldVersionStatuses.Published &&
                  version.IndexState == CustomFieldIndexStates.Pending
            orderby version.IndexRequestedAt
            select new { Definition = definition, Version = version })
            .Take(10)
            .ToListAsync(cancellationToken);
        var completed = 0;
        foreach (var item in pending)
        {
            item.Version.IndexState = CustomFieldIndexStates.Running;
            item.Version.IndexError = null;
            item.Version.Version++;
            await db.SaveChangesAsync(cancellationToken);

            try
            {
                var metadata = await runtime.LoadMetadataAsync(
                    item.Definition.Resource,
                    includeInactive: false,
                    cancellationToken);
                var records = await LoadRecordsAsync(
                    item.Definition.Resource,
                    cancellationToken);
                var invalid = 0;
                var indexed = 0;
                foreach (var record in records)
                {
                    if (JsonNode.Parse(record.CustomData) is not
                        JsonObject data)
                    {
                        invalid++;
                        continue;
                    }
                    var field = metadata.SingleOrDefault(
                        x => x.DefinitionId == item.Definition.Id);
                    var node = data.FirstOrDefault(
                        x => x.Key.Equals(
                            item.Definition.FieldKey,
                            StringComparison.OrdinalIgnoreCase)).Value;
                    if (field is not null && node is not null)
                    {
                        try
                        {
                            CustomFieldRuntimeService.BuildIndex(
                                field, node, record.IsActive);
                        }
                        catch
                        {
                            invalid++;
                            continue;
                        }
                    }
                    await runtime.SynchronizeIndexesAsync(
                        metadata.Where(
                                x => x.DefinitionId ==
                                     item.Definition.Id)
                            .ToList(),
                        item.Definition.Resource,
                        record.Id,
                        data,
                        record.IsActive,
                        cancellationToken);
                    if (node is not null)
                    {
                        indexed++;
                    }
                }

                item.Version.IndexState =
                    CustomFieldIndexStates.Completed;
                item.Version.IndexCompletedAt = DateTime.UtcNow;
                item.Version.IndexedRecordCount = indexed;
                item.Version.IndexError = invalid == 0
                    ? null
                    : $"{invalid} record lama invalid dilewati; data tetap readable dengan warning.";
                item.Version.Version++;
                await db.SaveChangesAsync(cancellationToken);
                completed++;
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                foreach (var entry in db.ChangeTracker
                             .Entries<CustomFieldIndex>()
                             .Where(x =>
                                 x.Entity.CustomFieldDefinitionId ==
                                 item.Definition.Id &&
                                 x.State != EntityState.Unchanged)
                             .ToList())
                {
                    if (entry.State == EntityState.Added)
                    {
                        entry.State = EntityState.Detached;
                        continue;
                    }
                    if (entry.State == EntityState.Modified)
                    {
                        entry.CurrentValues.SetValues(
                            entry.OriginalValues);
                    }
                    entry.State = EntityState.Unchanged;
                }
                item.Version.IndexState = CustomFieldIndexStates.Failed;
                item.Version.IndexCompletedAt = DateTime.UtcNow;
                item.Version.IndexError =
                    exception.Message[..Math.Min(exception.Message.Length, 2000)];
                item.Version.Version++;
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        return completed;
    }

    private async Task<IReadOnlyList<RecordSnapshot>> LoadRecordsAsync(
        string resource,
        CancellationToken cancellationToken) =>
        resource switch
        {
            PermissionResources.Company =>
                await db.Companies.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, !x.IsDeleted))
                    .ToListAsync(cancellationToken),
            PermissionResources.Role =>
                await db.Roles.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, !x.IsDeleted))
                    .ToListAsync(cancellationToken),
            PermissionResources.User =>
                await db.Users.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, !x.IsDeleted))
                    .ToListAsync(cancellationToken),
            PermissionResources.Setting =>
                await db.SystemSettings.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, true))
                    .ToListAsync(cancellationToken),
            PermissionResources.BusinessPartner =>
                await db.BusinessPartners.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, x.IsActive))
                    .ToListAsync(cancellationToken),
            PermissionResources.Product =>
                await db.Products.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, x.IsActive))
                    .ToListAsync(cancellationToken),
            PermissionResources.Branch =>
                await db.Branches.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, x.IsActive))
                    .ToListAsync(cancellationToken),
            PermissionResources.Warehouse =>
                await db.Warehouses.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, x.IsActive))
                    .ToListAsync(cancellationToken),
            PermissionResources.Department =>
                await db.Departments.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, x.IsActive))
                    .ToListAsync(cancellationToken),
            PermissionResources.Currency =>
                await db.Currencies.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData,
                        x.IsActive && !x.IsDeleted))
                    .ToListAsync(cancellationToken),
            PermissionResources.SalesPriceList =>
                await db.SalesPriceLists.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id,
                        x.CustomData,
                        x.IsActive && !x.IsDeleted))
                    .ToListAsync(cancellationToken),
            PermissionResources.PurchasePriceList =>
                await db.PurchasePriceLists.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id,
                        x.CustomData,
                        x.IsActive && !x.IsDeleted))
                    .ToListAsync(cancellationToken),
            PermissionResources.Bank =>
                await db.Banks.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id,
                        x.CustomData,
                        x.IsActive && !x.IsDeleted))
                    .ToListAsync(cancellationToken),
            PermissionResources.PartnerBankAccount =>
                await db.PartnerBankAccounts.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id,
                        x.CustomData,
                        x.IsActive && !x.IsDeleted))
                    .ToListAsync(cancellationToken),
            PermissionResources.PaymentTerm =>
                await db.PaymentTerms.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id,
                        x.CustomData,
                        x.IsActive && !x.IsDeleted))
                    .ToListAsync(cancellationToken),
            PermissionResources.FinanceAccount =>
                await db.FinanceAccounts.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id,
                        x.CustomData,
                        x.Status ==
                            SOPMODEL.Entities.MasterData.FinanceAccountStatuses.Active &&
                        !x.IsDeleted))
                    .ToListAsync(cancellationToken),
            PermissionResources.TaxCode =>
                await db.TaxCodes.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id,
                        x.CustomData,
                        x.IsActive && !x.IsDeleted))
                    .ToListAsync(cancellationToken),
            PermissionResources.Inventory =>
                await db.StockBalances.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, true))
                    .ToListAsync(cancellationToken),
            PermissionResources.Opportunity =>
                await db.Opportunities.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, true))
                    .ToListAsync(cancellationToken),
            PermissionResources.Quotation =>
                await db.Quotations.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, true))
                    .ToListAsync(cancellationToken),
            PermissionResources.SalesOrder =>
                await db.SalesOrders.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, true))
                    .ToListAsync(cancellationToken),
            PermissionResources.Task =>
                await db.WorkTasks.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, true))
                    .ToListAsync(cancellationToken),
            PermissionResources.Workflow =>
                await db.WorkflowDefinitions.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, x.IsActive))
                    .ToListAsync(cancellationToken),
            PermissionResources.Position =>
                await db.Positions.AsNoTracking()
                    .Select(x => new RecordSnapshot(
                        x.Id, x.CustomData, !x.IsDeleted))
                    .ToListAsync(cancellationToken),
            _ => []
        };

    private sealed record RecordSnapshot(
        Guid Id,
        string CustomData,
        bool IsActive);
}
