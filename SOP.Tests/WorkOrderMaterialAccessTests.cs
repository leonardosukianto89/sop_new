using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Security;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOP.TagHelpers;
using SOPAPPLICATION.Service;
using SOPMODEL.Entities.Service;
using SOPMODEL.Entities.Integration;
using SOPAPPLICATION.Integration;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Fact]
    public async Task Work_order_material_api_cost_access_uses_client_role_even_when_audit_actor_is_administrator()
    {
        await using var db=CreateDatabase();var (seed,unit,line)=await MaterialPostingSeedAsync(db,"Serial","FIFO");
        var role=new ApplicationRole{Id=Guid.NewGuid(),Code="MATERIAL-API",Name="Material API",NormalizedName="MATERIAL API"};db.Roles.Add(role);
        db.RolePermissions.AddRange(new RolePermission{RoleId=role.Id,Resource="WORK_ORDER_LINE_ITEM",Action="CREATE",IsAllowed=true},new RolePermission{RoleId=role.Id,Resource="WORK_ORDER",Action="VIEW",IsAllowed=true});
        var field=new FieldDefinition{Resource="WORK_ORDER_LINE_ITEM",FieldKey="unitCost",Name="Unit Cost",DataType="Number",IsSensitive=true};db.FieldDefinitions.Add(field);
        var access=new RoleFieldAccess{RoleId=role.Id,FieldDefinitionId=field.Id,FormVisible=true,IsReadOnly=true};db.RoleFieldAccesses.Add(access);
        var client=new ApiClient{ClientId="work-material-cost-client",Name="Material cost client",SecretHash="hash",RoleId=role.Id,Status="Active",ValidFrom=DateTime.UtcNow.AddDays(-1),ValidUntil=DateTime.UtcNow.AddDays(1),CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};db.ApiClients.Add(client);
        var parent=await db.WorkOrders.SingleAsync();var draft=new WorkOrder{Number="WO-API-FIELD",ServiceCaseId=parent.ServiceCaseId,BranchId=parent.BranchId,OwnerUserId=seed.User.Id,Subject="API cost field checks",Description="Client role controls cost write",ServiceAddress="Jakarta",Status="Draft",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};db.Add(draft);await db.SaveChangesAsync();
        var principal=new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,seed.User.Id.ToString()),new(ClaimTypes.Name,"Material API actor"),new(IntegrationClaimTypes.ApiClientId,client.Id.ToString()),new(IntegrationClaimTypes.ApiClientKey,client.ClientId)],"ApiClient"));await db.ConfigureRecordScopeAsync(principal);
        var command=new CreateWorkOrderLineItemCommand(draft.Id,seed.Product.Id,"Material","API cost replacement",seed.Product.DefaultUom,1,75);var denied=await AtomicMaterialService(db).CreateAsync(command,principal);Assert.False(denied.Succeeded);Assert.Contains("Field Access",string.Join(";",denied.Errors??[]));
        access.IsReadOnly=false;await db.SaveChangesAsync();var allowed=await AtomicMaterialService(db).CreateAsync(command,principal);Assert.True(allowed.Succeeded,string.Join(";",allowed.Errors??[]));
    }

    [Fact]
    public async Task Work_order_material_planned_cost_field_access_rejects_unauthorized_create_and_price_change()
    {
        await using var db=CreateDatabase();var (seed,unit,existing)=await MaterialPostingSeedAsync(db,"Serial","FIFO");
        var role=new ApplicationRole{Id=Guid.NewGuid(),Code="COST-TECH",Name="Cost field technician",NormalizedName="COST FIELD TECHNICIAN"};seed.User.IsBuiltinAdmin=false;seed.User.PrimaryRoleId=role.Id;db.Roles.Add(role);db.UserRoles.Add(new IdentityUserRole<Guid>{UserId=seed.User.Id,RoleId=role.Id});
        db.RolePermissions.AddRange(new RolePermission{RoleId=role.Id,Resource="WORK_ORDER_LINE_ITEM",Action="CREATE",IsAllowed=true},new RolePermission{RoleId=role.Id,Resource="WORK_ORDER_LINE_ITEM",Action="EDIT",IsAllowed=true},new RolePermission{RoleId=role.Id,Resource="WORK_ORDER",Action="VIEW",IsAllowed=true});
        db.RolePermissions.Add(new RolePermission{RoleId=role.Id,Resource="WORK_ORDER_LINE_ITEM",Action="VIEW",IsAllowed=true});
        foreach(var dimension in new[]{"BRANCH","WAREHOUSE","OWNERSHIP"})db.UserRoleScopePolicies.Add(new UserRoleScopePolicy{UserId=seed.User.Id,RoleId=role.Id,DimensionType=dimension,ScopeMode="ALL"});
        var field=new FieldDefinition{Resource="WORK_ORDER_LINE_ITEM",FieldKey="unitCost",Name="Unit Cost",DataType="Number",IsSensitive=true,IsActive=true,SupportsForm=true,SupportsTable=true};db.FieldDefinitions.Add(field);
        var access=new RoleFieldAccess{RoleId=role.Id,FieldDefinitionId=field.Id,FormVisible=true,TableVisible=true,IsReadOnly=true,CanViewUnmasked=false};db.RoleFieldAccesses.Add(access);
        var parent=await db.WorkOrders.SingleAsync();var draft=new WorkOrder{Number="WO-COST-FIELD",ServiceCaseId=parent.ServiceCaseId,BranchId=parent.BranchId,OwnerUserId=seed.User.Id,Subject="Cost field checks",Description="Respect planned price access",ServiceAddress="Jakarta",Status="Draft",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};db.Add(draft);await db.SaveChangesAsync();var principal=Principal(seed.User);await db.ConfigureRecordScopeAsync(principal);
        var command=new CreateWorkOrderLineItemCommand(draft.Id,seed.Product.Id,"Material","Cost field replacement",seed.Product.DefaultUom,1,75);
        var denied=await AtomicMaterialService(db).CreateAsync(command,principal);Assert.False(denied.Succeeded);Assert.Contains("Field Access",string.Join(";",denied.Errors??[]));
        access.IsReadOnly=false;await db.SaveChangesAsync();var created=await AtomicMaterialService(db).CreateAsync(command,principal);Assert.True(created.Succeeded,string.Join(";",created.Errors??[]));
        var line=await db.WorkOrderLineItems.SingleAsync(x=>x.Id==created.Id);access.IsReadOnly=true;await db.SaveChangesAsync();
        var change=new UpdateWorkOrderLineItemCommand(line.Id,line.ProductId,line.ItemType,"Revised replacement",line.Uom,1,76,line.Version);denied=await AtomicMaterialService(db).UpdateAsync(change,principal);Assert.False(denied.Succeeded);Assert.Equal(75,line.UnitCost);
        var samePrice=await AtomicMaterialService(db).UpdateAsync(change with{UnitCost=75},principal);Assert.True(samePrice.Succeeded,string.Join(";",samePrice.Errors??[]));Assert.Equal(75,line.UnitCost);
    }

    [Theory]
    [InlineData("hidden")]
    [InlineData("masked")]
    [InlineData("unmasked")]
    public async Task Work_order_material_detail_editor_and_audit_apply_cost_field_access(string mode)
    {
        await using var db=CreateDatabase();var (seed,unit,line)=await MaterialPostingSeedAsync(db,"Serial","FIFO");
        line.UnitCost=987654.32m;line.PlannedCost=1975308.64m;var layer=await db.InventoryCostLayers.SingleAsync(x=>x.StockLotSerialId==unit!.Id);layer.UnitCost=654321.99m;await db.SaveChangesAsync();var principal=Principal(seed.User);await db.ConfigureRecordScopeAsync(principal);
        var completed=await AtomicMaterialService(db).ChangeStatusAsync(MaterialCompletion(line,seed,unit),principal);Assert.True(completed.Succeeded,string.Join(";",completed.Errors??[]));
        var keys=new[]{"unitCost","plannedCost","actualCost","materialActualUnitCost"};var rules=keys.ToDictionary(k=>k,k=>new FieldAccessRule(k,true,1,mode!="hidden",1,false,true,mode=="unmasked"));var fields=new MaterialFieldAccess(new(rules));
        var page=new SOP.Pages.WorkOrderLineItems.OverviewModel(db,AtomicMaterialService(db),new PermissionChecker(db),fields){Id=line.Id,PageContext=new PageContext{HttpContext=new DefaultHttpContext{User=principal}}};await page.OnGetAsync();
        var costs=page.Fields.Where(x=>new[]{"Unit Cost","Planned Cost","Actual Cost","Actual Material Unit Cost"}.Contains(x.Label)).ToList();
        Assert.Equal(mode=="hidden"?0:4,costs.Count);Assert.Equal(mode=="unmasked",page.CanEditUnitCost);Assert.Equal(mode=="unmasked"?987654.32m:0,page.EditUnitCost);
        var displayed=string.Join("|",costs.Select(x=>x.Value));if(mode=="unmasked")Assert.Contains(654321.99m.ToString("N2"),displayed);else Assert.DoesNotContain(654321.99m.ToString("N2"),displayed);
        var output=new TagHelperOutput("record-audit-panel",new TagHelperAttributeList(),(_,_)=>Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        await new RecordAuditPanelTagHelper(db,fields){Resource="WORK_ORDER_LINE_ITEM",EntityId=line.Id,ProtectedFieldKeys=string.Join(',',keys),ViewContext=new ViewContext{HttpContext=new DefaultHttpContext{User=principal}}}.ProcessAsync(new(new TagHelperAttributeList(),new Dictionary<object,object>(),Guid.NewGuid().ToString()),output);
        var html=output.Content.GetContent();Assert.Contains("Completed",html);if(mode=="unmasked")Assert.Contains("654321.99",html);else{Assert.DoesNotContain("654321.99",html);Assert.DoesNotContain("987654.32",html);}
        Assert.Contains("654321.99",(await db.AuditLogs.AsNoTracking().SingleAsync(x=>x.Resource=="WORK_ORDER_LINE_ITEM")).AfterJson); // Presentation must never rewrite the persisted audit.
    }

    private sealed class MaterialFieldAccess(FieldAccessPolicy policy):IFieldAccessService
    {
        public Task<FieldAccessPolicy> GetPolicyAsync(ClaimsPrincipal principal,string resource,bool auditUnmasked=false,string? contextEntityId=null,CancellationToken cancellationToken=default)=>Task.FromResult(policy);
        public Task<bool> CanEditAsync(ClaimsPrincipal principal,string resource,string fieldKey,CancellationToken cancellationToken=default)=>Task.FromResult(policy.CanEdit(fieldKey));
    }
}
