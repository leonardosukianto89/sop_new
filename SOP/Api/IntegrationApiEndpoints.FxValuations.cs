using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Integration;
using SOPDB.Integration;
using SOPDB.Security;

namespace SOP.Api;

public static partial class IntegrationApiEndpoints
{
    private static void MapFxValuations(RouteGroupBuilder group)
    {
        group.MapGet("/finance/fx-valuations",(HttpContext context,IFxValuationService fx,IIntegrationApiService integration,
            IntegrationApiTokenService tokens,IntegrationApiRateLimiter limiter,CancellationToken token)=>
            ScheduleApiAsync(context,integration,tokens,limiter,PermissionActions.View,null,async user=>(200,(object)await fx.ListAsync(user,token)),token,"fx"));
        group.MapGet("/finance/fx-valuations/{id:guid}",(Guid id,HttpContext context,IFxValuationService fx,IIntegrationApiService integration,
            IntegrationApiTokenService tokens,IntegrationApiRateLimiter limiter,CancellationToken token)=>
            ScheduleApiAsync(context,integration,tokens,limiter,PermissionActions.View,null,async user=>
            {var row=await fx.GetAsync(id,user,token);return row is null?(404,null):(200,(object)row);},token,"fx"));
        group.MapPost("/finance/fx-valuations",(PreviewFxValuationCommand request,HttpContext context,IFxValuationService fx,IIntegrationApiService integration,
            IntegrationApiTokenService tokens,IntegrationApiRateLimiter limiter,CancellationToken token)=>
            ScheduleApiAsync(context,integration,tokens,limiter,PermissionActions.Create,request,async user=>FxResponse(await fx.PreviewAsync(request,user,token)),token,"fx"));
        group.MapPost("/finance/fx-valuations/{id:guid}/actions",(Guid id,FxApiAction request,HttpContext context,IFxValuationService fx,IIntegrationApiService integration,
            IntegrationApiTokenService tokens,IntegrationApiRateLimiter limiter,CancellationToken token)=>
            ScheduleApiAsync(context,integration,tokens,limiter,request.Action=="reverse"?PermissionActions.Reverse:PermissionActions.Create,request,async user=>
            {
                if(await fx.GetAsync(id,user,token) is null)return(404,null);
                return FxResponse(request.Action switch
                {
                    "generate"=>await fx.GenerateJournalAsync(new(id,request.BaseVersion,request.RequestId),user,token),
                    "reverse"=>await fx.ReverseAsync(new(id,request.BaseVersion,request.Date,request.Reason??"",request.RequestId),user,token),
                    _=>FxValuationResult.Failure("Supported FX actions: generate, reverse.")
                });
            },token,"fx"));
        group.MapGet("/finance/foreign-openings",(HttpContext context,IFxValuationService fx,IIntegrationApiService integration,
            IntegrationApiTokenService tokens,IntegrationApiRateLimiter limiter,CancellationToken token)=>
            ScheduleApiAsync(context,integration,tokens,limiter,PermissionActions.View,null,async user=>(200,(object)await fx.ListOpeningsAsync(user,token)),token,"fx"));
        group.MapGet("/finance/foreign-openings/{id:guid}",(Guid id,HttpContext context,IFxValuationService fx,IIntegrationApiService integration,
            IntegrationApiTokenService tokens,IntegrationApiRateLimiter limiter,CancellationToken token)=>
            ScheduleApiAsync(context,integration,tokens,limiter,PermissionActions.View,null,async user=>
            {var row=await fx.GetOpeningAsync(id,user,token);return row is null?(404,null):(200,(object)row);},token,"fx"));
        group.MapPost("/finance/foreign-openings",(CreateForeignCurrencyOpeningCommand request,HttpContext context,IFxValuationService fx,IIntegrationApiService integration,
            IntegrationApiTokenService tokens,IntegrationApiRateLimiter limiter,CancellationToken token)=>
            ScheduleApiAsync(context,integration,tokens,limiter,PermissionActions.Create,request,async user=>FxResponse(await fx.CreateOpeningAsync(request,user,token)),token,"fx"));
        group.MapPost("/finance/foreign-openings/{id:guid}/reverse",(Guid id,FxApiAction request,HttpContext context,IFxValuationService fx,IIntegrationApiService integration,
            IntegrationApiTokenService tokens,IntegrationApiRateLimiter limiter,CancellationToken token)=>
            ScheduleApiAsync(context,integration,tokens,limiter,PermissionActions.Reverse,request,async user=>
            {
                if(await fx.GetOpeningAsync(id,user,token) is null)return(404,null);
                return FxResponse(await fx.ReverseOpeningAsync(new(id,request.BaseVersion,request.Date,request.Reason??"",request.RequestId),user,token));
            },token,"fx"));
        group.MapGet("/finance/fx-configuration/{id:guid}",(Guid id,HttpContext context,IFxValuationService fx,IIntegrationApiService integration,
            IntegrationApiTokenService tokens,IntegrationApiRateLimiter limiter,CancellationToken token)=>
            ScheduleApiAsync(context,integration,tokens,limiter,PermissionActions.View,null,async user=>
            {var row=await fx.GetConfigurationAsync(id,user,token);return row is null?(404,null):(200,(object)row);},token,"fx"));
        group.MapPut("/finance/fx-configuration/{id:guid}",(Guid id,ConfigureFxFinanceCommand request,HttpContext context,IFxValuationService fx,IIntegrationApiService integration,
            IntegrationApiTokenService tokens,IntegrationApiRateLimiter limiter,CancellationToken token)=>
            ScheduleApiAsync(context,integration,tokens,limiter,PermissionActions.Edit,request,async user=>id!=request.BranchId?(404,null):FxResponse(await fx.ConfigureAsync(request,user,token)),token,"fx"));
    }
    private static (int Status,object? Body) FxResponse(FxValuationResult result)=>(result.Succeeded?200:409,result);
    public sealed record FxApiAction(string Action,Guid RequestId,long BaseVersion,DateOnly Date,string? Reason=null);
    private static object FxApiOperation(string summary,bool hasId,string? shape)
    {
        object uuid=new{type="string",format="uuid"},date=new{type="string",format="date"};
        var operation=new Dictionary<string,object>
        {
            ["summary"]=summary,["security"]=new object[]{new Dictionary<string,string[]>{["ApiKeyAuth"]=[]},new Dictionary<string,string[]>{["OAuth2ClientCredentials"]=["api:v1"]}},
            ["responses"]=new Dictionary<string,object>{["200"]=new{description="Scoped typed FX read model or command result"},["400"]=new{description="Invalid request"},
                ["401"]=new{description="API authentication required"},["403"]=new{description="Permission, scope or Field Access denied"},
                ["404"]=new{description="Source unavailable"},["409"]=new{description="Changed exposure/rate, stale version or invalid transition"}}
        };
        if(hasId)operation["parameters"]=new object[]{new{name="id",@in="path",required=true,schema=uuid}};
        if(shape is null)return operation;
        var properties=new Dictionary<string,object>{["requestId"]=uuid};string[] required;
        if(shape=="action")
        {
            properties["action"]=new{type="string",@enum=new[]{"generate","reverse"}};properties["baseVersion"]=new{type="integer",format="int64"};
            properties["date"]=date;properties["reason"]=new{type="string",maxLength=500};required=["action","requestId","baseVersion","date"];
        }
        else if(shape=="configuration")
        {
            foreach(var name in new[]{"branchId","gainAccountId","lossAccountId","openingEquityAccountId"})properties[name]=uuid;
            properties["baseVersion"]=new{type="integer",format="int64"};required=["branchId","baseVersion","gainAccountId","lossAccountId","openingEquityAccountId","requestId"];
        }
        else
        {
            foreach(var name in new[]{"branchId","currencyId","exchangeRateId"})properties[name]=uuid;
            if(shape=="opening")
            {
                properties["businessPartnerId"]=uuid;properties["side"]=new{type="string",@enum=new[]{"AR","AP"}};properties["documentDate"]=date;properties["dueDate"]=date;
                properties["foreignAmount"]=new{type="number",minimum=.01};properties["description"]=new{type="string",maxLength=500};
                required=["branchId","businessPartnerId","side","currencyId","documentDate","dueDate","foreignAmount","exchangeRateId","description","requestId"];
            }
            else{properties["valuationDate"]=date;required=["branchId","currencyId","valuationDate","exchangeRateId","requestId"];}
        }
        operation["requestBody"]=new{required=true,content=new Dictionary<string,object>{["application/json"]=new{schema=new{type="object",required,properties}}}};
        return operation;
    }
}
