using System.Data;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOPDB.Persistence;

namespace SOPDB.Services;

// The same unit of work is used by Razor commands, API commands and socket mutations.
public class AtomicDomainService<T> : DispatchProxy where T : class
{
    public T Target { get; set; } = default!;
    public ApplicationDbContext Database { get; set; } = default!;

    protected override object? Invoke(MethodInfo? method, object?[]? arguments)
    {
        if (method is null) throw new InvalidOperationException("Missing domain method.");
        arguments ??= [];
        if (method.ReturnType.IsGenericType && method.ReturnType.GetGenericTypeDefinition() == typeof(Task<>))
            return typeof(AtomicDomainService<T>).GetMethod(nameof(RunAsync), BindingFlags.Instance | BindingFlags.NonPublic)!
                .MakeGenericMethod(method.ReturnType.GenericTypeArguments[0]).Invoke(this, [method, arguments]);
        return Call(method, arguments);
    }

    private object? Call(MethodInfo method, object?[] arguments)
    {
        try { return method.Invoke(Target, arguments); }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        { ExceptionDispatchInfo.Capture(exception.InnerException).Throw(); throw; }
    }

    private async Task<TResult> RunAsync<TResult>(MethodInfo method, object?[] arguments)
    {
        var oldResource = Database.ScopeCommandResource;
        var oldAction = Database.ScopeCommandAction;
        var resources = new Dictionary<string, string>
        {
            ["IPaymentService"] = "PAYMENT", ["IPaymentOperationsService"] = "PAYMENT", ["IPaymentWithholdingService"] = "PAYMENT", ["IPartnerAdvanceService"] = "PAYMENT", ["IPurchasingService"] = "PURCHASING", ["IQuotationService"] = "QUOTATION", ["IOpportunityService"] = "OPPORTUNITY",
            ["ISupplierQualificationService"] = "SUPPLIER_QUALIFICATION",
            ["IPurchaseRfqService"] = "PURCHASE_RFQ",
            ["ISalesOrderService"] = "SALES_ORDER", ["ISalesInvoiceService"] = "SALES_INVOICE", ["IGeneralJournalService"] = "GENERAL_JOURNAL", ["IJournalScheduleService"] = "GENERAL_JOURNAL", ["IBudgetService"] = "GENERAL_JOURNAL", ["IFxValuationService"] = "GENERAL_JOURNAL",
            ["IInventoryPostingService"] = "INVENTORY", ["IInventoryReservationService"] = "INVENTORY", ["IStockUnitOperationsService"] = "INVENTORY", ["ILeadService"] = "LEAD", ["IServiceCaseService"] = "CASE",
            ["IWorkOrderService"] = "WORK_ORDER", ["IServiceAssignmentService"] = "SERVICE_ASSIGNMENT", ["IWorkOrderLineItemService"] = "WORK_ORDER_LINE_ITEM"
        };
        if (resources.TryGetValue(typeof(T).Name, out var resource))
        {
            Database.ScopeCommandResource = resource;
            Database.ScopeCommandAction = method.Name.StartsWith("Apply") ? "POST" : method.Name.StartsWith("Approve") ? "APPROVE" : method.Name.StartsWith("Submit") ? "SUBMIT" :
                method.Name.StartsWith("Post") ? "POST" : method.Name.StartsWith("Cancel") ? "CANCEL" : method.Name.StartsWith("Reverse") ? "REVERSE" :
                method.Name.StartsWith("Create") || method.Name.StartsWith("Get") ? "VIEW" : "EDIT";
            if (typeof(T).Name == "ISupplierQualificationService")
                Database.ScopeCommandAction = method.Name switch
                {
                    "DecideAsync" when arguments.FirstOrDefault() is SOPAPPLICATION.Purchasing.DecideSupplierQualificationCommand decision =>
                        decision.Action switch { "Approved" => "APPROVE", "Rejected" => "REJECT", "RevisionRequested" => "REQUEST_REVISION", _ => "VIEW" },
                    "SuspendAsync" or "CancelReviewAsync" => "CANCEL", _ => Database.ScopeCommandAction
                };
            if (typeof(T).Name == "IInventoryPostingService" && method.Name is "ShipTransferAsync" or "ReceiveTransferAsync")
                Database.ScopeCommandAction = "POST";
            if (typeof(T).Name == "IJournalScheduleService")
            {
                Database.ScopeCommandResource = "GENERAL_JOURNAL";
                Database.ScopeCommandAction = method.Name switch { "ListAsync" or "GetAsync" => "VIEW", "GenerateAsync" => "CREATE", "ReverseAccrualAsync" => "REVERSE", _ => Database.ScopeCommandAction };
            }
            if (typeof(T).Name == "IPaymentWithholdingService" && method.Name == "CancelWithholdingAsync")
                Database.ScopeCommandAction = "EDIT";
            if (typeof(T).Name == "IBudgetService")
                Database.ScopeCommandAction = method.Name switch { "GetAsync" or "ListAsync" => "VIEW", "ReserveAsync" or "GenerateJournalAsync" => "CREATE", _ => Database.ScopeCommandAction };
            if (typeof(T).Name == "IFxValuationService")
                Database.ScopeCommandAction = method.Name switch { "GetAsync" or "ListAsync" or "ListOpeningsAsync" or "GetConfigurationAsync" => "VIEW", "CreateOpeningAsync" or "PreviewAsync" or "GenerateJournalAsync" => "CREATE", "ReverseAsync" or "ReverseOpeningAsync" => "REVERSE", _ => "EDIT" };
            if (typeof(T).Name == "IPurchaseRfqService")
                Database.ScopeCommandAction = method.Name switch
                {
                    "IssueAsync" or "SelectBidAsync" => "SUBMIT",
                    "CompareAsync" or "RecordBidAsync" or "CreateOrderAsync" => "VIEW",
                    "DecideAsync" when arguments.FirstOrDefault() is SOPAPPLICATION.Purchasing.DecideRfqCommand decision =>
                        decision.Action switch { "Approved" => "APPROVE", "Rejected" => "REJECT", "RevisionRequested" => "REQUEST_REVISION", "Cancelled" => "CANCEL", _ => "VIEW" },
                    _ => Database.ScopeCommandAction
                };
        }
        try { return await ExecuteAsync<TResult>(method, arguments); }
        finally { Database.ScopeCommandResource = oldResource; Database.ScopeCommandAction = oldAction; }
    }

