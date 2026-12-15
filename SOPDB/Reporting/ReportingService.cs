using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Reporting;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Reporting;

namespace SOPDB.Reporting;

public sealed class ReportingService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    TransactionNumberService numberService,
    AuditService audit,
    ReportScheduleExecutionContext? scheduledExecution = null) : IReportingService
{
    public const string ReportDefinitionSequence = "REPORT_DEFINITION";
    public const string SavedViewSequence = "SAVED_VIEW";
    public const string DashboardSequence = "DASHBOARD";
    public const string ReportScheduleSequence = "REPORT_SCHEDULE";
    public const string ReportExecutionDocumentType = "REPORT_EXECUTION";

    public static string DatasetResource(string code) => DatasetPolicies.TryGetValue(code, out var policy) ? policy.RequiredResource : "";

    private static readonly IReadOnlyDictionary<string, DatasetPolicy>
        DatasetPolicies = new Dictionary<string, DatasetPolicy>
        {
            [ReportDatasetCodes.Company] =
                new(PermissionResources.Company, "Companies"),
            [ReportDatasetCodes.BusinessPartner] =
                new(PermissionResources.BusinessPartner, "BusinessPartners"),
            [ReportDatasetCodes.Product] =
                new(PermissionResources.Product, "Products"),
            [ReportDatasetCodes.InventoryStock] =
                new(PermissionResources.Inventory, "StockBalances"),
            [ReportDatasetCodes.OpportunityPipeline] =
                new(PermissionResources.Opportunity, "Opportunities"),
            [ReportDatasetCodes.Quotation] =
                new(PermissionResources.Quotation, "Quotations"),
            [ReportDatasetCodes.SalesOrder] =
                new(PermissionResources.SalesOrder, "SalesOrders"),
            [ReportDatasetCodes.Purchasing] =
                new(PermissionResources.Purchasing, "PurchaseOrders"),
            [ReportDatasetCodes.Payment] =
                new(PermissionResources.Payment, "Payments"),
            [ReportDatasetCodes.FinanceReference] =
                new(PermissionResources.FinanceAccount, "FinanceAccounts"),
            [ReportDatasetCodes.FinancialLedger] = new(PermissionResources.GeneralJournal, "JournalEntries"),
            [ReportDatasetCodes.FinancialTrialBalance] = new(PermissionResources.GeneralJournal, "JournalEntries"),
            [ReportDatasetCodes.FinancialBalanceSheet] = new(PermissionResources.GeneralJournal, "JournalEntries"),
            [ReportDatasetCodes.FinancialProfitLoss] = new(PermissionResources.GeneralJournal, "JournalEntries"),
            [ReportDatasetCodes.FinancialCashFlow] = new(PermissionResources.GeneralJournal, "JournalEntries"),
            [ReportDatasetCodes.FinancialControlReconciliation] = new(PermissionResources.GeneralJournal, "JournalEntries"),
            [ReportDatasetCodes.FinancialControlSources] = new(PermissionResources.GeneralJournal, "JournalEntries"),
            [ReportDatasetCodes.FinancialWithholding] = new(PermissionResources.GeneralJournal, "PaymentWithholdings"),
            [ReportDatasetCodes.FinancialBudgetActual] = new(PermissionResources.GeneralJournal, "BudgetVersions"),
            [ReportDatasetCodes.FinancialFxValuations] = new(PermissionResources.GeneralJournal, "FxValuationRuns")
        };

    public async Task<ReportingResult> CreateDefinitionAsync(
        CreateReportDefinitionCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanReportingAsync(principal, PermissionActions.Create))
        {
            return ReportingResult.Failure(
                "Tidak memiliki akses membuat Report Definition.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ReportingResult.Failure("Identitas actor tidak valid.");
        }

        NormalizedDefinition normalized;
        try
        {
            DatasetPolicy? customPolicy = null;
            if (CustomReportDatasets.IsCustom(command.DatasetCode))
            {
                var dataset = await CustomReportDatasets.FindAsync(db, command.DatasetCode);
                var relation = CustomReportDatasets.Relations.SingleOrDefault(x => x.Code == dataset?.Value);
                if (relation is null || !await CustomReportDatasets.CanReadAsync(db, principal, relation))
                    return ReportingResult.Failure("Dataset gabungan tidak tersedia.");
                customPolicy = new(relation.Resource, "");
            }
            normalized = NormalizeDefinition(command, allowSystem: false, customPolicy);
        }
        catch (InvalidOperationException exception)
        {
            return ReportingResult.Failure(exception.Message);
        }

        var now = DateTime.UtcNow;
        var definition = new ReportDefinition
        {
            Code = await codeService.NextCodeAsync(
                ReportDefinitionSequence,
                "RPT",
                4),
            Name = normalized.Name,
            Description = normalized.Description,
            DatasetCode = normalized.DatasetCode,
            RequiredResource = normalized.Policy.RequiredResource,
            ReportType = normalized.ReportType,
            Status = ReportDefinitionStatuses.Draft,
            ColumnJson = normalized.ColumnJson,
            FilterJson = normalized.FilterJson,
            SortJson = normalized.SortJson,
            GroupJson = normalized.GroupJson,
            AggregateJson = normalized.AggregateJson,
            CalculatedFieldJson = normalized.CalculatedFieldJson,
            VisualizationJson = normalized.VisualizationJson,
            PreviewRowLimit = normalized.PreviewRowLimit,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.ReportDefinitions.Add(definition);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Reporting,
            definition.Id.ToString(),
            $"membuat Report Definition {definition.Code}.",
            after: Snapshot(definition),
            cancellationToken: cancellationToken);
        return ReportingResult.Success(definition.Id, definition.Code);
    }

    public async Task<ReportingResult> TestDefinitionAsync(
        Guid reportDefinitionId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanReportingAsync(principal, PermissionActions.Test))
        {
            return ReportingResult.Failure(
                "Tidak memiliki akses test Report Definition.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ReportingResult.Failure("Identitas actor tidak valid.");
        }
        var definition = await db.ReportDefinitions.SingleOrDefaultAsync(
            x => x.Id == reportDefinitionId && !x.IsDeleted,
            cancellationToken);
        if (definition is null)
        {
            return ReportingResult.Failure("Report Definition tidak ditemukan.");
        }
        if (definition.Version != baseVersion)
        {
            return ReportingResult.Failure(
                $"Report Definition sudah berubah. Version saat ini {definition.Version}.");
        }
        if (definition.Status != ReportDefinitionStatuses.Draft)
        {
            return ReportingResult.Failure(
                "Report Definition harus Draft untuk test.");
        }
        if (!DatasetPolicies.ContainsKey(definition.DatasetCode) && !CustomReportDatasets.IsCustom(definition.DatasetCode))
        {
            return ReportingResult.Failure("Dataset report tidak valid.");
        }

        var validation = await ValidateDefinitionAsync(definition, principal, cancellationToken);
        if (validation.Error is not null) return ReportingResult.Failure(validation.Error);

        var before = Snapshot(definition);
        definition.Status = ReportDefinitionStatuses.Tested;
        definition.TestedAt = DateTime.UtcNow;
        definition.TestedBy = actorId.Value;
        definition.TestResultJson = JsonSerializer.Serialize(new
        {
            succeeded = true,
            dataset = definition.DatasetCode,
            previewRowLimit = definition.PreviewRowLimit,
            rawSql = false,
            previewRows = validation.Rows,
            checkedAt = DateTime.UtcNow
        });
        Touch(definition, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "TEST",
            PermissionResources.Reporting,
            definition.Id.ToString(),
            $"test Report Definition {definition.Code}.",
            before,
            Snapshot(definition),
            cancellationToken: cancellationToken);
        return ReportingResult.Success(definition.Id, definition.Code);
    }

    public async Task<ReportingResult> PublishDefinitionAsync(
        Guid reportDefinitionId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanReportingAsync(principal, PermissionActions.Publish))
        {
            return ReportingResult.Failure(
                "Tidak memiliki akses publish Report Definition.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ReportingResult.Failure("Identitas actor tidak valid.");
        }
        var definition = await db.ReportDefinitions.SingleOrDefaultAsync(
            x => x.Id == reportDefinitionId && !x.IsDeleted,
            cancellationToken);
        if (definition is null)
        {
            return ReportingResult.Failure("Report Definition tidak ditemukan.");
        }
        if (definition.Version != baseVersion)
        {
            return ReportingResult.Failure(
                $"Report Definition sudah berubah. Version saat ini {definition.Version}.");
        }
        if (definition.Status != ReportDefinitionStatuses.Tested)
        {
            return ReportingResult.Failure(
                "Report Definition harus Tested sebelum Published.");
        }

        // Revalidate the current configuration and permissions, including legacy Tested rows.
        var validation = await ValidateDefinitionAsync(definition, principal, cancellationToken);
        if (validation.Error is not null) return ReportingResult.Failure(validation.Error);

        var before = Snapshot(definition);
        definition.Status = ReportDefinitionStatuses.Published;
        definition.PublishedAt = DateTime.UtcNow;
        definition.PublishedBy = actorId.Value;
        Touch(definition, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "PUBLISH",
            PermissionResources.Reporting,
            definition.Id.ToString(),
            $"publish Report Definition {definition.Code}.",
            before,
            Snapshot(definition),
            cancellationToken: cancellationToken);
        return ReportingResult.Success(definition.Id, definition.Code);
    }

    public async Task<ReportingResult> SaveViewAsync(
        SaveReportViewCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanReportingAsync(principal, PermissionActions.Create))
        {
            return ReportingResult.Failure(
                "Tidak memiliki akses membuat Saved View.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ReportingResult.Failure("Identitas actor tidak valid.");
        }
        var definition = await db.ReportDefinitions.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.ReportDefinitionId &&
                     x.Status == ReportDefinitionStatuses.Published &&
                     !x.IsDeleted,
                cancellationToken);
        if (definition is null)
        {
            return ReportingResult.Failure(
                "Saved View membutuhkan Report Definition Published.");
        }
        if (!await CanDatasetAsync(principal, definition.RequiredResource))
        {
            return ReportingResult.Failure(
                "Tidak memiliki akses dataset Report Definition.");
        }

        NormalizedSavedView normalized;
        try
        {
            normalized = await NormalizeSavedViewAsync(
                command,
                actorId.Value,
                cancellationToken);
            var filters = new System.Text.Json.Nodes.JsonArray(
                System.Text.Json.Nodes.JsonNode.Parse(definition.FilterJson),
                System.Text.Json.Nodes.JsonNode.Parse(normalized.FilterJson));
            var effective = new System.Text.Json.Nodes.JsonObject { ["all"] = filters }.ToJsonString();
            await new ReportDataEngine(db).ReadAsync(definition, principal, null, effective,
                normalized.SortJson, normalized.ColumnJson, 1, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidOperationException or JsonException or System.Reflection.TargetInvocationException)
        {
            return ReportingResult.Failure(exception.InnerException?.Message ?? exception.Message);
        }

        var now = DateTime.UtcNow;
        var view = new ReportSavedView
        {
            Code = await codeService.NextCodeAsync(
                SavedViewSequence,
                "RV",
                5),
            ReportDefinitionId = definition.Id,
            OwnerUserId = actorId.Value,
            Name = normalized.Name,
            Scope = normalized.Scope,
            RoleId = normalized.RoleId,
            AssignmentGroupId = normalized.AssignmentGroupId,
            FilterJson = normalized.FilterJson,
            SortJson = normalized.SortJson,
            ColumnJson = normalized.ColumnJson,
            IsDefault = normalized.IsDefault,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.ReportSavedViews.Add(view);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Reporting,
            view.Id.ToString(),
            $"membuat Saved View {view.Code}.",
            after: Snapshot(view),
            cancellationToken: cancellationToken);
        return ReportingResult.Success(view.Id, view.Code);
    }

    public async Task<ReportingResult> CreateScheduleAsync(
        CreateReportScheduleCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanReportingAsync(principal, PermissionActions.Create))
        {
            return ReportingResult.Failure(
                "Tidak memiliki akses membuat Report Schedule.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ReportingResult.Failure("Identitas actor tidak valid.");
        }
        var definition = await db.ReportDefinitions.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.ReportDefinitionId &&
                     x.Status == ReportDefinitionStatuses.Published &&
                     !x.IsDeleted,
                cancellationToken);
        if (definition is null)
        {
            return ReportingResult.Failure(
                "Schedule membutuhkan Report Definition Published.");
        }
        if (!await CanDatasetAsync(principal, definition.RequiredResource))
        {
            return ReportingResult.Failure(
                "Tidak memiliki akses dataset Report Definition.");
        }

        NormalizedSchedule normalized;
        try
        {
            normalized = await NormalizeScheduleAsync(
                command,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return ReportingResult.Failure(exception.Message);
        }

        if (!await CanReportingAsync(principal, PermissionActions.Export))
            return ReportingResult.Failure("Schedule owner needs report export permission.");
        if (normalized.SavedViewId.HasValue)
        {
            var view = await db.ReportSavedViews.AsNoTracking().SingleAsync(x => x.Id == normalized.SavedViewId, cancellationToken);
            foreach (var recipient in normalized.RecipientUserIds.Append(actorId.Value).Distinct())
                if (!await ReportViewAccess.AllowsAsync(db, view, recipient, cancellationToken))
                    return ReportingResult.Failure("The saved view must be shared with the owner and every schedule recipient.");
        }

        var now = DateTime.UtcNow;
        var schedule = new ReportSchedule
        {
            Code = await codeService.NextCodeAsync(
                ReportScheduleSequence,
                "RSC",
                5),
            ReportDefinitionId = definition.Id,
            SavedViewId = normalized.SavedViewId,
            Name = normalized.Name,
            Frequency = normalized.Frequency,
            Timezone = normalized.Timezone,
            CronExpression = normalized.CronExpression,
            DeliveryTime = normalized.DeliveryTime,
            ValidFrom = normalized.ValidFrom,
            ValidTo = normalized.ValidTo,
            OutputFormatsJson = JsonSerializer.Serialize(normalized.OutputFormats),
            RecipientUserIdsJson = JsonSerializer.Serialize(
                normalized.RecipientUserIds),
            EmailAttachmentEnabled = normalized.EmailAttachmentEnabled,
            SecureLinkExpiresInHours =
                normalized.SecureLinkExpiresInHours,
            RetryLimit = normalized.RetryLimit,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        try { schedule.NextRunAt = ReportScheduleCalendar.Next(schedule, now); }
        catch (InvalidOperationException e) { return ReportingResult.Failure(e.Message); }
        if (!schedule.NextRunAt.HasValue) return ReportingResult.Failure("Schedule has no future occurrence within its validity dates.");
        db.ReportSchedules.Add(schedule);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Reporting,
            schedule.Id.ToString(),
            $"membuat Report Schedule {schedule.Code}.",
            after: Snapshot(schedule),
            isSensitive: true,
            cancellationToken: cancellationToken);
        return ReportingResult.Success(schedule.Id, schedule.Code);
    }

    public async Task<ReportRunResult> RunAsync(
        RunReportCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(
            command with { OutputFormat = ReportOutputFormats.Screen },
            principal,
            createExport: false,
            cancellationToken);
    }

    public async Task<ReportRunResult> ExportAsync(
        RunReportCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        return await ExecuteAsync(
            command,
            principal,
            createExport: true,
            cancellationToken);
    }

    private async Task<ReportRunResult> ExecuteAsync(
        RunReportCommand command,
        ClaimsPrincipal principal,
        bool createExport,
        CancellationToken cancellationToken)
    {
        if (!await CanReportingAsync(
                principal,
                createExport ? PermissionActions.Export : PermissionActions.View))
        {
            return ReportRunResult.Failure(
                createExport
                    ? "Tidak memiliki akses export report."
                    : "Tidak memiliki akses menjalankan report.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ReportRunResult.Failure("Identitas actor tidak valid.");
        }
        var definition = await db.ReportDefinitions.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.ReportDefinitionId &&
                     x.Status == ReportDefinitionStatuses.Published &&
                     !x.IsDeleted,
                cancellationToken);
        if (definition is null)
        {
            return ReportRunResult.Failure(
                "Report Definition Published tidak ditemukan.");
        }
        if (!await CanDatasetAsync(principal, definition.RequiredResource))
        {
            return ReportRunResult.Failure(
                "Tidak memiliki akses dataset report.");
        }
        if (!ReportOutputFormats.All.Contains(command.OutputFormat))
        {
            return ReportRunResult.Failure("Output format report tidak valid.");
        }
        if (!createExport && command.OutputFormat != ReportOutputFormats.Screen)
        {
            return ReportRunResult.Failure(
                "Preview screen hanya menggunakan output Screen.");
        }
        if (createExport && command.OutputFormat == ReportOutputFormats.Screen)
        {
            return ReportRunResult.Failure(
                "Export wajib memakai CSV, XLSX, atau PDF.");
        }
        if (command.SavedViewId.HasValue &&
            !await db.ReportSavedViews.AsNoTracking().AnyAsync(
                x => x.Id == command.SavedViewId &&
                     x.ReportDefinitionId == definition.Id &&
                     !x.IsDeleted,
                cancellationToken))
        {
            return ReportRunResult.Failure(
                "Saved View tidak valid untuk report ini.");
        }

        string parameterJson;
        try
        {
            parameterJson = NormalizeJsonObject(
                command.ParameterJson,
                "Parameter");
        }
        catch (InvalidOperationException exception)
        {
            return ReportRunResult.Failure(exception.Message);
        }

        ReportTable data;
        string effectiveFilter;
        try
        {
            var view = command.SavedViewId.HasValue ? await db.ReportSavedViews.AsNoTracking().SingleAsync(x => x.Id == command.SavedViewId, cancellationToken) : null;
            if (view is not null && !await ReportViewAccess.AllowsAsync(db, view, actorId.Value, cancellationToken))
                return ReportRunResult.Failure("Saved view is not shared with your role or assignment group.");
            var filters = new List<System.Text.Json.Nodes.JsonNode?> { System.Text.Json.Nodes.JsonNode.Parse(definition.FilterJson) };
            if (view is not null) filters.Add(System.Text.Json.Nodes.JsonNode.Parse(view.FilterJson));
            if (parameterJson != "{}") filters.Add(System.Text.Json.Nodes.JsonNode.Parse(parameterJson));
            effectiveFilter = new System.Text.Json.Nodes.JsonObject { ["all"] = new System.Text.Json.Nodes.JsonArray(filters.ToArray()) }.ToJsonString();
            data = await new ReportDataEngine(db).ReadAsync(definition, principal, command.AsOfDate,
                effectiveFilter, view?.SortJson ?? definition.SortJson,
                view?.ColumnJson ?? definition.ColumnJson, createExport ? 100000 : definition.PreviewRowLimit, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidOperationException or JsonException or System.Reflection.TargetInvocationException)
        {
            return ReportRunResult.Failure(exception.InnerException?.Message ?? exception.Message);
        }
        var rowCount = data.Rows.Count;
        var snapshotKey = SnapshotKey(
            definition,
            command.SavedViewId,
            command.AsOfDate,
            parameterJson,
            actorId.Value);
        var execution = new ReportExecution
        {
            Number = await numberService.NextAsync(
                ReportExecutionDocumentType,
                "REX",
                6),
            ReportDefinitionId = definition.Id,
            SavedViewId = command.SavedViewId,
            ScheduleId = scheduledExecution?.ScheduleId,
            RequestedBy = actorId.Value,
            RequestedAt = DateTime.UtcNow,
            AsOfDate = command.AsOfDate,
            SnapshotKey = snapshotKey,
            ParameterJson = parameterJson,
            EffectiveFilterJson = effectiveFilter,
            OutputFormat = command.OutputFormat,
            Status = ReportExecutionStatuses.Completed,
            RowCount = rowCount,
            CompletedAt = DateTime.UtcNow,
            PermissionScopeHash = await ReportPermissionFingerprint.GetAsync(db, principal, definition.RequiredResource, cancellationToken, definition.DatasetCode)
        };
        data = data with { Context = await ReportExecutionContextBuilder.CreateAsync(db, permissionChecker, principal,
            definition, execution, effectiveFilter, cancellationToken) };
        execution.ResultJson = JsonSerializer.Serialize(data);
        db.ReportExecutions.Add(execution);
        ReportExport? export = null;
        if (createExport)
        {
            export = new ReportExport
            {
                ReportExecutionId = execution.Id,
                ExportFormat = command.OutputFormat,
                FileName =
                    $"{definition.Code}-{DateTime.UtcNow:yyyyMMddHHmmss}.{command.OutputFormat.ToLowerInvariant()}",
                StorageKey =
                    $"reports/{definition.Id:N}/{execution.Id:N}.{command.OutputFormat.ToLowerInvariant()}",
                RowCount = rowCount,
                MaskingApplied = true,
                SensitiveFieldsSuppressed = true,
                DownloadTokenHash = Hash(Guid.NewGuid().ToString("N")),
                ExpiresAt = DateTime.UtcNow.AddHours(scheduledExecution?.ExpiryHours ?? 72),
                RequestedBy = actorId.Value,
                CreatedAt = DateTime.UtcNow
            };
            db.ReportExports.Add(export);
            db.ReportArtifacts.Add(new ReportArtifact { ReportExportId = export.Id });
        }
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            createExport ? "EXPORT" : "PREVIEW",
            PermissionResources.Reporting,
            execution.Id.ToString(),
            createExport
                ? $"export report {definition.Code} ke {command.OutputFormat}."
                : $"preview report {definition.Code}.",
            after: new
            {
                Execution = Snapshot(execution),
                Export = export is null ? null : Snapshot(export)
            },
            isSensitive: createExport,
            cancellationToken: cancellationToken);
        return ReportRunResult.Success(
            execution.Id,
            execution.Number,
            execution.RowCount,
            snapshotKey,
            export?.Id);
    }

    private static NormalizedDefinition NormalizeDefinition(
        CreateReportDefinitionCommand command,
        bool allowSystem, DatasetPolicy? customPolicy = null)
    {
        var datasetCode = customPolicy is not null ? command.DatasetCode : RequiredAllowed(
            command.DatasetCode,
            ReportDatasetCodes.All,
            "Dataset");
        var policy = customPolicy ?? DatasetPolicies[datasetCode];
        var reportType = RequiredAllowed(
            command.ReportType,
            ReportDefinitionTypes.All,
            "Report Type");
        if (!allowSystem && reportType == ReportDefinitionTypes.System)
        {
            throw new InvalidOperationException(
                "System Report hanya boleh dibuat oleh seed/migration vendor.");
        }
        var previewLimit = Math.Clamp(command.PreviewRowLimit, 1, 1000);
        return new NormalizedDefinition(
            Required(command.Name, "Name", 200),
            Clean(command.Description, 2000),
            datasetCode,
            reportType,
            policy,
            NormalizeJsonArray(command.ColumnJson, "Column"),
            NormalizeJsonObject(command.FilterJson, "Filter"),
            NormalizeJsonArray(command.SortJson, "Sort"),
            NormalizeJsonArray(command.GroupJson, "Group"),
            NormalizeJsonArray(command.AggregateJson, "Aggregate"),
            NormalizeJsonArray(
                command.CalculatedFieldJson,
                "Calculated Field"),
            NormalizeJsonObject(
                command.VisualizationJson,
                "Visualization"),
            previewLimit);
    }

    private async Task<(string? Error, int Rows)> ValidateDefinitionAsync(ReportDefinition definition,
        ClaimsPrincipal principal, CancellationToken token)
    {
        if (!CustomReportDatasets.IsCustom(definition.DatasetCode) &&
            (!DatasetPolicies.TryGetValue(definition.DatasetCode, out var policy) || policy.RequiredResource != definition.RequiredResource))
            return ("Dataset resource mapping is invalid.", 0);
        if (!await CanDatasetAsync(principal, definition.RequiredResource))
            return ("Tidak memiliki akses dataset report.", 0);
        try
        {
            var data = await new ReportDataEngine(db).ReadAsync(definition, principal,
                await BusinessDateClock.CompanyTodayAsync(db, token), definition.FilterJson, definition.SortJson,
                definition.ColumnJson, Math.Clamp(definition.PreviewRowLimit, 1, 20), token);
            return (null, data.Rows.Count);
        }
        catch (Exception exception) when (exception is InvalidOperationException or JsonException or
            System.Reflection.TargetInvocationException or ArgumentException or KeyNotFoundException)
        {
            return (exception.InnerException?.Message ?? exception.Message, 0);
        }
    }

    private async Task<NormalizedSavedView> NormalizeSavedViewAsync(
        SaveReportViewCommand command,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var scope = RequiredAllowed(
            command.Scope,
            SavedViewScopes.All,
            "Scope");
        if (scope == SavedViewScopes.Role)
        {
            if (!command.RoleId.HasValue ||
                !await db.Roles.AsNoTracking().AnyAsync(
                    x => x.Id == command.RoleId.Value,
                    cancellationToken))
            {
                throw new InvalidOperationException(
                    "Role wajib valid untuk Saved View Role.");
            }
        }
        else if (command.RoleId.HasValue)
        {
            throw new InvalidOperationException(
                "Role hanya boleh diisi untuk Saved View Role.");
        }
        if (scope == SavedViewScopes.AssignmentGroup)
        {
            if (!command.AssignmentGroupId.HasValue ||
                !await db.AssignmentGroups.AsNoTracking().AnyAsync(
                    x => x.Id == command.AssignmentGroupId.Value &&
                         !x.IsDeleted,
                    cancellationToken))
            {
                throw new InvalidOperationException(
                    "Assignment Group wajib valid untuk Saved View Group.");
            }
        }
        else if (command.AssignmentGroupId.HasValue)
        {
            throw new InvalidOperationException(
                "Assignment Group hanya boleh diisi untuk Saved View Group.");
        }

        _ = actorId;
        return new NormalizedSavedView(
            Required(command.Name, "Name", 200),
            scope,
            command.RoleId,
            command.AssignmentGroupId,
            NormalizeJsonObject(command.FilterJson, "Filter"),
            NormalizeJsonArray(command.SortJson, "Sort"),
            NormalizeJsonArray(command.ColumnJson, "Column"),
            command.IsDefault);
    }

    private async Task<NormalizedSchedule> NormalizeScheduleAsync(
        CreateReportScheduleCommand command,
        CancellationToken cancellationToken)
    {
        var frequency = RequiredAllowed(
            command.Frequency,
            ReportScheduleFrequencies.All,
            "Frequency");
        if (command.ValidTo.HasValue &&
            command.ValidTo.Value < command.ValidFrom)
        {
            throw new InvalidOperationException(
                "Periode schedule tidak valid.");
        }
        if (frequency == ReportScheduleFrequencies.Custom &&
            string.IsNullOrWhiteSpace(command.CronExpression))
        {
            throw new InvalidOperationException(
                "Cron expression wajib untuk schedule Custom.");
        }
        var formats = command.OutputFormats
            .Select(x => x.Trim().ToUpperInvariant())
            .Distinct()
            .ToArray();
        if (formats.Length == 0 ||
            formats.Any(x => x == ReportOutputFormats.Screen ||
                             !ReportOutputFormats.All.Contains(x)))
        {
            throw new InvalidOperationException(
                "Output format schedule harus CSV, XLSX, atau PDF.");
        }
        if (command.EmailAttachmentEnabled &&
            formats.Contains(ReportOutputFormats.Pdf) &&
            command.SecureLinkExpiresInHours < 1)
        {
            throw new InvalidOperationException(
                "Secure link expiry wajib valid untuk schedule dengan attachment.");
        }
        var recipients = command.RecipientUserIds.Distinct().ToArray();
        if (recipients.Length == 0)
        {
            throw new InvalidOperationException(
                "Schedule wajib memiliki minimal satu recipient.");
        }
        var activeRecipients = await db.Users.AsNoTracking()
            .CountAsync(
                x => recipients.Contains(x.Id) &&
                     x.Status == "Active",
                cancellationToken);
        if (activeRecipients != recipients.Length)
        {
            throw new InvalidOperationException(
                "Semua recipient schedule harus user aktif.");
        }
        if (command.SavedViewId.HasValue &&
            !await db.ReportSavedViews.AsNoTracking().AnyAsync(
                x => x.Id == command.SavedViewId &&
                     x.ReportDefinitionId == command.ReportDefinitionId &&
                     !x.IsDeleted,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Saved View schedule tidak valid.");
        }

        return new NormalizedSchedule(
            command.SavedViewId,
            Required(command.Name, "Name", 200),
            frequency,
            Required(command.Timezone, "Timezone", 80),
            Clean(command.CronExpression, 120),
            command.DeliveryTime,
            command.ValidFrom,
            command.ValidTo,
            formats,
            recipients,
            command.EmailAttachmentEnabled,
            Math.Clamp(command.SecureLinkExpiresInHours, 1, 720),
            Math.Clamp(command.RetryLimit, 0, 10));
    }

    private async Task<int> DatasetRowCountAsync(
        string datasetCode,
        DateOnly? asOfDate,
        CancellationToken cancellationToken)
    {
        _ = asOfDate;
        return datasetCode switch
        {
            ReportDatasetCodes.Company =>
                await db.Companies.CountAsync(x => !x.IsDeleted, cancellationToken),
            ReportDatasetCodes.BusinessPartner =>
                await db.BusinessPartners.CountAsync(cancellationToken),
            ReportDatasetCodes.Product =>
                await db.Products.CountAsync(cancellationToken),
            ReportDatasetCodes.InventoryStock =>
                await db.StockBalances.CountAsync(cancellationToken),
            ReportDatasetCodes.OpportunityPipeline =>
                await db.Opportunities.CountAsync(cancellationToken),
            ReportDatasetCodes.Quotation =>
                await db.Quotations.CountAsync(cancellationToken),
            ReportDatasetCodes.SalesOrder =>
                await db.SalesOrders.CountAsync(cancellationToken),
            ReportDatasetCodes.Purchasing =>
                await db.PurchaseOrders.CountAsync(cancellationToken),
            ReportDatasetCodes.Payment =>
                await db.Payments.CountAsync(cancellationToken),
            ReportDatasetCodes.FinanceReference =>
                await db.FinanceAccounts.CountAsync(
                    x => !x.IsDeleted,
                    cancellationToken),
            _ => 0
        };
    }

    private async Task<bool> CanReportingAsync(
        ClaimsPrincipal principal,
        string action) =>
        await permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.Reporting,
            action);

    private async Task<bool> CanDatasetAsync(
        ClaimsPrincipal principal,
        string resource) =>
        await permissionChecker.HasPermissionAsync(
            principal,
            resource,
            PermissionActions.View);

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static void Touch(ReportDefinition definition, Guid actorId)
    {
        definition.UpdatedAt = DateTime.UtcNow;
        definition.UpdatedBy = actorId;
        definition.Version++;
    }

    private static string Required(string? value, string name, int maxLength)
    {
        var cleaned = Clean(value, maxLength);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            throw new InvalidOperationException($"{name} wajib diisi.");
        }
        return cleaned;
    }

    private static string RequiredAllowed(
        string? value,
        IReadOnlyCollection<string> allowed,
        string name)
    {
        var cleaned = Required(value, name, 50);
        if (!allowed.Contains(cleaned))
        {
            throw new InvalidOperationException($"{name} tidak valid.");
        }
        return cleaned;
    }

    private static string? Clean(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static string NormalizeJsonObject(string? json, string name) =>
        NormalizeJson(json, name, mustBeArray: false);

    private static string NormalizeJsonArray(string? json, string name) =>
        NormalizeJson(json, name, mustBeArray: true);

    private static string NormalizeJson(
        string? json,
        string name,
        bool mustBeArray)
    {
        var candidate = string.IsNullOrWhiteSpace(json)
            ? mustBeArray ? "[]" : "{}"
            : json.Trim();
        if (ContainsUnsafeExpression(candidate))
        {
            throw new InvalidOperationException(
                $"{name} tidak boleh berisi raw SQL/script.");
        }
        try
        {
            using var document = JsonDocument.Parse(candidate);
            if (mustBeArray &&
                document.RootElement.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException(
                    $"{name} harus berupa array JSON.");
            }
            if (!mustBeArray &&
                document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException(
                    $"{name} harus berupa object JSON.");
            }
            return document.RootElement.GetRawText();
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                $"{name} harus berupa JSON valid.");
        }
    }

    private static bool ContainsUnsafeExpression(string value)
    {
        var unsafeTokens = new[]
        {
            "select ", "insert ", "update ", "delete ", "drop ",
            "alter ", "truncate ", "exec ", "execute ", "<script",
            "javascript:", "system.", "process.", "file:"
        };
        return unsafeTokens.Any(token =>
            value.Contains(token, StringComparison.OrdinalIgnoreCase));
    }

    private static string SnapshotKey(
        ReportDefinition definition,
        Guid? savedViewId,
        DateOnly? asOfDate,
        string parameterJson,
        Guid actorId) =>
        Hash(
            $"{definition.Id:N}:{definition.Version}:{savedViewId?.ToString("N")}:{asOfDate}:{parameterJson}:{actorId:N}");

    private static string Hash(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static object Snapshot(ReportDefinition definition) => new
    {
        definition.Id,
        definition.Code,
        definition.Name,
        definition.DatasetCode,
        definition.RequiredResource,
        definition.ReportType,
        definition.Status,
        definition.PreviewRowLimit,
        definition.IsSystem,
        definition.Version
    };

    private static object Snapshot(ReportSavedView view) => new
    {
        view.Id,
        view.Code,
        view.ReportDefinitionId,
        view.Name,
        view.Scope,
        view.RoleId,
        view.AssignmentGroupId,
        view.IsDefault,
        view.Version
    };

    private static object Snapshot(ReportSchedule schedule) => new
    {
        schedule.Id,
        schedule.Code,
        schedule.ReportDefinitionId,
        schedule.SavedViewId,
        schedule.Frequency,
        schedule.Timezone,
        schedule.Status,
        schedule.NextRunAt,
        schedule.Version
    };

    private static object Snapshot(ReportExecution execution) => new
    {
        execution.Id,
        execution.Number,
        execution.ReportDefinitionId,
        execution.SavedViewId,
        execution.AsOfDate,
        execution.OutputFormat,
        execution.Status,
        execution.RowCount,
        execution.SnapshotKey
    };

    private static object Snapshot(ReportExport export) => new
    {
        export.Id,
        export.ReportExecutionId,
        export.ExportFormat,
        export.FileName,
        export.RowCount,
        export.MaskingApplied,
        export.SensitiveFieldsSuppressed,
        export.ExpiresAt
    };

    private sealed record DatasetPolicy(
        string RequiredResource,
        string PhysicalSource);

    private sealed record NormalizedDefinition(
        string Name,
        string? Description,
        string DatasetCode,
        string ReportType,
        DatasetPolicy Policy,
        string ColumnJson,
        string FilterJson,
        string SortJson,
        string GroupJson,
        string AggregateJson,
        string CalculatedFieldJson,
        string VisualizationJson,
        int PreviewRowLimit);

    private sealed record NormalizedSavedView(
        string Name,
        string Scope,
        Guid? RoleId,
        Guid? AssignmentGroupId,
        string FilterJson,
        string SortJson,
        string ColumnJson,
        bool IsDefault);

    private sealed record NormalizedSchedule(
        Guid? SavedViewId,
        string Name,
        string Frequency,
        string Timezone,
        string? CronExpression,
        TimeOnly? DeliveryTime,
        DateOnly ValidFrom,
        DateOnly? ValidTo,
        IReadOnlyList<string> OutputFormats,
        IReadOnlyList<Guid> RecipientUserIds,
        bool EmailAttachmentEnabled,
        int SecureLinkExpiresInHours,
        int RetryLimit);
}
