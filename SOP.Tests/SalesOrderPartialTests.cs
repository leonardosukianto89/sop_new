using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Reporting;
using SOPMODEL.Entities.Reporting;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class SalesOrderServiceTests
{
    [Fact]
    public async Task Create_request_hash_cannot_be_changed_or_selected_as_a_report_column()
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);var service=Service(db);var user=Principal(seed.User);
        var command=new CreateSalesOrderFromQuotationCommand(seed.Quotation.Id,new(2026,7,29),null,new Dictionary<Guid,decimal>{{seed.LineOne.Id,1}},null,"private-hash");
        Assert.True((await service.CreateFromQuotationAsync(command,user)).Succeeded);var order=await db.SalesOrders.SingleAsync();var original=order.CreateRequestHash!;
        order.CreateRequestHash=(original[0]=='A'?'B':'A')+original[1..];var immutable=await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());Assert.Contains("immutable",immutable.Message);
        Assert.Equal(original,(await db.SalesOrders.AsNoTracking().SingleAsync()).CreateRequestHash);db.Entry(order).Property(x=>x.CreateRequestHash).CurrentValue=original;db.Entry(order).Property(x=>x.CreateRequestHash).IsModified=false;
        var definition=new ReportDefinition { DatasetCode=ReportDatasetCodes.SalesOrder,RequiredResource=SOPDB.Security.PermissionResources.SalesOrder };
        var hidden=await Assert.ThrowsAsync<InvalidOperationException>(()=>new ReportDataEngine(db).ReadAsync(definition,user,null,"{}","[]","""[{"field":"createRequestHash"}]""",100,default));Assert.Contains("Unknown dataset column",hidden.Message);
    }
    [Fact]
    public async Task All_remaining_request_does_not_replay_for_explicit_zero_quantities_or_truncated_keys()
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);var service=Service(db);var user=Principal(seed.User);
        var command=new CreateSalesOrderFromQuotationCommand(seed.Quotation.Id,new(2026,7,29),null,new Dictionary<Guid,decimal>(),null,"all-remaining");
        Assert.True((await service.CreateFromQuotationAsync(command,user)).Succeeded);
        Assert.False((await service.CreateFromQuotationAsync(command with { Quantities=new Dictionary<Guid,decimal>{{seed.LineOne.Id,0}} },user)).Succeeded);
        Assert.False((await service.CreateFromQuotationAsync(command with { IdempotencyKey=new string('x',101) },user)).Succeeded);
        Assert.Single(await db.SalesOrders.ToListAsync());
    }
    [Fact]
    public async Task Accepted_quantity_can_be_split_across_orders_but_exhausted_lines_are_not_silently_ignored()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db); var service = Service(db); var user = Principal(seed.User);
        var first = new CreateSalesOrderFromQuotationCommand(seed.Quotation.Id, new(2026,7,29), null, new Dictionary<Guid,decimal>{{seed.LineOne.Id,2}}, "First", "partial-first");
        Assert.True((await service.CreateFromQuotationAsync(first,user)).Succeeded);
        var second = first with { Quantities = new Dictionary<Guid,decimal>{{seed.LineOne.Id,3}}, Notes="Second", IdempotencyKey="partial-second" };
        Assert.True((await service.CreateFromQuotationAsync(second,user)).Succeeded);
        Assert.Equal(2,await db.SalesOrderQuotations.CountAsync()); Assert.Equal(5,await db.SalesOrderLines.Where(x=>x.QuotationLineId==seed.LineOne.Id).SumAsync(x=>x.Quantity));
        var excessive = first with { Quantities = new Dictionary<Guid,decimal>{{seed.LineOne.Id,1},{seed.LineTwo.Id,1}}, IdempotencyKey="partial-excess" };
        var rejected=await service.CreateFromQuotationAsync(excessive,user);Assert.False(rejected.Succeeded);Assert.Contains("melebihi",string.Join(";",rejected.Errors??[]));Assert.Equal(2,await db.SalesOrders.CountAsync());
    }

    [Fact]
    public async Task Create_retry_rejects_changed_payload_and_accepts_equivalent_decimal_and_calendar_representation()
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);var service=Service(db);var user=Principal(seed.User);
        var command=new CreateSalesOrderFromQuotationCommand(seed.Quotation.Id,new(2026,7,29),null,new Dictionary<Guid,decimal>{{seed.LineOne.Id,1}},"Retry","partial-retry");
        var first=await service.CreateFromQuotationAsync(command,user);Assert.True(first.Succeeded);
        var retry=await service.CreateFromQuotationAsync(command with { OrderDate=new(2026,7,29,12,0,0,DateTimeKind.Utc),Quantities=new Dictionary<Guid,decimal>{{seed.LineOne.Id,1.0000m}} },user);Assert.Equal(first.Id,retry.Id);
        Assert.False((await service.CreateFromQuotationAsync(command with { Notes="Other" },user)).Succeeded);
        Assert.False((await service.CreateFromQuotationAsync(command with { Quantities=new Dictionary<Guid,decimal>{{seed.LineOne.Id,2}} },user)).Succeeded);
        Assert.Single(await db.SalesOrders.ToListAsync());Assert.NotNull((await db.SalesOrders.SingleAsync()).CreateRequestHash);
    }

    [Fact]
    public async Task Pre_migration_document_with_null_hash_can_replay_matching_original_lines()
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);var service=Service(db);var user=Principal(seed.User);
        var legacy=SalesOrder(seed);legacy.IdempotencyKey="legacy-order-retry";db.SalesOrders.Add(legacy);db.SalesOrderLines.Add(SalesOrderLine(legacy,seed.LineOne,1));await db.SaveChangesAsync();
        var command=new CreateSalesOrderFromQuotationCommand(seed.Quotation.Id,legacy.OrderDate,null,new Dictionary<Guid,decimal>{{seed.LineOne.Id,1}},null,legacy.IdempotencyKey);
        Assert.Equal(legacy.Id,(await service.CreateFromQuotationAsync(command,user)).Id);
        Assert.False((await service.CreateFromQuotationAsync(command with { Quantities=new Dictionary<Guid,decimal>{{seed.LineOne.Id,2}} },user)).Succeeded);Assert.Single(await db.SalesOrders.ToListAsync());
    }
}