    private async Task<TResult> ExecuteAsync<TResult>(MethodInfo method, object?[] arguments)
    {
        if (!Database.Database.IsRelational())
        {
            try { return await (Task<TResult>)Call(method, arguments)!; }
            catch (SOPDB.Finance.OperationalPostingException exception) when (PostingFailureMethod(typeof(TResult)) is not null)
            {
                Database.ChangeTracker.Clear();
                return PostingFailure<TResult>(exception);
            }
        }
        if (Database.Database.CurrentTransaction is not null)
            return await (Task<TResult>)Call(method, arguments)!;
        var token = arguments.OfType<CancellationToken>().LastOrDefault();
        for (var attempt = 0; ; attempt++)
        {
            await using var transaction = await Database.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            try
            {
                var result = await (Task<TResult>)Call(method, arguments)!;
                var success = result?.GetType().GetProperty("Succeeded")?.GetValue(result);
                if (success is false)
                {
                    await transaction.RollbackAsync(token);
                    Database.ChangeTracker.Clear();
                }
                else await transaction.CommitAsync(token);
                return result;
            }
            catch (SOPDB.Workflow.DocumentWorkflowTransitionException exception) when (typeof(TResult) == typeof(SOPAPPLICATION.Workflow.WorkflowInstanceResult))
            {
                await transaction.RollbackAsync(CancellationToken.None);
                Database.ChangeTracker.Clear();
                return (TResult)(object)new SOPAPPLICATION.Workflow.WorkflowInstanceResult(false, null, null, null, null, exception.Message);
            }
            catch (SOPDB.Finance.OperationalPostingException exception) when (PostingFailureMethod(typeof(TResult)) is not null)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                Database.ChangeTracker.Clear();
                return PostingFailure<TResult>(exception);
            }
            catch (Exception exception) when (DatabaseFailure.IsRetryable(exception) || DatabaseFailure.IsUniqueViolation(exception) && (typeof(T).Name == "IPurchasingService" && method.Name == "CreateDirectPurchaseOrderAsync" || typeof(T).Name is "ISalesOrderService" or "ISalesInvoiceService" && method.Name == "CreateDirectAsync" || typeof(T).Name == "IStandaloneTransactionService" || typeof(T).Name == "IDocumentFlowService" && method.Name == "CreateOrderDeliveryAsync" || typeof(T).Name == "IFxValuationService" || typeof(T).Name == "IBudgetService" || typeof(T).Name == "IPaymentWithholdingService" || typeof(T).Name == "IJournalScheduleService" || typeof(T).Name == "IPurchaseRfqService" || typeof(T).Name is "ISupplierQualificationService" or "ISupplierRefundService" || typeof(T).Name == "IOperationalMasterService" && method.Name.Contains("BusinessPartner") || typeof(T).Name == "IStockUnitOperationsService" || typeof(T).Name == "IInventoryReservationService" || typeof(T).Name == "IInventoryPostingService" && method.Name == "CreateDraftAsync" || typeof(T).Name == "ISalesOrderService" && method.Name == "CreateFromQuotationAsync" || typeof(T).Name == "IIntegrationTransactionCreateService" && method.Name == "CreateAsync"))
            {
                await transaction.RollbackAsync(CancellationToken.None);
                Database.ChangeTracker.Clear();
                if (attempt >= 2)
                {
                    if (typeof(TResult) == typeof(SOPAPPLICATION.Integration.IntegrationTransactionCreateResult))
                        return (TResult)(object)SOPAPPLICATION.Integration.IntegrationTransactionCreateResult.Failure(409, null,
                            "transaction_conflict", "Another transaction changed the same source balance. Reload and retry.");
                    var failure = typeof(TResult).GetMethod("Failure", BindingFlags.Public | BindingFlags.Static, [typeof(string[])])
                        ?? typeof(TResult).GetMethod("Failure", BindingFlags.Public | BindingFlags.Static, [typeof(string)]);
                    if (failure is null) throw;
                    const string message = "Another transaction changed the same balance. Reload the document and retry.";
                    return (TResult)failure.Invoke(null, failure.GetParameters()[0].ParameterType == typeof(string[]) ? [new[] { message }] : [message])!;
                }
                await Task.Delay(TimeSpan.FromMilliseconds(40 * (attempt + 1)), token);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                Database.ChangeTracker.Clear();
                throw;
            }
        }
    }

    private static MethodInfo? PostingFailureMethod(Type resultType) =>
        resultType.GetMethod("Failure", BindingFlags.Public | BindingFlags.Static, [typeof(string[])])
        ?? resultType.GetMethod("Failure", BindingFlags.Public | BindingFlags.Static, [typeof(string)]);

    private static TResult PostingFailure<TResult>(Exception exception)
    {
        var failure = PostingFailureMethod(typeof(TResult))!;
        return (TResult)failure.Invoke(null, failure.GetParameters()[0].ParameterType == typeof(string[])
            ? [new[] { exception.Message }] : [exception.Message])!;
    }
}

public static class AtomicDomainRegistration
{
    public static IServiceCollection AddAtomicDomain<TInterface, TImplementation>(this IServiceCollection services)
        where TInterface : class where TImplementation : class, TInterface
    {
        services.AddScoped<TImplementation>();
        services.AddScoped<TInterface>(provider =>
        {
            var proxy = DispatchProxy.Create<TInterface, AtomicDomainService<TInterface>>();
            var adapter = (AtomicDomainService<TInterface>)(object)proxy;
            adapter.Target = provider.GetRequiredService<TImplementation>();
            adapter.Database = provider.GetRequiredService<ApplicationDbContext>();
            return proxy;
        });
        return services;
    }
}


