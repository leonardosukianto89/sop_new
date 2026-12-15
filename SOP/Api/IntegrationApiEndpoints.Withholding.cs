using System.Diagnostics;
using System.Text.Json;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Integration;
using SOPDB.Integration;
using SOPDB.Security;
using SOPMODEL.Entities.Integration;

namespace SOP.Api;

public static partial class IntegrationApiEndpoints
{
    private static void MapPaymentWithholding(RouteGroupBuilder group)
    {
        group.MapGet("/transactions/payments/{id:guid}/withholding", async (Guid id, HttpContext context, IPaymentWithholdingService service,
            IIntegrationApiService integration, IntegrationApiTokenService tokens, IntegrationApiRateLimiter limiter, CancellationToken token) =>
        {
            var clock = Stopwatch.StartNew();
            var auth = await AuthenticateRequestAsync(context, integration, tokens, limiter, token);
            if (!auth.Succeeded) return Reject(context, auth);
            try
            {
                var record = await service.GetPaymentAsync(id, auth.Principal!, token);
                var status = record is null ? 404 : 200;
                await integration.WriteIntegrationLogAsync(LogCommand(context, IntegrationLogDirections.Inbound, auth.ApiClientId, status,
                    PermissionResources.Payment, PermissionActions.View, null, record is null ? "not_found" : null, null, clock.ElapsedMilliseconds), token);
                return record is null ? Problem(404, "not_found", "Payment is unavailable in your access scope.") : Results.Json(record, JsonOptions);
            }
            catch (UnauthorizedAccessException)
            {
                await integration.WriteIntegrationLogAsync(LogCommand(context, IntegrationLogDirections.Inbound, auth.ApiClientId, 403,
                    PermissionResources.Payment, PermissionActions.View, null, "permission_denied", "Withholding access denied.", clock.ElapsedMilliseconds), token);
                return Problem(403, "permission_denied", "Withholding access denied.");
            }
        });
        group.MapPost("/transactions/payments/{id:guid}/withholding", async (Guid id, WithholdingApiRequest request, HttpContext context,
            IPaymentWithholdingService service, IIntegrationApiService integration, IntegrationApiTokenService tokens,
            IntegrationApiRateLimiter limiter, CancellationToken token) =>
        {
            var clock = Stopwatch.StartNew();
            var auth = await AuthenticateRequestAsync(context, integration, tokens, limiter, token);
            if (!auth.Succeeded) return Reject(context, auth);
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Id = id, Request = request }, JsonOptions)));
            try
            {
                var parent = await service.GetPaymentAsync(id, auth.Principal!, token);
                if (parent is null) return Problem(404, "not_found", "Payment is unavailable in your access scope.");
                if (!parent.CanEdit) return Problem(403, "permission_denied", "Withholding edit access denied.");
                if (request.Action == "add" && !parent.Allocations.Any(x => x.Id == request.AllocationId) || request.Action != "add" && !parent.Assessments.Any(x => x.Id == request.WithholdingId))
                    return Problem(404, "not_found", "The withholding source is unavailable for this payment.");
                var result = request.Action switch
                {
                    "add" => await service.AddWithholdingAsync(new(request.AllocationId, request.BaseVersion, request.TaxCodeId, request.Date, request.Consideration,
                        request.Reason, request.UseDemoCertificate, request.RequestId, request.IssuerNitku, request.RecipientNitku), auth.Principal!, token),
                    "cancel" => await service.CancelWithholdingAsync(new(request.WithholdingId, request.BaseVersion, request.Reason ?? ""), auth.Principal!, token),
                    "certificate" => await service.RecordWithholdingCertificateAsync(new(request.WithholdingId, request.BaseVersion, request.Reference ?? "", request.Date,
                        request.Reason, request.RequestId), auth.Principal!, token),
                    "confirm-cancellation" => await service.ConfirmWithholdingCancellationAsync(new(request.WithholdingId, request.BaseVersion, request.Reference ?? "", request.Date,
                        request.Reason ?? "", request.RequestId), auth.Principal!, token),
                    _ => PaymentResult.Failure("Supported withholding actions: add, cancel, certificate, confirm-cancellation.")
                };
                var status = result.Succeeded ? 200 : 409;
                await integration.WriteIntegrationLogAsync(LogCommand(context, IntegrationLogDirections.Inbound, auth.ApiClientId, status,
                    PermissionResources.Payment, PermissionActions.Edit, hash, result.Succeeded ? null : "withholding_conflict", null, clock.ElapsedMilliseconds), token);
                return result.Succeeded ? Results.Json(new { paymentId = result.Id, number = result.Number, succeeded = true }, JsonOptions) :
                    Problem(409, "withholding_conflict", string.Join(" ", result.Errors ?? []));
            }
            catch (UnauthorizedAccessException)
            {
                await integration.WriteIntegrationLogAsync(LogCommand(context, IntegrationLogDirections.Inbound, auth.ApiClientId, 403,
                    PermissionResources.Payment, PermissionActions.Edit, hash, "permission_denied", "Withholding access denied.", clock.ElapsedMilliseconds), token);
                return Problem(403, "permission_denied", "Withholding access denied.");
            }
            catch (InvalidOperationException exception)
            {
                await integration.WriteIntegrationLogAsync(LogCommand(context, IntegrationLogDirections.Inbound, auth.ApiClientId, 400,
                    PermissionResources.Payment, PermissionActions.Edit, hash, "invalid_withholding", null, clock.ElapsedMilliseconds), token);
                return Problem(400, "invalid_withholding", exception.Message);
            }
        });
    }

    public sealed record WithholdingApiRequest(string Action, Guid RequestId, long BaseVersion, DateOnly Date, Guid AllocationId = default,
        Guid TaxCodeId = default, decimal Consideration = 0, string? Reason = null, bool UseDemoCertificate = false, string? IssuerNitku = null,
        string? RecipientNitku = null, Guid WithholdingId = default, string? Reference = null);
}
