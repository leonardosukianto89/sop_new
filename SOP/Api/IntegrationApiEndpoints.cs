using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Security;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Integration;

namespace SOP.Api;

public static partial class IntegrationApiEndpoints
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapIntegrationApi(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1");
        MapPaymentWithholding(group);
        MapJournalSchedules(group);
        MapBudgets(group);
        MapFxValuations(group);

        group.MapGet("/openapi.json", () => Results.Json(OpenApiDocument()))
            .AllowAnonymous();

        group.MapGet("/ping", () => Results.Json(new
        {
            status = "ok",
            apiVersion = "v1",
            serverTimeUtc = DateTime.UtcNow
        })).AllowAnonymous();

        group.MapPost(
            "/oauth/token",
            async (
                HttpContext context,
                IIntegrationApiService integration,
                IntegrationApiTokenService tokens,
                IntegrationApiRateLimiter rateLimiter,
                CancellationToken cancellationToken) =>
            {
                var request = await ReadTokenRequestAsync(context.Request, cancellationToken);
                if (request is null ||
                    request.GrantType != "client_credentials" ||
                    string.IsNullOrWhiteSpace(request.ClientId) ||
                    string.IsNullOrWhiteSpace(request.ClientSecret))
                {
                    return Problem(
                        StatusCodes.Status400BadRequest,
                        "invalid_request",
                        "grant_type client_credentials, client_id, dan client_secret wajib diisi.");
                }

                var authenticated = await integration.AuthenticateAsync(
                    request.ClientId,
                    request.ClientSecret,
                    cancellationToken);
                if (!authenticated.Succeeded)
                {
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            StatusCodes.Status401Unauthorized,
                            "OAUTH_TOKEN",
                            PermissionActions.Create,
                            null,
                            authenticated.ErrorCode,
                            authenticated.ErrorMessage,
                            0),
                        cancellationToken);
                    return Problem(
                        StatusCodes.Status401Unauthorized,
                        authenticated.ErrorCode ?? "invalid_client",
                        authenticated.ErrorMessage ?? "Client tidak valid.");
                }

                var limited = ApplyRuntimeLimits(
                    context,
                    authenticated,
                    rateLimiter);
                if (!limited.Succeeded)
                {
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            StatusFromFailure(limited),
                            "OAUTH_TOKEN",
                            PermissionActions.Create,
                            null,
                            limited.ErrorCode,
                            limited.ErrorMessage,
                            0),
                        cancellationToken);
                    return Reject(context, limited);
                }

                var token = tokens.Create(
                    authenticated.ApiClientId!.Value,
                    authenticated.ClientId!,
                    TimeSpan.FromHours(1));
                await integration.WriteIntegrationLogAsync(
                    LogCommand(
                        context,
                        IntegrationLogDirections.Inbound,
                        authenticated.ApiClientId,
                        StatusCodes.Status200OK,
                        "OAUTH_TOKEN",
                        PermissionActions.Create,
                        null,
                        null,
                        null,
                        0),
                    cancellationToken);
                return Results.Json(new
                {
                    access_token = token,
                    token_type = "Bearer",
                    expires_in = 3600,
                    scope = "api:v1"
                });
            }).AllowAnonymous();

        group.MapGet(
            "/metadata/resources",
            async (
                HttpContext context,
                IIntegrationApiService integration,
                IntegrationApiTokenService tokens,
                IntegrationApiRateLimiter rateLimiter,
                IPermissionChecker permissionChecker,
                CancellationToken cancellationToken) =>
            {
                var authenticated = await AuthenticateRequestAsync(
                    context,
                    integration,
                    tokens,
                    rateLimiter,
                    cancellationToken);
                if (!authenticated.Succeeded)
                {
                    return Reject(context, authenticated);
                }

                var resources = new List<object>();
                foreach (var resource in PermissionResources.All)
                {
                    var actions = new List<string>();
                    foreach (var action in PermissionActions.All)
                    {
                        if (await permissionChecker.HasPermissionAsync(
                                authenticated.Principal!,
                                resource,
                                action))
                        {
                            actions.Add(action);
                        }
                    }
                    if (actions.Count > 0)
                    {
                        resources.Add(new
                        {
                            code = resource,
                            label = PermissionResources.Label(resource),
                            actions
                        });
                    }
                }

                return Results.Json(new
                {
                    apiVersion = "v1",
                    resources
                });
            });

        group.MapGet(
            "/transactions/general-journals/{id:guid}",
            async (
                Guid id,
                string? fields,
                HttpContext context,
                ApplicationDbContext db,
                IIntegrationApiService integration,
                IntegrationApiTokenService tokens,
                IntegrationApiRateLimiter rateLimiter,
                IPermissionChecker permissionChecker,
                IFieldAccessService fieldAccessService,
                CancellationToken cancellationToken) =>
            {
                var stopwatch = Stopwatch.StartNew();
                var authenticated = await AuthenticateRequestAsync(
                    context,
                    integration,
                    tokens,
                    rateLimiter,
                    cancellationToken);
                if (!authenticated.Succeeded)
                {
                    return Reject(context, authenticated);
                }

                if (!await permissionChecker.HasPermissionAsync(
                        authenticated.Principal!,
                        PermissionResources.GeneralJournal,
                        PermissionActions.View))
                {
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            StatusCodes.Status403Forbidden,
                            PermissionResources.GeneralJournal,
                            PermissionActions.View,
                            null,
                            "permission_denied",
                            "Tidak memiliki akses melihat General Journal.",
                            stopwatch.ElapsedMilliseconds),
                        cancellationToken);
                    return Problem(
                        StatusCodes.Status403Forbidden,
                        "permission_denied",
                        "Tidak memiliki akses melihat General Journal.");
                }

                var journal = await db.JournalEntries.AsNoTracking()
                    .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
                if (journal is null)
                {
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            StatusCodes.Status404NotFound,
                            PermissionResources.GeneralJournal,
                            PermissionActions.View,
                            null,
                            "not_found",
                            "General Journal tidak ditemukan.",
                            stopwatch.ElapsedMilliseconds),
                        cancellationToken);
                    return Problem(
                        StatusCodes.Status404NotFound,
                        "not_found",
                        "General Journal tidak ditemukan.");
                }

                var lines = await db.JournalEntryLines.AsNoTracking()
                    .Where(x => x.JournalEntryId == journal.Id)
                    .OrderBy(x => x.LineNumber)
                    .ToListAsync(cancellationToken);
                var policy = await fieldAccessService.GetPolicyAsync(
                    authenticated.Principal!,
                    PermissionResources.GeneralJournal,
                    contextEntityId: journal.Id.ToString(),
                    cancellationToken: cancellationToken);
                SetEntityTagHeaders(context, journal.Version);

                await integration.WriteIntegrationLogAsync(
                    LogCommand(
                        context,
                        IntegrationLogDirections.Inbound,
                        authenticated.ApiClientId,
                        StatusCodes.Status200OK,
                        PermissionResources.GeneralJournal,
                        PermissionActions.View,
                        null,
                        null,
                        null,
                        stopwatch.ElapsedMilliseconds),
                    cancellationToken);

                return Results.Json(
                    BuildGeneralJournalResponse(journal, lines, fields, policy),
                    JsonOptions);
            });

        group.MapPatch(
            "/transactions/general-journals/{id:guid}",
            async (
                Guid id,
                string? fields,
                UpdateJournalEntryHeaderApiRequest request,
                HttpContext context,
                ApplicationDbContext db,
                IIntegrationApiService integration,
                IGeneralJournalService journals,
                IntegrationApiTokenService tokens,
                IntegrationApiRateLimiter rateLimiter,
                IFieldAccessService fieldAccessService,
                CancellationToken cancellationToken) =>
            {
                var stopwatch = Stopwatch.StartNew();
                var authenticated = await AuthenticateRequestAsync(
                    context,
                    integration,
                    tokens,
                    rateLimiter,
                    cancellationToken);
                if (!authenticated.Succeeded)
                {
                    return Reject(context, authenticated);
                }

                if (!TryReadIfMatchVersion(
                        context.Request,
                        out var baseVersion,
                        out var ifMatchProblem))
                {
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            StatusCodes.Status428PreconditionRequired,
                            PermissionResources.GeneralJournal,
                            PermissionActions.Edit,
                            null,
                            "missing_if_match",
                            "If-Match wajib berisi ETag version untuk update.",
                            stopwatch.ElapsedMilliseconds),
                        cancellationToken);
                    return ifMatchProblem!;
                }

                var result = await journals.UpdateHeaderAsync(
                    new UpdateJournalEntryHeaderCommand(
                        id,
                        baseVersion,
                        request.BranchId,
                        request.DocumentDate,
                        request.PostingDate,
                        request.CurrencyId,
                        request.ReferenceNumber,
                        request.Description),
                    authenticated.Principal!,
                    cancellationToken);
                if (!result.Succeeded)
                {
                    var responseStatus = StatusFromJournalResult(result);
                    if (responseStatus == StatusCodes.Status409Conflict)
                    {
                        var currentVersion = await CurrentJournalVersionAsync(
                            db,
                            id,
                            cancellationToken);
                        if (currentVersion.HasValue)
                        {
                            SetEntityTagHeaders(context, currentVersion.Value);
                        }
                    }

                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            responseStatus,
                            PermissionResources.GeneralJournal,
                            PermissionActions.Edit,
                            null,
                            ErrorCodeFromJournalResult(result),
                            string.Join("; ", result.Errors ?? []),
                            stopwatch.ElapsedMilliseconds),
                        cancellationToken);
                    return Problem(
                        responseStatus,
                        ErrorCodeFromJournalResult(result),
                        string.Join("; ", result.Errors ?? []));
                }

                var journal = await db.JournalEntries.AsNoTracking()
                    .SingleAsync(x => x.Id == id, cancellationToken);
                var lines = await db.JournalEntryLines.AsNoTracking()
                    .Where(x => x.JournalEntryId == journal.Id)
                    .OrderBy(x => x.LineNumber)
                    .ToListAsync(cancellationToken);
                var policy = await fieldAccessService.GetPolicyAsync(
                    authenticated.Principal!,
                    PermissionResources.GeneralJournal,
                    contextEntityId: journal.Id.ToString(),
                    cancellationToken: cancellationToken);
                SetEntityTagHeaders(context, journal.Version);

                await integration.EnqueueOutboxMessageAsync(
                    new EnqueueIntegrationEventCommand(
                        "finance.general_journal.updated",
                        PermissionResources.GeneralJournal,
                        journal.Id.ToString(),
                        journal.Version,
                        JsonSerializer.Serialize(
                            new
                            {
                                journal.Id,
                                journal.Number,
                                journal.DocumentDate,
                                journal.PostingDate,
                                journal.Version
                            },
                            JsonOptions),
                        CorrelationHeaders(context),
                        CorrelationId(context)),
                    cancellationToken);
                await integration.WriteIntegrationLogAsync(
                    LogCommand(
                        context,
                        IntegrationLogDirections.Inbound,
                        authenticated.ApiClientId,
                        StatusCodes.Status200OK,
                        PermissionResources.GeneralJournal,
                        PermissionActions.Edit,
                        null,
                        null,
                        null,
                        stopwatch.ElapsedMilliseconds),
                    cancellationToken);

                return Results.Json(
                    BuildGeneralJournalResponse(journal, lines, fields, policy),
                    JsonOptions);
            });

        group.MapPost(
            "/transactions/general-journals",
            async (
                CreateJournalEntryApiRequest request,
                HttpContext context,
                IIntegrationApiService integration,
                IGeneralJournalService journals,
                IntegrationApiTokenService tokens,
                IntegrationApiRateLimiter rateLimiter,
                CancellationToken cancellationToken) =>
            {
                var stopwatch = Stopwatch.StartNew();
                var authenticated = await AuthenticateRequestAsync(
                    context,
                    integration,
                    tokens,
                    rateLimiter,
                    cancellationToken);
                if (!authenticated.Succeeded)
                {
                    return Reject(context, authenticated);
                }

                var idempotencyKey = context.Request.Headers["Idempotency-Key"]
                    .ToString()
                    .Trim();
                if (string.IsNullOrWhiteSpace(idempotencyKey))
                {
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            StatusCodes.Status400BadRequest,
                            PermissionResources.GeneralJournal,
                            PermissionActions.Create,
                            null,
                            "missing_idempotency_key",
                            "Idempotency-Key wajib untuk create transaction.",
                            stopwatch.ElapsedMilliseconds),
                        cancellationToken);
                    return Problem(
                        StatusCodes.Status400BadRequest,
                        "missing_idempotency_key",
                        "Idempotency-Key wajib untuk create transaction.");
                }

                var requestBodyJson = JsonSerializer.Serialize(request, JsonOptions);
                var requestHash = Sha256(requestBodyJson);
                var reservation = await integration.ReserveIdempotencyKeyAsync(
                    new IdempotencyReservationCommand(
                        IntegrationOwnerTypes.ApiClient,
                        authenticated.ApiClientId!.Value.ToString(),
                        idempotencyKey,
                        context.Request.Method,
                        context.Request.Path,
                        requestHash),
                    cancellationToken);
                if (!reservation.Succeeded)
                {
                    var statusCode = reservation.ErrorCode == "idempotency_conflict"
                        ? StatusCodes.Status409Conflict
                        : StatusCodes.Status409Conflict;
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            statusCode,
                            PermissionResources.GeneralJournal,
                            PermissionActions.Create,
                            requestHash,
                            reservation.ErrorCode,
                            reservation.ErrorMessage,
                            stopwatch.ElapsedMilliseconds),
                        cancellationToken);
                    return Problem(
                        statusCode,
                        reservation.ErrorCode ?? "idempotency_error",
                        reservation.ErrorMessage ?? "Idempotency-Key tidak valid.");
                }
                if (reservation.IsReplay)
                {
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            reservation.ResponseStatusCode ?? StatusCodes.Status200OK,
                            PermissionResources.GeneralJournal,
                            PermissionActions.Create,
                            requestHash,
                            null,
                            null,
                            stopwatch.ElapsedMilliseconds),
                        cancellationToken);
                    return Results.Content(
                        reservation.ResponseBodyJson ?? "{}",
                        "application/json",
                        Encoding.UTF8,
                        reservation.ResponseStatusCode ?? StatusCodes.Status200OK);
                }

                var result = await journals.CreateAsync(
                    new CreateJournalEntryCommand(
                        request.BranchId,
                        request.DocumentDate,
                        request.PostingDate,
                        request.CurrencyId,
                        request.ReferenceNumber,
                        request.Description,
                        idempotencyKey),
                    authenticated.Principal!,
                    cancellationToken);
                var responseStatus = result.Succeeded
                    ? StatusCodes.Status201Created
                    : IsAccessFailure(result.Errors)
                        ? StatusCodes.Status403Forbidden
                        : StatusCodes.Status422UnprocessableEntity;
                var responseJson = JsonSerializer.Serialize(
                    new
                    {
                        succeeded = result.Succeeded,
                        id = result.Id,
                        number = result.Number,
                        errors = result.Errors ?? []
                    },
                    JsonOptions);
                await integration.CompleteIdempotencyKeyAsync(
                    new CompleteIdempotencyCommand(
                        reservation.Id!.Value,
                        responseStatus,
                        responseJson,
                        result.Succeeded,
                        PermissionResources.GeneralJournal,
                        result.Id?.ToString()),
                    cancellationToken);

                if (result.Succeeded)
                {
                    await integration.EnqueueOutboxMessageAsync(
                        new EnqueueIntegrationEventCommand(
                            "finance.general_journal.created",
                            PermissionResources.GeneralJournal,
                            result.Id!.Value.ToString(),
                            1,
                            JsonSerializer.Serialize(
                                new
                                {
                                    result.Id,
                                    result.Number,
                                    request.DocumentDate,
                                    request.PostingDate
                                },
                                JsonOptions),
                            CorrelationHeaders(context),
                            CorrelationId(context)),
                        cancellationToken);
                }

                await integration.WriteIntegrationLogAsync(
                    LogCommand(
                        context,
                        IntegrationLogDirections.Inbound,
                        authenticated.ApiClientId,
                        responseStatus,
                        PermissionResources.GeneralJournal,
                        PermissionActions.Create,
                        requestHash,
                        result.Succeeded ? null : "command_failed",
                        result.Succeeded
                            ? null
                            : string.Join("; ", result.Errors ?? []),
                        stopwatch.ElapsedMilliseconds),
                    cancellationToken);

                return Results.Content(
                    responseJson,
                    "application/json",
                    Encoding.UTF8,
                    responseStatus);
            });

        group.MapPost(
            "/transactions/{documentType}",
            async (
                string documentType,
                string? fields,
                IntegrationTransactionCreateApiRequest request,
                HttpContext context,
                IIntegrationApiService integration,
                IIntegrationTransactionCreateService creator,
                IntegrationApiTokenService tokens,
                IntegrationApiRateLimiter rateLimiter,
                CancellationToken cancellationToken) =>
            {
                var stopwatch = Stopwatch.StartNew();
                var authenticated = await AuthenticateRequestAsync(
                    context,
                    integration,
                    tokens,
                    rateLimiter,
                    cancellationToken);
                if (!authenticated.Succeeded)
                {
                    return Reject(context, authenticated);
                }

                var idempotencyKey = context.Request.Headers["Idempotency-Key"]
                    .ToString()
                    .Trim();
                if (string.IsNullOrWhiteSpace(idempotencyKey))
                {
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            StatusCodes.Status400BadRequest,
                            null,
                            PermissionActions.Create,
                            null,
                            "missing_idempotency_key",
                            "Idempotency-Key wajib untuk create transaction.",
                            stopwatch.ElapsedMilliseconds),
                        cancellationToken);
                    return Problem(
                        StatusCodes.Status400BadRequest,
                        "missing_idempotency_key",
                        "Idempotency-Key wajib untuk create transaction.");
                }

                var requestBodyJson = JsonSerializer.Serialize(request, JsonOptions);
                var requestHash = Sha256(requestBodyJson);
                var reservation = await integration.ReserveIdempotencyKeyAsync(
                    new IdempotencyReservationCommand(
                        IntegrationOwnerTypes.ApiClient,
                        authenticated.ApiClientId!.Value.ToString(),
                        idempotencyKey,
                        context.Request.Method,
                        context.Request.Path,
                        requestHash),
                    cancellationToken);
                if (!reservation.Succeeded)
                {
                    var statusCode = StatusCodes.Status409Conflict;
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            statusCode,
                            null,
                            PermissionActions.Create,
                            requestHash,
                            reservation.ErrorCode,
                            reservation.ErrorMessage,
                            stopwatch.ElapsedMilliseconds),
                        cancellationToken);
                    return Problem(
                        statusCode,
                        reservation.ErrorCode ?? "idempotency_error",
                        reservation.ErrorMessage ?? "Idempotency-Key tidak valid.");
                }
                if (reservation.IsReplay)
                {
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            reservation.ResponseStatusCode ?? StatusCodes.Status200OK,
                            null,
                            PermissionActions.Create,
                            requestHash,
                            null,
                            null,
                            stopwatch.ElapsedMilliseconds),
                        cancellationToken);
                    return Results.Content(
                        reservation.ResponseBodyJson ?? "{}",
                        "application/json",
                        Encoding.UTF8,
                        reservation.ResponseStatusCode ?? StatusCodes.Status200OK);
                }

                var result = await creator.CreateAsync(
                    new IntegrationTransactionCreateCommand(
                        documentType,
                        idempotencyKey,
                        fields,
                        request.Direction,
                        request.BranchId,
                        request.BusinessPartnerId,
                        request.CurrencyId,
                        request.PaymentMethodId,
                        request.CashBankAccountId,
                        request.PartnerBankAccountId,
                        request.TransactionDate,
                        request.ValueDate,
                        request.Amount,
                        request.ExchangeRateSnapshot,
                        request.ReferenceNumber,
                        request.Note,
                        request.DepartmentId,
                        request.WarehouseId,
                        request.RequesterUserId,
                        request.RequestDate,
                        request.RequiredDate,
                        request.SourceType,
                        request.SourceReference,
                        request.OpportunityId,
                        request.SalesPriceListId,
                        request.PaymentTermId,
                        request.QuotationDate,
                        request.ValidUntil,
                        request.ExchangeRate,
                        request.Notes,
                        request.TermsAndConditions,
                        request.QuotationId,
                        request.OrderDate,
                        request.Quantities,
                        request.InvoiceDate,
                        request.DueDate,
                        request.FreightAmount,
                        request.PurchaseRequestId,
                        request.SupplierId,
                        request.PurchaseOrderId,
                        request.PurchaseOrderDate,
                        request.ReceiptType,
                        request.ReceiptDate,
                        request.SupplierInvoiceNumber,
                        request.UnitPrices,
                        request.UnitCosts,
                        request.DiscountAmounts,
                        request.TaxAmounts,
                        request.AcceptedQuantities,
                        request.RejectedQuantities,
                        request.PurchaseReceiptLineIds),
                    authenticated.Principal!,
                    cancellationToken);
                if (result.Version.HasValue)
                {
                    SetEntityTagHeaders(context, result.Version.Value);
                }

                object responseBody = result.Succeeded
                    ? result.Payload!
                    : new
                    {
                        error = result.ErrorCode,
                        detail = result.ErrorMessage
                    };
                var responseJson = JsonSerializer.Serialize(responseBody, JsonOptions);
                await integration.CompleteIdempotencyKeyAsync(
                    new CompleteIdempotencyCommand(
                        reservation.Id!.Value,
                        result.StatusCode,
                        responseJson,
                        result.Succeeded,
                        result.Resource,
                        result.Id?.ToString()),
                    cancellationToken);

                if (result.Succeeded)
                {
                    await integration.EnqueueOutboxMessageAsync(
                        new EnqueueIntegrationEventCommand(
                            "integration.transaction.created",
                            result.Resource!,
                            result.Id!.Value.ToString(),
                            result.Version ?? 1,
                            JsonSerializer.Serialize(result.Payload, JsonOptions),
                            CorrelationHeaders(context),
                            CorrelationId(context)),
                        cancellationToken);
                }

                await integration.WriteIntegrationLogAsync(
                    LogCommand(
                        context,
                        IntegrationLogDirections.Inbound,
                        authenticated.ApiClientId,
                        result.StatusCode,
                        result.Resource,
                        PermissionActions.Create,
                        requestHash,
                        result.ErrorCode,
                        result.ErrorMessage,
                        stopwatch.ElapsedMilliseconds),
                    cancellationToken);

                return Results.Content(
                    responseJson,
                    "application/json",
                    Encoding.UTF8,
                    result.StatusCode);
            });

        group.MapGet(
            "/transactions/{documentType}",
            async (
                string documentType,
                int? page,
                int? pageSize,
                string? fields,
                HttpContext context,
                IIntegrationApiService integration,
                IIntegrationTransactionReadService transactionReader,
                IntegrationApiTokenService tokens,
                IntegrationApiRateLimiter rateLimiter,
                CancellationToken cancellationToken) =>
            {
                var stopwatch = Stopwatch.StartNew();
                var authenticated = await AuthenticateRequestAsync(
                    context,
                    integration,
                    tokens,
                    rateLimiter,
                    cancellationToken);
                if (!authenticated.Succeeded)
                {
                    return Reject(context, authenticated);
                }

                var result = await transactionReader.ListAsync(
                    documentType,
                    page,
                    pageSize,
                    fields,
                    authenticated.Principal!,
                    cancellationToken);
                if (result.Succeeded)
                {
                    SetPaginationHeaders(
                        context,
                        result.Page,
                        result.PageSize,
                        result.TotalCount);
                }

                await integration.WriteIntegrationLogAsync(
                    LogCommand(
                        context,
                        IntegrationLogDirections.Inbound,
                        authenticated.ApiClientId,
                        result.StatusCode,
                        result.Resource,
                        PermissionActions.View,
                        null,
                        result.ErrorCode,
                        result.ErrorMessage,
                        stopwatch.ElapsedMilliseconds),
                    cancellationToken);

                if (!result.Succeeded)
                {
                    return Problem(
                        result.StatusCode,
                        result.ErrorCode ?? "transaction_list_failed",
                        result.ErrorMessage ?? "Gagal membaca daftar transaksi.");
                }

                return Results.Json(
                    new
                    {
                        result.Page,
                        result.PageSize,
                        result.TotalCount,
                        result.Items
                    },
                    JsonOptions,
                    statusCode: result.StatusCode);
            });

        group.MapGet(
            "/transactions/{documentType}/{id:guid}",
            async (
                string documentType,
                Guid id,
                string? fields,
                HttpContext context,
                IIntegrationApiService integration,
                IIntegrationTransactionReadService transactionReader,
                IntegrationApiTokenService tokens,
                IntegrationApiRateLimiter rateLimiter,
                CancellationToken cancellationToken) =>
            {
                var stopwatch = Stopwatch.StartNew();
                var authenticated = await AuthenticateRequestAsync(
                    context,
                    integration,
                    tokens,
                    rateLimiter,
                    cancellationToken);
                if (!authenticated.Succeeded)
                {
                    return Reject(context, authenticated);
                }

                var result = await transactionReader.GetAsync(
                    documentType,
                    id,
                    fields,
                    authenticated.Principal!,
                    cancellationToken);
                if (result.Version.HasValue)
                {
                    SetEntityTagHeaders(context, result.Version.Value);
                }

                await integration.WriteIntegrationLogAsync(
                    LogCommand(
                        context,
                        IntegrationLogDirections.Inbound,
                        authenticated.ApiClientId,
                        result.StatusCode,
                        result.Resource,
                        PermissionActions.View,
                        null,
                        result.ErrorCode,
                        result.ErrorMessage,
                        stopwatch.ElapsedMilliseconds),
                    cancellationToken);

                if (!result.Succeeded)
                {
                    return Problem(
                        result.StatusCode,
                        result.ErrorCode ?? "transaction_read_failed",
                        result.ErrorMessage ?? "Gagal membaca transaksi.");
                }

                return Results.Json(
                    result.Payload,
                    JsonOptions,
                    statusCode: result.StatusCode);
            });

        group.MapPatch(
            "/transactions/{documentType}/{id:guid}",
            async (
                string documentType,
                Guid id,
                string? fields,
                IntegrationTransactionUpdateApiRequest request,
                HttpContext context,
                IIntegrationApiService integration,
                IIntegrationTransactionUpdateService updater,
                IntegrationApiTokenService tokens,
                IntegrationApiRateLimiter rateLimiter,
                CancellationToken cancellationToken) =>
            {
                var stopwatch = Stopwatch.StartNew();
                var authenticated = await AuthenticateRequestAsync(
                    context,
                    integration,
                    tokens,
                    rateLimiter,
                    cancellationToken);
                if (!authenticated.Succeeded)
                {
                    return Reject(context, authenticated);
                }

                if (!TryReadIfMatchVersion(
                        context.Request,
                        out var baseVersion,
                        out var ifMatchProblem))
                {
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            StatusCodes.Status428PreconditionRequired,
                            null,
                            PermissionActions.Edit,
                            null,
                            "missing_if_match",
                            "If-Match wajib berisi ETag version untuk update transaksi.",
                            stopwatch.ElapsedMilliseconds),
                        cancellationToken);
                    return ifMatchProblem!;
                }

                var result = await updater.UpdateAsync(
                    new IntegrationTransactionUpdateCommand(
                        documentType,
                        id,
                        baseVersion,
                        fields,
                        request.Direction,
                        request.BranchId,
                        request.BusinessPartnerId,
                        request.CurrencyId,
                        request.PaymentMethodId,
                        request.CashBankAccountId,
                        request.PartnerBankAccountId,
                        request.TransactionDate,
                        request.ValueDate,
                        request.Amount,
                        request.ExchangeRateSnapshot,
                        request.ReferenceNumber,
                        request.Note,
                        request.DepartmentId,
                        request.WarehouseId,
                        request.RequesterUserId,
                        request.RequestDate,
                        request.RequiredDate,
                        request.SourceType,
                        request.SourceReference,
                        request.InvoiceDate,
                        request.DueDate,
                        request.FreightAmount,
                        request.SupplierId,
                        request.PaymentTermId,
                        request.PurchaseOrderDate,
                        request.SupplierInvoiceNumber,
                        request.OpportunityId,
                        request.SalesPriceListId,
                        request.QuotationDate,
                        request.ValidUntil,
                        request.ExchangeRate,
                        request.Notes,
                        request.TermsAndConditions,
                        request.QuotationId,
                        request.OrderDate),
                    authenticated.Principal!,
                    cancellationToken);
                if (result.Version.HasValue)
                {
                    SetEntityTagHeaders(context, result.Version.Value);
                }

                if (result.Succeeded)
                {
                    await integration.EnqueueOutboxMessageAsync(
                        new EnqueueIntegrationEventCommand(
                            "integration.transaction.updated",
                            result.Resource!,
                            result.Id!.Value.ToString(),
                            result.Version ?? baseVersion,
                            JsonSerializer.Serialize(result.Payload, JsonOptions),
                            CorrelationHeaders(context),
                            CorrelationId(context)),
                        cancellationToken);
                }

                await integration.WriteIntegrationLogAsync(
                    LogCommand(
                        context,
                        IntegrationLogDirections.Inbound,
                        authenticated.ApiClientId,
                        result.StatusCode,
                        result.Resource,
                        PermissionActions.Edit,
                        null,
                        result.ErrorCode,
                        result.ErrorMessage,
                        stopwatch.ElapsedMilliseconds),
                    cancellationToken);

                if (!result.Succeeded)
                {
                    return Problem(
                        result.StatusCode,
                        result.ErrorCode ?? "transaction_update_failed",
                        result.ErrorMessage ?? "Update transaksi gagal.");
                }

                return Results.Json(
                    result.Payload,
                    JsonOptions,
                    statusCode: result.StatusCode);
            });

        group.MapPost(
            "/transactions/{documentType}/{id:guid}/actions/{action}",
            async (
                string documentType,
                Guid id,
                string action,
                string? fields,
                IntegrationTransactionActionApiRequest? request,
                HttpContext context,
                IIntegrationApiService integration,
                IIntegrationTransactionActionService actions,
                IntegrationApiTokenService tokens,
                IntegrationApiRateLimiter rateLimiter,
                CancellationToken cancellationToken) =>
            {
                var stopwatch = Stopwatch.StartNew();
                var authenticated = await AuthenticateRequestAsync(
                    context,
                    integration,
                    tokens,
                    rateLimiter,
                    cancellationToken);
                if (!authenticated.Succeeded)
                {
                    return Reject(context, authenticated);
                }

                var permissionAction = PermissionActionFromIntegrationAction(action);
                if (!TryReadIfMatchVersion(
                        context.Request,
                        out var baseVersion,
                        out var ifMatchProblem))
                {
                    await integration.WriteIntegrationLogAsync(
                        LogCommand(
                            context,
                            IntegrationLogDirections.Inbound,
                            authenticated.ApiClientId,
                            StatusCodes.Status428PreconditionRequired,
                            null,
                            permissionAction,
                            null,
                            "missing_if_match",
                            "If-Match wajib berisi ETag version untuk action transaksi.",
                            stopwatch.ElapsedMilliseconds),
                        cancellationToken);
                    return ifMatchProblem!;
                }

                var result = await actions.ExecuteAsync(
                    new IntegrationTransactionActionCommand(
                        documentType,
                        id,
                        action,
                        baseVersion,
                        request?.Reason,
                        request?.ReversalDate,
                        request?.AcceptedQuantities,
                        fields),
                    authenticated.Principal!,
                    cancellationToken);
                if (result.Version.HasValue)
                {
                    SetEntityTagHeaders(context, result.Version.Value);
                }

                if (result.Succeeded)
                {
                    await integration.EnqueueOutboxMessageAsync(
                        new EnqueueIntegrationEventCommand(
                            $"integration.transaction.{result.Action}",
                            result.Resource!,
                            result.Id!.Value.ToString(),
                            result.Version ?? baseVersion,
                            JsonSerializer.Serialize(result.Payload, JsonOptions),
                            CorrelationHeaders(context),
                            CorrelationId(context)),
                        cancellationToken);
                }

                await integration.WriteIntegrationLogAsync(
                    LogCommand(
                        context,
                        IntegrationLogDirections.Inbound,
                        authenticated.ApiClientId,
                        result.StatusCode,
                        result.Resource,
                        permissionAction,
                        null,
                        result.ErrorCode,
                        result.ErrorMessage,
                        stopwatch.ElapsedMilliseconds),
                    cancellationToken);

                if (!result.Succeeded)
                {
                    return Problem(
                        result.StatusCode,
                        result.ErrorCode ?? "transaction_action_failed",
                        result.ErrorMessage ?? "Action transaksi gagal.");
                }

                return Results.Json(
                    result.Payload,
                    JsonOptions,
                    statusCode: result.StatusCode);
            });

        return endpoints;
    }

    private static Dictionary<string, object?> BuildGeneralJournalResponse(
        JournalEntry journal,
        IReadOnlyList<JournalEntryLine> lines,
        string? fields,
        FieldAccessPolicy policy)
    {
        var requested = ParseFields(fields);
        var response = new Dictionary<string, object?>(StringComparer.Ordinal);

        AddJournalField(
            response,
            "resource",
            "resource",
            PermissionResources.GeneralJournal,
            policy,
            requested,
            technical: true);
        AddJournalField(response, "id", "id", journal.Id, policy, requested, technical: true);
        AddJournalField(response, "etag", "etag", EntityTag(journal.Version), policy, requested, technical: true);
        AddJournalField(response, "version", "version", journal.Version, policy, requested, technical: true);
        AddJournalField(response, "number", "number", journal.Number, policy, requested);
        AddJournalField(response, "branchId", "branchId", journal.BranchId, policy, requested);
        AddJournalField(response, "fiscalPeriodId", "fiscalPeriodId", journal.FiscalPeriodId, policy, requested);
        AddJournalField(response, "currencyId", "currencyId", journal.CurrencyId, policy, requested);
        AddJournalField(response, "documentDate", "documentDate", journal.DocumentDate, policy, requested);
        AddJournalField(response, "postingDate", "postingDate", journal.PostingDate, policy, requested);
        AddJournalField(response, "sourceType", "sourceType", journal.SourceType, policy, requested);
        AddJournalField(response, "sourceId", "sourceId", journal.SourceId, policy, requested);
        AddJournalField(response, "sourceNumber", "sourceNumber", journal.SourceNumber, policy, requested);
        AddJournalField(response, "referenceNumber", "referenceNumber", journal.ReferenceNumber, policy, requested);
        AddJournalField(response, "description", "description", journal.Description, policy, requested);
        AddJournalField(response, "status", "status", journal.Status, policy, requested);
        AddJournalField(response, "totalDebit", "totalDebit", journal.TotalDebit, policy, requested);
        AddJournalField(response, "totalCredit", "totalCredit", journal.TotalCredit, policy, requested);
        AddJournalField(
            response,
            "reversalOfJournalEntryId",
            "reversalOfJournalEntryId",
            journal.ReversalOfJournalEntryId,
            policy,
            requested);
        AddJournalField(
            response,
            "reversalJournalEntryId",
            "reversalJournalEntryId",
            journal.ReversalJournalEntryId,
            policy,
            requested);
        AddJournalField(response, "submittedAt", "submittedAt", journal.SubmittedAt, policy, requested);
        AddJournalField(response, "approvedAt", "approvedAt", journal.ApprovedAt, policy, requested);
        AddJournalField(response, "postedAt", "postedAt", journal.PostedAt, policy, requested);
        AddJournalField(response, "cancelledAt", "cancelledAt", journal.CancelledAt, policy, requested);
        AddJournalField(response, "reversedAt", "reversedAt", journal.ReversedAt, policy, requested);

        if (ShouldIncludeLines(requested))
        {
            var lineRows = lines
                .Select(line => BuildGeneralJournalLineResponse(line, policy, requested))
                .Where(line => line.Count > 0)
                .ToList();
            response["lines"] = lineRows;
        }

        return response;
    }

    private static Dictionary<string, object?> BuildGeneralJournalLineResponse(
        JournalEntryLine line,
        FieldAccessPolicy policy,
        ISet<string>? requested)
    {
        var response = new Dictionary<string, object?>(StringComparer.Ordinal);
        AddLineField(response, "id", "line.id", line.Id, policy, requested, technical: true);
        AddLineField(response, "lineNumber", "line.lineNumber", line.LineNumber, policy, requested);
        AddLineField(response, "financeAccountId", "line.financeAccountId", line.FinanceAccountId, policy, requested);
        AddLineField(response, "departmentId", "line.departmentId", line.DepartmentId, policy, requested);
        AddLineField(response, "businessPartnerId", "line.businessPartnerId", line.BusinessPartnerId, policy, requested);
        AddLineField(response, "productId", "line.productId", line.ProductId, policy, requested);
        AddLineField(response, "currencyId", "line.currencyId", line.CurrencyId, policy, requested);
        AddLineField(response, "debitAmount", "line.debitAmount", line.DebitAmount, policy, requested);
        AddLineField(response, "creditAmount", "line.creditAmount", line.CreditAmount, policy, requested);
        AddLineField(
            response,
            "exchangeRateSnapshot",
            "line.exchangeRateSnapshot",
            line.ExchangeRateSnapshot,
            policy,
            requested);
        AddLineField(response, "baseDebitAmount", "line.baseDebitAmount", line.BaseDebitAmount, policy, requested);
        AddLineField(response, "baseCreditAmount", "line.baseCreditAmount", line.BaseCreditAmount, policy, requested);
        AddLineField(response, "description", "line.description", line.Description, policy, requested);
        return response;
    }

    private static void AddJournalField(
        IDictionary<string, object?> response,
        string responseKey,
        string fieldKey,
        object? value,
        FieldAccessPolicy policy,
        ISet<string>? requested,
        bool technical = false)
    {
        if (!ShouldIncludeField(responseKey, fieldKey, policy, requested, technical))
        {
            return;
        }

        response[responseKey] = ProtectValue(fieldKey, value, policy, technical);
    }

    private static void AddLineField(
        IDictionary<string, object?> response,
        string responseKey,
        string fieldKey,
        object? value,
        FieldAccessPolicy policy,
        ISet<string>? requested,
        bool technical = false)
    {
        if (!ShouldIncludeLineField(responseKey, fieldKey, policy, requested, technical))
        {
            return;
        }

        response[responseKey] = ProtectValue(fieldKey, value, policy, technical);
    }

    private static bool ShouldIncludeField(
        string responseKey,
        string fieldKey,
        FieldAccessPolicy policy,
        ISet<string>? requested,
        bool technical)
    {
        if (requested is not null &&
            !requested.Contains(responseKey) &&
            !requested.Contains(fieldKey))
        {
            return false;
        }

        return technical ||
               policy.Rules.Count == 0 ||
               policy.IsFormVisible(fieldKey) ||
               policy.IsTableVisible(fieldKey);
    }

    private static bool ShouldIncludeLineField(
        string responseKey,
        string fieldKey,
        FieldAccessPolicy policy,
        ISet<string>? requested,
        bool technical)
    {
        if (requested is not null &&
            !requested.Contains("lines") &&
            !requested.Contains(responseKey) &&
            !requested.Contains(fieldKey))
        {
            return false;
        }

        return technical ||
               policy.Rules.Count == 0 ||
               policy.IsFormVisible(fieldKey) ||
               policy.IsTableVisible(fieldKey);
    }

    private static bool ShouldIncludeLines(ISet<string>? requested) =>
        requested is null ||
        requested.Contains("lines") ||
        requested.Any(x => x.StartsWith("line.", StringComparison.OrdinalIgnoreCase));

    private static object? ProtectValue(
        string fieldKey,
        object? value,
        FieldAccessPolicy policy,
        bool technical)
    {
        if (technical ||
            value is not string text ||
            policy.Rules.Count == 0 ||
            !policy.Rules.TryGetValue(fieldKey, out var rule) ||
            !rule.IsSensitive ||
            rule.CanViewUnmasked)
        {
            return value;
        }

        return FieldMasker.Mask(fieldKey, text);
    }

    private static ISet<string>? ParseFields(string? fields)
    {
        if (string.IsNullOrWhiteSpace(fields))
        {
            return null;
        }

        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in fields.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var field = part.Trim();
            if (field.Length == 0)
            {
                continue;
            }
            if (field.Equals("line", StringComparison.OrdinalIgnoreCase))
            {
                result.Add("lines");
                continue;
            }
            if (field.StartsWith("lines.", StringComparison.OrdinalIgnoreCase))
            {
                field = "line." + field["lines.".Length..];
            }
            result.Add(field);
        }

        return result.Count == 0 ? null : result;
    }

    private static bool TryReadIfMatchVersion(
        HttpRequest request,
        out long version,
        out IResult? problem)
    {
        version = 0;
        problem = null;
        var raw = request.Headers.IfMatch.ToString().Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            problem = Problem(
                StatusCodes.Status428PreconditionRequired,
                "missing_if_match",
                "If-Match wajib berisi ETag version, contoh W/\"3\".");
            return false;
        }

        foreach (var candidate in raw.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var token = candidate.Trim();
            if (token.StartsWith("W/", StringComparison.OrdinalIgnoreCase))
            {
                token = token[2..].Trim();
            }
            token = token.Trim('"');
            if (long.TryParse(
                    token,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out version) &&
                version > 0)
            {
                return true;
            }
        }

        problem = Problem(
            StatusCodes.Status400BadRequest,
            "invalid_if_match",
            "If-Match harus berisi ETag numeric dari response GET.");
        return false;
    }

    private static string EntityTag(long version) =>
        $"W/\"{version.ToString(CultureInfo.InvariantCulture)}\"";

    private static void SetEntityTagHeaders(HttpContext context, long version)
    {
        context.Response.Headers.ETag = EntityTag(version);
        context.Response.Headers["X-Resource-Version"] =
            version.ToString(CultureInfo.InvariantCulture);
    }

    private static void SetPaginationHeaders(
        HttpContext context,
        int page,
        int pageSize,
        int totalCount)
    {
        context.Response.Headers["X-Page"] =
            page.ToString(CultureInfo.InvariantCulture);
        context.Response.Headers["X-Page-Size"] =
            pageSize.ToString(CultureInfo.InvariantCulture);
        context.Response.Headers["X-Total-Count"] =
            totalCount.ToString(CultureInfo.InvariantCulture);
    }

    private static string PermissionActionFromIntegrationAction(string action) =>
        action.Trim().ToLowerInvariant() switch
        {
            "submit" or "submit-approval" or "submit_for_approval" or
                "submit-for-approval" => PermissionActions.Submit,
            "approve" => PermissionActions.Approve,
            "reject" => PermissionActions.Reject,
            "cancel" => PermissionActions.Cancel,
            "post" => PermissionActions.Post,
            "reverse" => PermissionActions.Reverse,
            _ => PermissionActions.Edit
        };

    private static async Task<long?> CurrentJournalVersionAsync(
        ApplicationDbContext db,
        Guid id,
        CancellationToken cancellationToken) =>
        await db.JournalEntries.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => (long?)x.Version)
            .SingleOrDefaultAsync(cancellationToken);

    private static int StatusFromJournalResult(JournalEntryResult result) =>
        ErrorCodeFromJournalResult(result) switch
        {
            "permission_denied" => StatusCodes.Status403Forbidden,
            "not_found" => StatusCodes.Status404NotFound,
            "stale_update" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status422UnprocessableEntity
        };

    private static string ErrorCodeFromJournalResult(JournalEntryResult result)
    {
        var joined = string.Join("; ", result.Errors ?? []);
        if (IsAccessFailure(result.Errors))
        {
            return "permission_denied";
        }
        if (joined.Contains("tidak ditemukan", StringComparison.OrdinalIgnoreCase))
        {
            return "not_found";
        }
        if (joined.Contains("sudah berubah", StringComparison.OrdinalIgnoreCase) ||
            joined.Contains("Version saat ini", StringComparison.OrdinalIgnoreCase))
        {
            return "stale_update";
        }
        return "business_rule_failed";
    }

    private static async Task<OAuthTokenRequest?> ReadTokenRequestAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (request.HasFormContentType)
        {
            var form = await request.ReadFormAsync(cancellationToken);
            return new OAuthTokenRequest(
                form["grant_type"].ToString(),
                form["client_id"].ToString(),
                form["client_secret"].ToString());
        }

        try
        {
            return await JsonSerializer.DeserializeAsync<OAuthTokenRequest>(
                request.Body,
                JsonOptions,
                cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<AuthenticateApiClientResult> AuthenticateRequestAsync(
        HttpContext context,
        IIntegrationApiService integration,
        IntegrationApiTokenService tokens,
        IntegrationApiRateLimiter rateLimiter,
        CancellationToken cancellationToken)
    {
        AuthenticateApiClientResult result;
        var authorization = context.Request.Headers.Authorization.ToString();
        if (authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) &&
            tokens.TryRead(authorization["Bearer ".Length..].Trim(), out var apiClientId))
        {
            result = await integration.CreatePrincipalAsync(
                apiClientId,
                cancellationToken);
            return result.Succeeded
                ? ApplyRuntimeLimits(context, result, rateLimiter)
                : result;
        }

        var clientId = context.Request.Headers["X-Api-Client-Id"].ToString();
        var apiKey = context.Request.Headers["X-Api-Key"].ToString();
        if (!string.IsNullOrWhiteSpace(clientId) &&
            !string.IsNullOrWhiteSpace(apiKey))
        {
            result = await integration.AuthenticateAsync(
                clientId,
                apiKey,
                cancellationToken);
            return result.Succeeded
                ? ApplyRuntimeLimits(context, result, rateLimiter)
                : result;
        }

        return AuthenticateApiClientResult.Failure(
            "missing_credentials",
            "Gunakan Authorization: Bearer token atau header X-Api-Client-Id/X-Api-Key.");
    }

    private static AuthenticateApiClientResult ApplyRuntimeLimits(
        HttpContext context,
        AuthenticateApiClientResult authenticated,
        IntegrationApiRateLimiter rateLimiter)
    {
        var maxBodyBytes = Math.Max(1_024, authenticated.MaxRequestBodyBytes);
        if (context.Request.ContentLength.HasValue &&
            context.Request.ContentLength.Value > maxBodyBytes)
        {
            return AuthenticateApiClientResult.Failure(
                "request_body_too_large",
                $"Request body melebihi batas API Client {maxBodyBytes} bytes.");
        }

        var rate = rateLimiter.Check(
            authenticated.ApiClientId!.Value,
            authenticated.RateLimitPerMinute);
        context.Response.Headers["X-RateLimit-Limit"] =
            rate.Limit.ToString(CultureInfo.InvariantCulture);
        context.Response.Headers["X-RateLimit-Remaining"] =
            rate.Remaining.ToString(CultureInfo.InvariantCulture);
        context.Response.Headers["X-RateLimit-Reset"] =
            rate.ResetAtUtc.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        if (!rate.Allowed)
        {
            return AuthenticateApiClientResult.Failure(
                "rate_limit_exceeded",
                "Rate limit API Client terlampaui.",
                rate.RetryAfterSeconds);
        }

        return authenticated;
    }

    private static IResult Reject(
        HttpContext context,
        AuthenticateApiClientResult result)
    {
        var statusCode = StatusFromFailure(result);
        if (statusCode == StatusCodes.Status429TooManyRequests &&
            result.RetryAfterSeconds.HasValue)
        {
            context.Response.Headers.RetryAfter =
                result.RetryAfterSeconds.Value.ToString(CultureInfo.InvariantCulture);
        }

        return Problem(
            statusCode,
            result.ErrorCode ?? "unauthorized",
            result.ErrorMessage ?? "Unauthorized.");
    }

    private static int StatusFromFailure(AuthenticateApiClientResult result) =>
        result.ErrorCode switch
        {
            "rate_limit_exceeded" => StatusCodes.Status429TooManyRequests,
            "request_body_too_large" => StatusCodes.Status413PayloadTooLarge,
            _ => StatusCodes.Status401Unauthorized
        };

    private static IResult Problem(int statusCode, string code, string detail) =>
        Results.Json(
            new
            {
                error = code,
                detail
            },
            statusCode: statusCode);

    private static WriteIntegrationLogCommand LogCommand(
        HttpContext context,
        string direction,
        Guid? apiClientId,
        int? statusCode,
        string? resource,
        string? action,
        string? requestHash,
        string? errorCode,
        string? errorMessage,
        long durationMs) =>
        new(
            direction,
            apiClientId,
            null,
            context.Request.Method,
            context.Request.Path,
            CorrelationId(context),
            context.Request.Headers["Idempotency-Key"].ToString(),
            resource,
            action,
            requestHash,
            MaskedHeaders(context.Request),
            "{}",
            statusCode,
            durationMs,
            errorCode,
            errorMessage);

    private static string CorrelationId(HttpContext context)
    {
        var header = context.Request.Headers["X-Correlation-ID"]
            .ToString()
            .Trim();
        return string.IsNullOrWhiteSpace(header)
            ? context.TraceIdentifier
            : header;
    }

    private static string CorrelationHeaders(HttpContext context) =>
        JsonSerializer.Serialize(
            new Dictionary<string, string>
            {
                ["correlationId"] = CorrelationId(context)
            },
            JsonOptions);

    private static string MaskedHeaders(HttpRequest request)
    {
        var headers = request.Headers
            .Where(x => !x.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase) &&
                        !x.Key.Equals("X-Api-Key", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(
                x => x.Key,
                x => x.Value.ToString(),
                StringComparer.OrdinalIgnoreCase);
        return JsonSerializer.Serialize(headers, JsonOptions);
    }

    private static bool IsAccessFailure(IReadOnlyList<string>? errors) =>
        errors?.Any(x =>
            x.Contains("akses", StringComparison.OrdinalIgnoreCase) ||
            x.Contains("permission", StringComparison.OrdinalIgnoreCase)) == true;

    private static string Sha256(string value) =>
        Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(value)))
            .ToLowerInvariant();

    private static object OpenApiDocument() => new
    {
        openapi = "3.0.3",
        info = new
        {
            title = "SOP ERP Integration API",
            version = "v1"
        },
        servers = new[]
        {
            new { url = "/api/v1" }
        },
        components = new
        {
            securitySchemes = new Dictionary<string, object>
            {
                ["ApiKeyAuth"] = new
                {
                    type = "apiKey",
                    @in = "header",
                    name = "X-Api-Key",
                    description = "Gunakan bersama X-Api-Client-Id."
                },
                ["OAuth2ClientCredentials"] = new
                {
                    type = "oauth2",
                    flows = new
                    {
                        clientCredentials = new
                        {
                            tokenUrl = "/api/v1/oauth/token",
                            scopes = new Dictionary<string, string>
                            {
                                ["api:v1"] = "Akses Integration API v1 sesuai Role/Action permission."
                            }
                        }
                    }
                }
            }
        },
        paths = new Dictionary<string, object>
        {
            ["/finance/budgets"] = new
            {
                get = BudgetApiOperation("List scoped budget revisions", false, null),
                post = BudgetApiOperation("Create a Draft budget (administrator configuration permission required)", false, "create")
            },
            ["/finance/budgets/{id}"] = new
            {
                get = BudgetApiOperation("Read an as-of budget balance, dated commitments and linked journals", true, null)
            },
            ["/finance/budgets/{id}/actions"] = new
            {
                post = BudgetApiOperation("Publish a plan, reserve/release funds or generate an expense Draft", true, "action")
            },
            ["/finance/fx-valuations"] = new { get=FxApiOperation("List scoped FX previews and source journals",false,null),post=FxApiOperation("Create a dated immutable FX preview",false,"preview") },
            ["/finance/fx-valuations/{id}"] = new { get=FxApiOperation("Read FX source/rate snapshots and history",true,null) },
            ["/finance/fx-valuations/{id}/actions"] = new { post=FxApiOperation("Generate a normal journal Draft or reverse a posted valuation",true,"action") },
            ["/finance/foreign-openings"] = new { get=FxApiOperation("List source-backed foreign openings",false,null),post=FxApiOperation("Create an administrator monetary opening Draft",false,"opening") },
            ["/finance/foreign-openings/{id}"] = new { get=FxApiOperation("Read a monetary opening source and journal status",true,null) },
            ["/finance/foreign-openings/{id}/reverse"] = new { post=FxApiOperation("Correct a restored monetary opening on an open date",true,"action") },
            ["/finance/fx-configuration/{id}"] = new { get=FxApiOperation("Read company FX accounts through a scoped branch",true,null),put=FxApiOperation("Version company FX accounts (administrator settings required)",true,"configuration") },
            ["/finance/journal-schedules"] = new
            {
                get = JournalScheduleApiOperation("List scoped recurring/accrual templates", false, null),
                post = JournalScheduleApiOperation("Create a Draft template (administrator configuration permission required)", false, "create")
            },
            ["/finance/journal-schedules/{id}"] = new
            {
                get = JournalScheduleApiOperation("Read a scoped template, calendar and journal history", true, null),
                put = JournalScheduleApiOperation("Update the latest Draft template version", true, "update")
            },
            ["/finance/journal-schedules/{id}/actions"] = new
            {
                post = JournalScheduleApiOperation("Publish/retire a template, generate a journal Draft or reverse a due accrual", true, "action")
            },
            ["/transactions/payments/{id}/withholding"] = new
            {
                get = new { summary = "Read scoped payment withholding assessments and certificate history", security = new object[] { new Dictionary<string, string[]> { ["ApiKeyAuth"] = [] }, new Dictionary<string, string[]> { ["OAuth2ClientCredentials"] = ["api:v1"] } },
                    parameters = new object[] { new { name = "id", @in = "path", required = true, schema = new { type = "string", format = "uuid" } } }, responses = new Dictionary<string, object> { ["200"] = new { description = "Payment withholding read model with unmasked-field access enforced" }, ["403"] = new { description = "Permission or field access denied" }, ["404"] = new { description = "Payment unavailable in scope" } } },
                post = new { summary = "Add/cancel an assessment or append certificate evidence through the shared atomic domain service", description = "action: add, cancel, certificate, confirm-cancellation. requestId is required for add and certificate actions. baseVersion is the Payment version for add/cancel and assessment version for certificate actions. date is the tax/certificate effective date. No external tax submission occurs.",
                    security = new object[] { new Dictionary<string, string[]> { ["ApiKeyAuth"] = [] }, new Dictionary<string, string[]> { ["OAuth2ClientCredentials"] = ["api:v1"] } },
                    parameters = new object[] { new { name = "id", @in = "path", required = true, schema = new { type = "string", format = "uuid" } } },
                    requestBody = new { required = true, content = new Dictionary<string, object> { ["application/json"] = new { schema = new { type = "object", required = new[] { "action", "requestId", "baseVersion", "date" }, properties = new Dictionary<string, object> { ["action"] = new { type = "string", @enum = new[] { "add", "cancel", "certificate", "confirm-cancellation" } }, ["requestId"] = new { type = "string", format = "uuid" }, ["baseVersion"] = new { type = "integer", format = "int64" }, ["date"] = new { type = "string", format = "date" }, ["allocationId"] = new { type = "string", format = "uuid" }, ["withholdingId"] = new { type = "string", format = "uuid" }, ["taxCodeId"] = new { type = "string", format = "uuid" }, ["consideration"] = new { type = "number" }, ["reason"] = new { type = "string" }, ["useDemoCertificate"] = new { type = "boolean" }, ["reference"] = new { type = "string" }, ["issuerNitku"] = new { type = "string" }, ["recipientNitku"] = new { type = "string" } } } } } },
                    responses = new Dictionary<string, object> { ["200"] = new { description = "Committed assessment/certificate result; retries do not create duplicate postings" }, ["400"] = new { description = "Invalid input" }, ["403"] = new { description = "Permission or field access denied" }, ["404"] = new { description = "Source unavailable" }, ["409"] = new { description = "Stale version, idempotency conflict or domain validation failure" } } }
            },
            ["/ping"] = new
            {
                get = new
                {
                    summary = "Health ringan Integration API",
                    responses = new Dictionary<string, object>
                    {
                        ["200"] = new { description = "API aktif" }
                    }
                }
            },
            ["/oauth/token"] = new
            {
                post = new
                {
                    summary = "OAuth2 Client Credentials token",
                    responses = new Dictionary<string, object>
                    {
                        ["200"] = new { description = "Token diterbitkan" },
                        ["401"] = new { description = "Client tidak valid" },
                        ["413"] = new { description = "Request body melebihi limit client" },
                        ["429"] = new { description = "Rate limit client terlampaui; lihat Retry-After" }
                    }
                }
            },
            ["/metadata/resources"] = new
            {
                get = new
                {
                    summary = "Daftar resource/action yang diizinkan untuk client",
                    security = new object[]
                    {
                        new Dictionary<string, string[]>
                        {
                            ["ApiKeyAuth"] = []
                        },
                        new Dictionary<string, string[]>
                        {
                            ["OAuth2ClientCredentials"] = ["api:v1"]
                        }
                    },
                    responses = new Dictionary<string, object>
                    {
                        ["200"] = new { description = "Metadata permission-aware" },
                        ["401"] = new { description = "Unauthorized" },
                        ["413"] = new { description = "Request body melebihi limit client" },
                        ["429"] = new { description = "Rate limit client terlampaui; lihat Retry-After" }
                    }
                }
            },
            ["/transactions/general-journals"] = new
            {
                post = new
                {
                    summary = "Create General Journal header",
                    description = "Idempotency-Key wajib. Business rule memanggil service General Journal yang sama dengan UI.",
                    security = new object[]
                    {
                        new Dictionary<string, string[]>
                        {
                            ["ApiKeyAuth"] = []
                        },
                        new Dictionary<string, string[]>
                        {
                            ["OAuth2ClientCredentials"] = ["api:v1"]
                        }
                    },
                    responses = new Dictionary<string, object>
                    {
                        ["201"] = new { description = "Journal dibuat" },
                        ["400"] = new { description = "Idempotency-Key kosong atau payload salah" },
                        ["403"] = new { description = "Permission ditolak" },
                        ["409"] = new { description = "Idempotency conflict" },
                        ["413"] = new { description = "Request body melebihi limit client" },
                        ["429"] = new { description = "Rate limit client terlampaui; lihat Retry-After" },
                        ["422"] = new { description = "Business rule gagal" }
                    }
                }
            },
            ["/transactions/general-journals/{id}"] = new
            {
                get = new
                {
                    summary = "Get General Journal dengan ETag dan field filtering",
                    description = "Gunakan query fields untuk membatasi response, contoh fields=number,status,totalDebit,line.debitAmount.",
                    security = new object[]
                    {
                        new Dictionary<string, string[]>
                        {
                            ["ApiKeyAuth"] = []
                        },
                        new Dictionary<string, string[]>
                        {
                            ["OAuth2ClientCredentials"] = ["api:v1"]
                        }
                    },
                    parameters = new object[]
                    {
                        new
                        {
                            name = "id",
                            @in = "path",
                            required = true,
                            schema = new { type = "string", format = "uuid" }
                        },
                        new
                        {
                            name = "fields",
                            @in = "query",
                            required = false,
                            schema = new { type = "string" }
                        }
                    },
                    responses = new Dictionary<string, object>
                    {
                        ["200"] = new { description = "Journal ditemukan; header ETag berisi version" },
                        ["401"] = new { description = "Unauthorized" },
                        ["403"] = new { description = "Permission ditolak" },
                        ["404"] = new { description = "Journal tidak ditemukan" },
                        ["413"] = new { description = "Request body melebihi limit client" },
                        ["429"] = new { description = "Rate limit client terlampaui; lihat Retry-After" }
                    }
                },
                patch = new
                {
                    summary = "Update Draft General Journal header",
                    description = "If-Match wajib memakai ETag dari GET. Stale update menghasilkan HTTP 409.",
                    security = new object[]
                    {
                        new Dictionary<string, string[]>
                        {
                            ["ApiKeyAuth"] = []
                        },
                        new Dictionary<string, string[]>
                        {
                            ["OAuth2ClientCredentials"] = ["api:v1"]
                        }
                    },
                    parameters = new object[]
                    {
                        new
                        {
                            name = "id",
                            @in = "path",
                            required = true,
                            schema = new { type = "string", format = "uuid" }
                        },
                        new
                        {
                            name = "If-Match",
                            @in = "header",
                            required = true,
                            schema = new { type = "string", example = "W/\"3\"" }
                        },
                        new
                        {
                            name = "fields",
                            @in = "query",
                            required = false,
                            schema = new { type = "string" }
                        }
                    },
                    responses = new Dictionary<string, object>
                    {
                        ["200"] = new { description = "Header journal diperbarui; ETag baru dikembalikan" },
                        ["400"] = new { description = "If-Match tidak valid" },
                        ["401"] = new { description = "Unauthorized" },
                        ["403"] = new { description = "Permission ditolak" },
                        ["404"] = new { description = "Journal tidak ditemukan" },
                        ["409"] = new { description = "Stale update; ambil ETag terbaru dengan GET" },
                        ["413"] = new { description = "Request body melebihi limit client" },
                        ["428"] = new { description = "If-Match wajib" },
                        ["429"] = new { description = "Rate limit client terlampaui; lihat Retry-After" },
                        ["422"] = new { description = "Business rule gagal" }
                    }
                }
            },
            ["/transactions/{documentType}"] = new
            {
                get = new
                {
                    summary = "List transaksi aktif default dengan paging dan field filtering",
                    description = "Header-only list untuk document type: quotations, sales-orders, sales-invoices, payments, purchase-requests, purchase-orders, purchase-receipts, supplier-invoices. Gunakan fields untuk membatasi field header, contoh fields=number,status,totalAmount.",
                    security = new object[]
                    {
                        new Dictionary<string, string[]>
                        {
                            ["ApiKeyAuth"] = []
                        },
                        new Dictionary<string, string[]>
                        {
                            ["OAuth2ClientCredentials"] = ["api:v1"]
                        }
                    },
                    parameters = new object[]
                    {
                        new
                        {
                            name = "documentType",
                            @in = "path",
                            required = true,
                            schema = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["enum"] = new[]
                                {
                                    "quotations",
                                    "sales-orders",
                                    "sales-invoices",
                                    "payments",
                                    "purchase-requests",
                                    "purchase-orders",
                                    "purchase-receipts",
                                    "supplier-invoices"
                                }
                            }
                        },
                        new
                        {
                            name = "page",
                            @in = "query",
                            required = false,
                            schema = new { type = "integer", minimum = 1, @default = 1 }
                        },
                        new
                        {
                            name = "pageSize",
                            @in = "query",
                            required = false,
                            schema = new { type = "integer", minimum = 1, maximum = 200, @default = 20 }
                        },
                        new
                        {
                            name = "fields",
                            @in = "query",
                            required = false,
                            schema = new { type = "string" }
                        }
                    },
                    responses = new Dictionary<string, object>
                    {
                        ["200"] = new { description = "Daftar dokumen ditemukan; header X-Page, X-Page-Size, X-Total-Count dikembalikan" },
                        ["401"] = new { description = "Unauthorized" },
                        ["403"] = new { description = "Permission ditolak" },
                        ["404"] = new { description = "Document type tidak didukung" },
                        ["413"] = new { description = "Request body melebihi limit client" },
                        ["429"] = new { description = "Rate limit client terlampaui; lihat Retry-After" }
                    }
                },
                post = new
                {
                    summary = "Create transaksi lewat domain service dengan idempotency",
                    description = "Create awal mendukung documentType payments, purchase-requests, quotations, sales-orders, sales-invoices, purchase-orders, purchase-receipts, dan supplier-invoices. Idempotency-Key wajib. Response berhasil berupa envelope create plus data hasil generic read yang dapat dibatasi dengan fields=.",
                    security = new object[]
                    {
                        new Dictionary<string, string[]>
                        {
                            ["ApiKeyAuth"] = []
                        },
                        new Dictionary<string, string[]>
                        {
                            ["OAuth2ClientCredentials"] = ["api:v1"]
                        }
                    },
                    parameters = new object[]
                    {
                        new
                        {
                            name = "documentType",
                            @in = "path",
                            required = true,
                            schema = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["enum"] = new[]
                                {
                                    "payments",
                                    "purchase-requests",
                                    "quotations",
                                    "sales-orders",
                                    "sales-invoices",
                                    "purchase-orders",
                                    "purchase-receipts",
                                    "supplier-invoices"
                                }
                            }
                        },
                        new
                        {
                            name = "Idempotency-Key",
                            @in = "header",
                            required = true,
                            schema = new { type = "string" }
                        },
                        new
                        {
                            name = "fields",
                            @in = "query",
                            required = false,
                            schema = new { type = "string" }
                        }
                    },
                    requestBody = new
                    {
                        required = true,
                        content = new Dictionary<string, object>
                        {
                            ["application/json"] = new
                            {
                                schema = new
                                {
                                    type = "object",
                                    description = "Payment memakai direction/branchId/currencyId/paymentMethodId/transactionDate/valueDate/amount. Purchase Request memakai branchId/departmentId/currencyId/requestDate/requiredDate. Quotation memakai opportunityId/quotationDate/validUntil/exchangeRate. Sales Order memakai quotationId/orderDate/quantities. Sales Invoice memakai branchId/invoiceDate/dueDate/quantities dan freightAmount opsional. Purchase Order memakai purchaseRequestId/supplierId/purchaseOrderDate/requiredDate/quantities/unitPrices. Purchase Receipt memakai purchaseOrderId/receiptType/receiptDate/quantities/unitCosts. Supplier Invoice memakai purchaseOrderId/supplierInvoiceNumber/invoiceDate/dueDate/quantities/unitPrices."
                                }
                            }
                        }
                    },
                    responses = new Dictionary<string, object>
                    {
                        ["201"] = new { description = "Dokumen dibuat; ETag dan X-Resource-Version dikembalikan" },
                        ["400"] = new { description = "Idempotency-Key kosong atau payload wajib tidak lengkap" },
                        ["401"] = new { description = "Unauthorized" },
                        ["403"] = new { description = "Permission ditolak" },
                        ["409"] = new { description = "Idempotency conflict" },
                        ["413"] = new { description = "Request body melebihi limit client" },
                        ["422"] = new { description = "Business rule gagal" },
                        ["429"] = new { description = "Rate limit client terlampaui; lihat Retry-After" }
                    }
                }
            },
            ["/transactions/{documentType}/{id}"] = new
            {
                get = new
                {
                    summary = "Get transaksi aktif default dengan ETag dan field filtering",
                    description = "Document type yang didukung: quotations, sales-orders, sales-invoices, payments, purchase-requests, purchase-orders, purchase-receipts, supplier-invoices. Gunakan fields untuk membatasi response, contoh fields=number,status,line.productId,line.quantity.",
                    security = new object[]
                    {
                        new Dictionary<string, string[]>
                        {
                            ["ApiKeyAuth"] = []
                        },
                        new Dictionary<string, string[]>
                        {
                            ["OAuth2ClientCredentials"] = ["api:v1"]
                        }
                    },
                    parameters = new object[]
                    {
                        new
                        {
                            name = "documentType",
                            @in = "path",
                            required = true,
                            schema = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["enum"] = new[]
                                {
                                    "quotations",
                                    "sales-orders",
                                    "sales-invoices",
                                    "payments",
                                    "purchase-requests",
                                    "purchase-orders",
                                    "purchase-receipts",
                                    "supplier-invoices"
                                }
                            }
                        },
                        new
                        {
                            name = "id",
                            @in = "path",
                            required = true,
                            schema = new { type = "string", format = "uuid" }
                        },
                        new
                        {
                            name = "fields",
                            @in = "query",
                            required = false,
                            schema = new { type = "string" }
                        }
                    },
                    responses = new Dictionary<string, object>
                    {
                        ["200"] = new { description = "Dokumen ditemukan; header ETag dan X-Resource-Version berisi version" },
                        ["401"] = new { description = "Unauthorized" },
                        ["403"] = new { description = "Permission ditolak" },
                        ["404"] = new { description = "Document type tidak didukung atau dokumen tidak ditemukan" },
                        ["413"] = new { description = "Request body melebihi limit client" },
                        ["429"] = new { description = "Rate limit client terlampaui; lihat Retry-After" }
                    }
                },
                patch = new
                {
                    summary = "Update transaksi Draft dengan If-Match",
                    description = "Update awal mendukung documentType quotations, sales-orders, payments, purchase-requests, sales-invoices, purchase-orders, dan supplier-invoices. If-Match wajib memakai ETag dari GET. Response berhasil berupa envelope update plus data hasil generic read yang dapat dibatasi dengan fields=.",
                    security = new object[]
                    {
                        new Dictionary<string, string[]>
                        {
                            ["ApiKeyAuth"] = []
                        },
                        new Dictionary<string, string[]>
                        {
                            ["OAuth2ClientCredentials"] = ["api:v1"]
                        }
                    },
                    parameters = new object[]
                    {
                        new
                        {
                            name = "documentType",
                            @in = "path",
                            required = true,
                            schema = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["enum"] = new[]
                                {
                                    "quotations",
                                    "sales-orders",
                                    "payments",
                                    "purchase-requests",
                                    "sales-invoices",
                                    "purchase-orders",
                                    "supplier-invoices"
                                }
                            }
                        },
                        new
                        {
                            name = "id",
                            @in = "path",
                            required = true,
                            schema = new { type = "string", format = "uuid" }
                        },
                        new
                        {
                            name = "If-Match",
                            @in = "header",
                            required = true,
                            schema = new { type = "string", example = "W/\"3\"" }
                        },
                        new
                        {
                            name = "fields",
                            @in = "query",
                            required = false,
                            schema = new { type = "string" }
                        }
                    },
                    requestBody = new
                    {
                        required = true,
                        content = new Dictionary<string, object>
                        {
                            ["application/json"] = new
                            {
                                schema = new
                                {
                                    type = "object",
                                    description = "Quotation memakai opportunityId/businessPartnerId/currencyId/quotationDate/validUntil/exchangeRate/notes/termsAndConditions. Sales Order memakai quotationId/businessPartnerId/currencyId/orderDate/exchangeRate/notes. Payment memakai full header direction/branchId/currencyId/paymentMethodId/transactionDate/valueDate/amount. Purchase Request memakai branchId/departmentId/currencyId/requestDate/requiredDate. Sales Invoice memakai branchId/invoiceDate/dueDate/freightAmount/note. Purchase Order memakai supplierId/branchId/departmentId/currencyId/purchaseOrderDate/requiredDate/exchangeRateSnapshot/freightAmount. Supplier Invoice memakai supplierInvoiceNumber/invoiceDate/dueDate/freightAmount/note."
                                }
                            }
                        }
                    },
                    responses = new Dictionary<string, object>
                    {
                        ["200"] = new { description = "Dokumen diupdate; ETag dan X-Resource-Version baru dikembalikan" },
                        ["400"] = new { description = "If-Match atau payload wajib tidak lengkap" },
                        ["401"] = new { description = "Unauthorized" },
                        ["403"] = new { description = "Permission ditolak" },
                        ["404"] = new { description = "Document type/dokumen tidak ditemukan" },
                        ["409"] = new { description = "Stale update; ambil ETag terbaru dengan GET" },
                        ["413"] = new { description = "Request body melebihi limit client" },
                        ["422"] = new { description = "Business rule gagal" },
                        ["428"] = new { description = "If-Match wajib" },
                        ["429"] = new { description = "Rate limit client terlampaui; lihat Retry-After" }
                    }
                }
            },
            ["/transactions/{documentType}/{id}/actions/{action}"] = new
            {
                post = new
                {
                    summary = "Execute action transaksi dengan If-Match concurrency",
                    description = "Action memakai service lifecycle yang sama dengan UI. Support: general-journals submit/approve/post/cancel/reverse; quotations submit/approve/reject/cancel/accept; sales-orders submit/approve/cancel/close; sales-invoices approve/cancel; payments submit/approve/cancel; purchase-requests submit/approve; purchase-orders approve; supplier-invoices approve. Purchase receipt saat ini read-only.",
                    security = new object[]
                    {
                        new Dictionary<string, string[]>
                        {
                            ["ApiKeyAuth"] = []
                        },
                        new Dictionary<string, string[]>
                        {
                            ["OAuth2ClientCredentials"] = ["api:v1"]
                        }
                    },
                    parameters = new object[]
                    {
                        new
                        {
                            name = "documentType",
                            @in = "path",
                            required = true,
                            schema = new Dictionary<string, object>
                            {
                                ["type"] = "string",
                                ["enum"] = new[]
                                {
                                    "general-journals",
                                    "quotations",
                                    "sales-orders",
                                    "sales-invoices",
                                    "payments",
                                    "purchase-requests",
                                    "purchase-orders",
                                    "supplier-invoices"
                                }
                            }
                        },
                        new
                        {
                            name = "id",
                            @in = "path",
                            required = true,
                            schema = new { type = "string", format = "uuid" }
                        },
                        new
                        {
                            name = "action",
                            @in = "path",
                            required = true,
                            schema = new { type = "string" }
                        },
                        new
                        {
                            name = "If-Match",
                            @in = "header",
                            required = true,
                            schema = new { type = "string", example = "W/\"3\"" }
                        },
                        new
                        {
                            name = "fields",
                            @in = "query",
                            required = false,
                            schema = new { type = "string" }
                        }
                    },
                    requestBody = new
                    {
                        required = false,
                        content = new Dictionary<string, object>
                        {
                            ["application/json"] = new
                            {
                                schema = new
                                {
                                    type = "object",
                                    properties = new Dictionary<string, object>
                                    {
                                        ["reason"] = new { type = "string" },
                                        ["reversalDate"] = new { type = "string", format = "date" },
                                        ["acceptedQuantities"] = new { type = "object", additionalProperties = new { type = "number" } }
                                    }
                                }
                            }
                        }
                    },
                    responses = new Dictionary<string, object>
                    {
                        ["200"] = new { description = "Action berhasil; ETag dan X-Resource-Version baru dikembalikan bila dokumen masih tersedia" },
                        ["400"] = new { description = "If-Match atau action request tidak valid" },
                        ["401"] = new { description = "Unauthorized" },
                        ["403"] = new { description = "Permission ditolak" },
                        ["404"] = new { description = "Document type/action/dokumen tidak ditemukan" },
                        ["409"] = new { description = "Stale update; ambil ETag terbaru dengan GET" },
                        ["413"] = new { description = "Request body melebihi limit client" },
                        ["428"] = new { description = "If-Match wajib" },
                        ["429"] = new { description = "Rate limit client terlampaui; lihat Retry-After" },
                        ["422"] = new { description = "Business rule gagal" }
                    }
                }
            }
        }
    };
}

