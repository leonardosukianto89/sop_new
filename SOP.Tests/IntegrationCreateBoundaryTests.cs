using System.Reflection;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Sales;
using SOPDB.Integration;
using SOPDB.Persistence;

namespace SOP.Tests;

public sealed class IntegrationCreateBoundaryTests
{
    [Theory]
    [InlineData(false,500,"transaction_failed")]
    [InlineData(true,409,"transaction_conflict")]
    public async Task Domain_failure_becomes_terminal_result_without_exposing_database_details(bool unique,int status,string code)
    {
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var sales=DispatchProxy.Create<ISalesOrderService,FailingSalesCreateProxy>();
        ((FailingSalesCreateProxy)(object)sales).Failure=unique?new DbUpdateException("private SQL details",new Npgsql.PostgresException("private SQL details","ERROR","ERROR","23505")):new InvalidOperationException("private internal details");
        var service=new IntegrationTransactionCreateService(db,null!,null!,null!,sales,null!,null!);
        var command=new IntegrationTransactionCreateCommand("sales-orders","boundary-test",null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,
            QuotationId:Guid.NewGuid(),OrderDate:new(2026,11,2),Quantities:new Dictionary<Guid,decimal>{{Guid.NewGuid(),1}});
        var result=await service.CreateAsync(command,new ClaimsPrincipal(new ClaimsIdentity()));
        Assert.False(result.Succeeded);Assert.Equal(status,result.StatusCode);Assert.Equal(code,result.ErrorCode);Assert.DoesNotContain("private",result.ErrorMessage!);Assert.Null(result.Id);
    }

    public class FailingSalesCreateProxy:DispatchProxy
    {
        public Exception Failure {get;set;}=new InvalidOperationException();
        protected override object? Invoke(MethodInfo? method,object?[]? args)
        {
            if(method?.Name!=nameof(ISalesOrderService.CreateFromQuotationAsync))throw new NotSupportedException();
            return Task.FromException<SalesOrderResult>(Failure);
        }
    }
}
