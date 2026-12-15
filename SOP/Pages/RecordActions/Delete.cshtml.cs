using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPMODEL.Entities.Workflow;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.RecordActions;

[Authorize]
public sealed class DeleteModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit,
    ISalesInvoiceService salesInvoices,
    IWorkTaskService tasks) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }
    [BindProperty] public long ExpectedVersion { get; set; }
    [BindProperty] public List<Guid> SelectedIds { get; set; } = [];

    public string DefinitionLabel { get; private set; } = "Record";
    public string RecordLabel { get; private set; } = "-";
    public string RecordStatus { get; private set; } = "-";
    public string? BlockReason { get; private set; }
    public bool UsesCancellation => Kind is "sales-invoice" or "task";
    public bool CanDelete => string.IsNullOrWhiteSpace(BlockReason);
    public string SafeReturnUrl => Url.IsLocalUrl(ReturnUrl) ? ReturnUrl! : "/";

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var load = await LoadAsync(cancellationToken);
        return load ?? Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var submittedVersion = ExpectedVersion;
        var load = await LoadAsync(cancellationToken);
        if (load is not null) return load;
        if (!CanDelete)
        {
            ModelState.AddModelError(string.Empty, BlockReason!);
            return Page();
        }

        var definition = Definitions[Kind];
        var entity = await FindAsync(definition, cancellationToken);
        if (entity is null) return NotFound();
        var currentVersion = ReadLong(entity, "Version");
        if (currentVersion > 0 && currentVersion != submittedVersion)
        {
            BlockReason = "Record sudah berubah. Muat ulang halaman lalu coba kembali.";
            ModelState.AddModelError(string.Empty, BlockReason);
            return Page();
        }

        if (UsesCancellation)
        {
            var error = await CancelRecordAsync(Id, currentVersion, cancellationToken);
            if (error is not null)
            {
                BlockReason = error;
                return Page();
            }

            TempData["Success"] = $"{definition.Label} {RecordLabel} dibatalkan.";
            return LocalRedirect(SafeReturnUrl);
        }

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedActor)
            ? parsedActor
            : (Guid?)null;
        var before = Snapshot(entity);
        if (!ApplySoftDelete(entity, definition, actorId))
        {
            BlockReason = "Record ini tidak mendukung penghapusan langsung. Gunakan action lifecycle yang tersedia.";
            ModelState.AddModelError(string.Empty, BlockReason);
            return Page();
        }

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(
                User,
                "DELETE",
                definition.Resource,
                Id.ToString(),
                $"mengarsipkan {definition.Label} {RecordLabel}.",
                before,
                Snapshot(entity),
                cancellationToken: cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            BlockReason = "Record masih dipakai oleh data lain dan belum dapat dihapus.";
            ModelState.AddModelError(string.Empty, BlockReason);
            return Page();
        }

        TempData["Success"] = SOP.Localization.UiText.Get("{0} {1} deleted.", SOP.Localization.UiText.Get(definition.Label), RecordLabel);
        return LocalRedirect(SafeReturnUrl);
    }

    public async Task<IActionResult> OnPostBulkAsync(CancellationToken cancellationToken)
    {
        Kind = Kind.Trim().ToLowerInvariant();
        if (!Definitions.TryGetValue(Kind, out var definition)) return NotFound();
        if (!await permissionChecker.HasPermissionAsync(
                User,
                definition.Resource,
                PermissionActions.Delete))
        {
            return Forbid();
        }

        var selectedIds = SelectedIds
            .Where(x => x != Guid.Empty)
            .Distinct()
            .Take(MaximumBulkDeleteCount + 1)
            .ToList();
        if (selectedIds.Count == 0)
        {
            TempData["Error"] = "Pilih minimal satu record untuk dihapus.";
            return LocalRedirect(SafeReturnUrl);
        }
        if (selectedIds.Count > MaximumBulkDeleteCount)
        {
            TempData["Error"] = $"Maksimal {MaximumBulkDeleteCount} record dapat dihapus sekaligus.";
            return LocalRedirect(SafeReturnUrl);
        }

        if (Kind == "company")
        {
            var activeCompanyCount = await db.Companies.CountAsync(
                x => !x.IsDeleted,
                cancellationToken);
            var selectedCompanyCount = await db.Companies.CountAsync(
                x => selectedIds.Contains(x.Id) && !x.IsDeleted,
                cancellationToken);
            if (activeCompanyCount - selectedCompanyCount < 1)
            {
                TempData["Error"] = "Company aktif terakhir tidak dapat dihapus.";
                return LocalRedirect(SafeReturnUrl);
            }
        }

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedActor)
            ? parsedActor
            : (Guid?)null;
        var cancelled = 0;
        var deleted = new List<BulkDeletedRecord>();
        var skipped = new List<string>();
        foreach (var selectedId in selectedIds)
        {
            Id = selectedId;
            var entity = await FindAsync(definition, cancellationToken);
            if (entity is null)
            {
                skipped.Add($"{selectedId}: record tidak ditemukan");
                continue;
            }

            var label = BuildLabel(entity);
            var blockReason = await ResolveBlockReasonAsync(definition, entity, cancellationToken);
            if (!string.IsNullOrWhiteSpace(blockReason))
            {
                skipped.Add($"{label}: {blockReason}");
                continue;
            }

            if (UsesCancellation)
            {
                var error = await CancelRecordAsync(selectedId, ReadLong(entity, "Version"), cancellationToken);
                if (error is null) cancelled++;
                else skipped.Add($"{label}: {error}");
                continue;
            }

            var before = Snapshot(entity);
            if (!ApplySoftDelete(entity, definition, actorId))
            {
                skipped.Add($"{label}: record tidak mendukung soft delete");
                continue;
            }
            deleted.Add(new BulkDeletedRecord(selectedId, label, before, entity));
        }

        if (UsesCancellation)
        {
            if (cancelled > 0) TempData["Success"] = $"{cancelled} {definition.Label} dibatalkan.";
            if (skipped.Count > 0) TempData["Error"] = BuildSkippedMessage(skipped);
            return LocalRedirect(SafeReturnUrl);
        }

        if (deleted.Count == 0)
        {
            TempData["Error"] = BuildSkippedMessage(skipped);
            return LocalRedirect(SafeReturnUrl);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            foreach (var record in deleted)
            {
                await audit.WriteAsync(
                    User,
                    "DELETE",
                    definition.Resource,
                    record.Id.ToString(),
                    $"mengarsipkan {definition.Label} {record.Label} melalui multiple delete.",
                    record.Before,
                    Snapshot(record.Entity),
                    cancellationToken: cancellationToken);
            }
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Satu atau beberapa record masih dipakai data lain dan belum dapat dihapus.";
            return LocalRedirect(SafeReturnUrl);
        }

        TempData["Success"] = $"{deleted.Count} {definition.Label} berhasil dihapus secara soft delete.";
        if (skipped.Count > 0) TempData["Error"] = BuildSkippedMessage(skipped);
        return LocalRedirect(SafeReturnUrl);
    }

    private async Task<string?> CancelRecordAsync(Guid id, long version, CancellationToken cancellationToken)
    {
        if (Kind == "sales-invoice")
        {
            var result = await salesInvoices.CancelAsync(
                new CancelSalesInvoiceCommand(id, "Dibatalkan melalui aksi Remove.", version),
                User, cancellationToken);
            return result.Succeeded ? null : result.Errors?.FirstOrDefault() ?? "Invoice gagal dibatalkan.";
        }

        var task = await tasks.CancelAsync(User, id, version, cancellationToken);
        return task.Succeeded ? null : task.Error ?? "Task gagal dibatalkan.";
    }

    private async Task<IActionResult?> LoadAsync(CancellationToken cancellationToken)
    {
        Kind = Kind.Trim().ToLowerInvariant();
        if (!Definitions.TryGetValue(Kind, out var definition) || Id == Guid.Empty)
        {
            return NotFound();
        }
        DefinitionLabel = definition.Label;
        if (!await permissionChecker.HasPermissionAsync(
                User,
                definition.Resource,
                PermissionActions.Delete))
        {
            return Forbid();
        }

        var entity = await FindAsync(definition, cancellationToken);
        if (entity is null) return NotFound();
        RecordLabel = BuildLabel(entity);
        RecordStatus = ReadText(entity, "Status") ??
            (ReadBool(entity, "IsActive") == false ? "Nonaktif" : "Aktif");
        ExpectedVersion = ReadLong(entity, "Version");
        BlockReason = await ResolveBlockReasonAsync(definition, entity, cancellationToken);
        return null;
    }

    private async Task<string?> ResolveBlockReasonAsync(
        DeletionDefinition definition,
        object entity,
        CancellationToken cancellationToken)
    {
        var domainBlock = await SOPDB.MasterData.MasterArchiveRules.BlockReasonAsync(db, entity, cancellationToken);
        if (domainBlock is not null) return domainBlock;
        if (!string.IsNullOrWhiteSpace(definition.ImmutableReason))
            return definition.ImmutableReason;
        if (ReadBool(entity, "IsSystem") == true || ReadBool(entity, "IsBuiltinAdmin") == true)
            return "Record bawaan sistem dilindungi dan tidak dapat dihapus.";
        if (ReadBool(entity, "IsDeleted") == true || ReadBool(entity, "IsActive") == false)
            return "Record ini sudah tidak aktif atau sudah dihapus.";
        if (definition.AllowedStatuses is { Length: > 0 })
        {
            var status = ReadText(entity, "Status");
            if (status is null || !definition.AllowedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
                return $"{definition.Label} hanya dapat dihapus pada status {string.Join("/", definition.AllowedStatuses)}. Status saat ini {status ?? "-"}.";
        }
        if (Kind == "company" && await db.Companies.CountAsync(x => !x.IsDeleted, cancellationToken) <= 1)
            return "Company aktif terakhir tidak dapat dihapus.";
        if (Kind == "branch" && ReadBool(entity, "IsHeadOffice") == true)
            return "Head Office tidak dapat dihapus sebelum Branch lain dijadikan Head Office.";
        if (Kind == "case" && await db.WorkOrders.AnyAsync(
                x => x.ServiceCaseId == Id && !x.IsDeleted,
                cancellationToken))
            return "Case yang sudah memiliki Work Order tidak dapat dihapus.";
        if (Kind == "work-order" && await db.ServiceAssignments.AnyAsync(
                x => x.WorkOrderId == Id && !x.IsDeleted,
                cancellationToken))
            return "Work Order yang sudah memiliki Service Assignment tidak dapat dihapus.";
        if (Kind == "work-order" && await db.WorkOrderLineItems.AnyAsync(
                x => x.WorkOrderId == Id && !x.IsDeleted,
                cancellationToken))
            return "Work Order yang sudah memiliki Line Item tidak dapat dihapus.";

        if (Kind == "task" && entity is WorkTask task && task.SourceType != TaskSourceTypes.Manual)
            return "Task workflow harus diproses melalui dokumen sumber.";
        if (UsesCancellation && !await permissionChecker.HasPermissionAsync(
                User, definition.Resource, Kind == "task" ? PermissionActions.Edit : PermissionActions.Cancel))
            return "Anda tidak memiliki izin untuk membatalkan record ini.";

        var supportsArchive = UsesCancellation || HasWritableProperty(entity, "IsDeleted") ||
            HasWritableProperty(entity, "IsActive") ||
            !string.IsNullOrWhiteSpace(definition.CancelStatus);
        return supportsArchive
            ? null
            : "Record ini tidak mendukung penghapusan langsung. Gunakan action lifecycle yang tersedia.";
    }

    private async Task<object?> FindAsync(
        DeletionDefinition definition,
        CancellationToken cancellationToken)
    {
        var mappedType = db.Model.GetEntityTypes()
            .Select(x => x.ClrType)
            .FirstOrDefault(x => x.Name == definition.EntityTypeName);
        return mappedType is null
            ? null
            : await db.FindAsync(mappedType, [Id], cancellationToken);
    }

    private static string BuildLabel(object entity)
    {
        var code = FirstText(entity, "Code", "Number", "AccountNumber", "ReferenceCode", "FieldKey");
        var name = FirstText(entity, "Name", "DisplayName", "Title", "LegalName");
        return (code, name) switch
        {
            ({ Length: > 0 }, { Length: > 0 }) => $"{code} - {name}",
            ({ Length: > 0 }, _) => code,
            (_, { Length: > 0 }) => name,
            _ => "Record"
        };
    }

    private static Dictionary<string, object?> Snapshot(object entity) =>
        entity.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(x => x.CanRead && x.Name is "Id" or "Code" or "Number" or "Name" or
                "Status" or "IsActive" or "IsDeleted" or "Version" or "UpdatedAt" or
                "UpdatedBy" or "DeletedAt" or "DeletedBy")
            .ToDictionary(x => x.Name, x => x.GetValue(entity));

    private static bool HasWritableProperty(object entity, string name) =>
        entity.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.CanWrite == true;

    private static bool TrySet(object entity, string name, object value)
    {
        var property = entity.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
        if (property?.CanWrite != true) return false;
        var targetType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        property.SetValue(entity, targetType.IsInstanceOfType(value) ? value : Convert.ChangeType(value, targetType));
        return true;
    }

    private static void TrySetDate(object entity, string name, DateTime value)
    {
        var property = entity.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
        if (property?.CanWrite != true) return;
        var targetType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        if (targetType == typeof(DateTime)) property.SetValue(entity, value);
        else if (targetType == typeof(DateTimeOffset)) property.SetValue(entity, new DateTimeOffset(value));
    }

    private static bool? ReadBool(object entity, string name) =>
        entity.GetType().GetProperty(name)?.GetValue(entity) as bool?;

    private static long ReadLong(object entity, string name)
    {
        var value = entity.GetType().GetProperty(name)?.GetValue(entity);
        return value is null ? 0 : Convert.ToInt64(value);
    }

    private static string? ReadText(object entity, string name) =>
        entity.GetType().GetProperty(name)?.GetValue(entity)?.ToString();

    private static string? FirstText(object entity, params string[] names) =>
        names.Select(x => ReadText(entity, x)).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));

    private static bool ApplySoftDelete(
        object entity,
        DeletionDefinition definition,
        Guid? actorId)
    {
        var changed = false;
        changed |= TrySet(entity, "IsDeleted", true);
        changed |= TrySet(entity, "IsActive", false);
        if (!string.IsNullOrWhiteSpace(definition.CancelStatus))
            changed |= TrySet(entity, "Status", definition.CancelStatus);
        if (!changed) return false;

        var now = DateTime.UtcNow;
        TrySetDate(entity, "DeletedAt", now);
        TrySetDate(entity, "UpdatedAt", now);
        TrySetDate(entity, "RevokedAt", now);
        if (actorId.HasValue)
        {
            TrySet(entity, "DeletedBy", actorId.Value);
            TrySet(entity, "UpdatedBy", actorId.Value);
            TrySet(entity, "RevokedBy", actorId.Value);
        }
        var currentVersion = ReadLong(entity, "Version");
        if (currentVersion > 0) TrySet(entity, "Version", currentVersion + 1);
        return true;
    }

    private static string BuildSkippedMessage(IReadOnlyList<string> skipped)
    {
        if (skipped.Count == 0) return "Tidak ada record yang dapat dihapus.";
        var details = string.Join("; ", skipped.Take(3));
        var remainder = skipped.Count > 3
            ? $"; dan {skipped.Count - 3} record lainnya"
            : string.Empty;
        return $"{skipped.Count} record dilewati. {details}{remainder}.";
    }

    private sealed record DeletionDefinition(
        string EntityTypeName,
        string Resource,
        string Label,
        string[]? AllowedStatuses = null,
        string? CancelStatus = null,
        string? ImmutableReason = null);

    private sealed record BulkDeletedRecord(
        Guid Id,
        string Label,
        Dictionary<string, object?> Before,
        object Entity);

    private const int MaximumBulkDeleteCount = 200;

    private static readonly IReadOnlyDictionary<string, DeletionDefinition> Definitions =
        new Dictionary<string, DeletionDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["company"] = new("Company", PermissionResources.Company, "Company"),
            ["branch"] = new("Branch", PermissionResources.Branch, "Branch"),
            ["warehouse"] = new("Warehouse", PermissionResources.Warehouse, "Warehouse"),
            ["department"] = new("Department", PermissionResources.Department, "Department"),
            ["business-partner"] = new("BusinessPartner", PermissionResources.BusinessPartner, "Business Partner"),
            ["business-partner-group"] = new("BusinessPartnerGroup", PermissionResources.BusinessPartnerGroup, "Business Partner Group"),
            ["holiday-calendar"] = new("HolidayCalendarEvent", PermissionResources.HolidayCalendar, "Holiday Calendar"),
            ["currency"] = new("Currency", PermissionResources.Currency, "Currency"),
            ["bank"] = new("Bank", PermissionResources.Bank, "Bank"),
            ["position"] = new("Position", PermissionResources.Position, "Position"),
            ["product"] = new("Product", PermissionResources.Product, "Product"),
            ["category"] = new("ProductCategory", PermissionResources.Product, "Product Category"),
            ["brand"] = new("ProductBrand", PermissionResources.Product, "Product Brand"),
            ["product-type"] = new("ProductTypeMaster", PermissionResources.Product, "Product Type"),
            ["uom-category"] = new("UomCategory", PermissionResources.Product, "UOM Category"),
            ["uom"] = new("UnitOfMeasure", PermissionResources.Product, "Unit of Measure"),
            ["exchange-rate"] = new("ExchangeRate", PermissionResources.ExchangeRate, "Exchange Rate",
                ImmutableReason: "Exchange Rate bersifat immutable. Koreksi harus dibuat sebagai version baru dan histori tidak dapat dihapus."),
            ["sales-price-list"] = new("SalesPriceList", PermissionResources.SalesPriceList, "Sales Price List"),
            ["purchase-price-list"] = new("PurchasePriceList", PermissionResources.PurchasePriceList, "Purchase Price List"),
            ["payment-term"] = new("PaymentTerm", PermissionResources.PaymentTerm, "Payment Term"),
            ["payment-method"] = new("PaymentMethod", PermissionResources.PaymentMethod, "Payment Method"),
            ["finance-account"] = new("FinanceAccount", PermissionResources.FinanceAccount, "Chart of Accounts",
                ImmutableReason: "Chart of Accounts harus dihapus melalui approval Request Delete pada halaman Edit."),
            ["finance-account-subtype"] = new("FinanceAccountSubtype", PermissionResources.FinanceAccount, "Account Subtype"),
            ["tax-code"] = new("TaxCode", PermissionResources.TaxCode, "Tax Code"),
            ["fiscal-calendar"] = new("FiscalYear", PermissionResources.FiscalPeriod, "Fiscal Calendar", ["Draft"]),
            ["adjustment-reason"] = new("InventoryAdjustmentReason", PermissionResources.Inventory, "Adjustment Reason"),
            ["reorder"] = new("ReorderPolicy", PermissionResources.Inventory, "Reorder Policy"),
            ["workflow"] = new("WorkflowDefinition", PermissionResources.Workflow, "Workflow Approval"),
            ["case"] = new("ServiceCase", PermissionResources.Case, "Case"),
            ["work-order"] = new("WorkOrder", PermissionResources.WorkOrder, "Work Order", ["Draft"]),
            ["service-assignment"] = new("ServiceAssignment", PermissionResources.ServiceAssignment, "Service Assignment", ["Assigned"]),
            ["work-order-line-item"] = new("WorkOrderLineItem", PermissionResources.WorkOrderLineItem, "Work Order Line Item", ["Planned"]),
            ["opportunity"] = new("Opportunity", PermissionResources.Opportunity, "Opportunity"),
            ["quotation"] = new("Quotation", PermissionResources.Quotation, "Quotation", ["Draft"]),
            ["sales-order"] = new("SalesOrder", PermissionResources.SalesOrder, "Sales Order", ["Draft"]),
            ["sales-invoice"] = new("SalesInvoice", PermissionResources.SalesInvoice, "Sales Invoice", ["Draft"]),
            ["purchase-request"] = new("PurchaseRequest", PermissionResources.Purchasing, "Purchase Request", ["Draft"], "Cancelled"),
            ["purchase-order"] = new("PurchaseOrder", PermissionResources.Purchasing, "Purchase Order", ["Draft"], "Cancelled"),
            ["goods-receipt"] = new("PurchaseReceipt", PermissionResources.Purchasing, "Goods Receipt", ["Draft"], "Cancelled"),
            ["supplier-invoice"] = new("SupplierInvoice", PermissionResources.Purchasing, "Supplier Invoice", ["Draft"], "Cancelled"),
            ["payment"] = new("Payment", PermissionResources.Payment, "Payment", ["Draft"], "Cancelled"),
            ["open-item"] = new("OpenItem", PermissionResources.Payment, "Open Item",
                ImmutableReason: "Open Item berasal dari transaksi sumber. Hapus atau batalkan dokumen sumber untuk menutupnya."),
            ["general-journal"] = new("JournalEntry", PermissionResources.GeneralJournal, "General Journal", ["Draft"], "Cancelled"),
            ["reservation"] = new("InventoryReservation", PermissionResources.Inventory, "Inventory Reservation",
                ImmutableReason: "Reservation harus dilepas melalui dokumen sumber agar kuantitas dan audit tetap konsisten."),
            ["transfer"] = new("InventoryTransfer", PermissionResources.Inventory, "Inventory Transfer", ["Draft"], "Cancelled"),
            ["adjustment"] = new("InventoryAdjustment", PermissionResources.Inventory, "Inventory Adjustment", ["Draft"], "Cancelled"),
            ["stock-count"] = new("InventoryStockCount", PermissionResources.Inventory, "Inventory Stock Count", ["Draft"], "Cancelled"),
            ["task"] = new("WorkTask", PermissionResources.Task, "Task", ["ToDo", "InProgress"]),
            ["form-configuration"] = new("FormDefinition", PermissionResources.FormConfiguration, "Form Configuration"),
            ["report-definition"] = new("ReportDefinition", PermissionResources.Reporting, "Report Definition"),
            ["report-saved-view"] = new("ReportSavedView", PermissionResources.Reporting, "Saved View"),
            ["report-dashboard"] = new("Dashboard", PermissionResources.Reporting, "Dashboard"),
            ["report-schedule"] = new("ReportSchedule", PermissionResources.Reporting, "Report Schedule"),
            ["api-client"] = new("ApiClient", PermissionResources.IntegrationApi, "API Client", ["Active", "Inactive"], "Revoked"),
            ["webhook"] = new("WebhookSubscription", PermissionResources.IntegrationApi, "Webhook", ["Active", "Paused"], "Revoked")
        };
}