public sealed class IntegrationApiTokenService(IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector =
        provider.CreateProtector("SOP.IntegrationApi.V1.BearerToken");

    public string Create(Guid apiClientId, string clientId, TimeSpan lifetime)
    {
        var payload = JsonSerializer.Serialize(
            new IntegrationTokenPayload(
                apiClientId,
                clientId,
                DateTimeOffset.UtcNow.Add(lifetime)),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return _protector.Protect(payload);
    }

    public bool TryRead(string token, out Guid apiClientId)
    {
        apiClientId = Guid.Empty;
        try
        {
            var payload = JsonSerializer.Deserialize<IntegrationTokenPayload>(
                _protector.Unprotect(token),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            if (payload is null || payload.ExpiresAtUtc <= DateTimeOffset.UtcNow)
            {
                return false;
            }
            apiClientId = payload.ApiClientId;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private sealed record IntegrationTokenPayload(
        Guid ApiClientId,
        string ClientId,
        DateTimeOffset ExpiresAtUtc);
}

public sealed record OAuthTokenRequest(
    [property: JsonPropertyName("grant_type")] string GrantType,
    [property: JsonPropertyName("client_id")] string ClientId,
    [property: JsonPropertyName("client_secret")] string ClientSecret);

public sealed record CreateJournalEntryApiRequest(
    Guid BranchId,
    DateOnly DocumentDate,
    DateOnly PostingDate,
    Guid? CurrencyId,
    string? ReferenceNumber,
    string Description);

public sealed record UpdateJournalEntryHeaderApiRequest(
    Guid BranchId,
    DateOnly DocumentDate,
    DateOnly PostingDate,
    Guid? CurrencyId,
    string? ReferenceNumber,
    string Description);

public sealed record IntegrationTransactionActionApiRequest(
    string? Reason,
    DateOnly? ReversalDate,
    IReadOnlyDictionary<Guid, decimal>? AcceptedQuantities);

public sealed record IntegrationTransactionCreateApiRequest(
    string? Direction,
    Guid? BranchId,
    Guid? BusinessPartnerId,
    Guid? CurrencyId,
    Guid? PaymentMethodId,
    Guid? CashBankAccountId,
    Guid? PartnerBankAccountId,
    DateOnly? TransactionDate,
    DateOnly? ValueDate,
    decimal? Amount,
    decimal? ExchangeRateSnapshot,
    string? ReferenceNumber,
    string? Note,
    Guid? DepartmentId,
    Guid? WarehouseId,
    Guid? RequesterUserId,
    DateOnly? RequestDate,
    DateOnly? RequiredDate,
    string? SourceType,
    string? SourceReference,
    Guid? OpportunityId,
    Guid? SalesPriceListId,
    Guid? PaymentTermId,
    DateTime? QuotationDate,
    DateTime? ValidUntil,
    decimal? ExchangeRate,
    string? Notes,
    string? TermsAndConditions,
    Guid? QuotationId,
    DateTime? OrderDate,
    IReadOnlyDictionary<Guid, decimal>? Quantities,
    DateOnly? InvoiceDate,
    DateOnly? DueDate,
    decimal? FreightAmount,
    Guid? PurchaseRequestId,
    Guid? SupplierId,
    Guid? PurchaseOrderId,
    DateOnly? PurchaseOrderDate,
    string? ReceiptType,
    DateOnly? ReceiptDate,
    string? SupplierInvoiceNumber,
    IReadOnlyDictionary<Guid, decimal>? UnitPrices,
    IReadOnlyDictionary<Guid, decimal>? UnitCosts,
    IReadOnlyDictionary<Guid, decimal>? DiscountAmounts,
    IReadOnlyDictionary<Guid, decimal>? TaxAmounts,
    IReadOnlyDictionary<Guid, decimal>? AcceptedQuantities,
    IReadOnlyDictionary<Guid, decimal>? RejectedQuantities,
    IReadOnlyDictionary<Guid, Guid>? PurchaseReceiptLineIds);

public sealed record IntegrationTransactionUpdateApiRequest(
    string? Direction,
    Guid? BranchId,
    Guid? BusinessPartnerId,
    Guid? CurrencyId,
    Guid? PaymentMethodId,
    Guid? CashBankAccountId,
    Guid? PartnerBankAccountId,
    DateOnly? TransactionDate,
    DateOnly? ValueDate,
    decimal? Amount,
    decimal? ExchangeRateSnapshot,
    string? ReferenceNumber,
    string? Note,
    Guid? DepartmentId,
    Guid? WarehouseId,
    Guid? RequesterUserId,
    DateOnly? RequestDate,
    DateOnly? RequiredDate,
    string? SourceType,
    string? SourceReference,
    DateOnly? InvoiceDate,
    DateOnly? DueDate,
    decimal? FreightAmount,
    Guid? SupplierId,
    Guid? PaymentTermId,
    DateOnly? PurchaseOrderDate,
    string? SupplierInvoiceNumber,
    Guid? OpportunityId,
    Guid? SalesPriceListId,
    DateTime? QuotationDate,
    DateTime? ValidUntil,
    decimal? ExchangeRate,
    string? Notes,
    string? TermsAndConditions,
    Guid? QuotationId,
    DateTime? OrderDate);
