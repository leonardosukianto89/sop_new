using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using SOPDB.Security;

namespace SOP.TagHelpers;

[HtmlTargetElement("record-actions")]
public sealed class RecordActionsTagHelper(
    IPermissionChecker permissionChecker,
    IUrlHelperFactory urlHelperFactory) : TagHelper
{
    [HtmlAttributeName("kind")] public string Kind { get; set; } = string.Empty;
    [HtmlAttributeName("record-id")] public Guid RecordId { get; set; }
    [HtmlAttributeName("return-url")] public string? ReturnUrl { get; set; }
    [HtmlAttributeName("edit-page")] public string? EditPage { get; set; }
    [HtmlAttributeName("edit-route-key")] public string? EditRouteKey { get; set; }
    [HtmlAttributeName("edit-route-value")] public string? EditRouteValue { get; set; }
    [HtmlAttributeName("edit-label")] public string EditLabel { get; set; } = "Edit";
    [HtmlAttributeName("show-delete")] public bool ShowDelete { get; set; } = true;

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override async Task ProcessAsync(
        TagHelperContext context,
        TagHelperOutput output)
    {
        var normalizedKind = Kind.Trim().ToLowerInvariant();
        if (!Resources.TryGetValue(normalizedKind, out var resource) || RecordId == Guid.Empty)
        {
            output.SuppressOutput();
            return;
        }

        var user = ViewContext.HttpContext.User;
        var canEdit = !string.IsNullOrWhiteSpace(EditPage) &&
            await permissionChecker.HasPermissionAsync(user, resource, PermissionActions.Edit);
        var canDelete = await permissionChecker.HasPermissionAsync(
            user,
            resource,
            PermissionActions.Delete);
        if (!canEdit && !canDelete)
        {
            output.SuppressOutput();
            return;
        }

        var url = urlHelperFactory.GetUrlHelper(ViewContext);
        var content = new HtmlContentBuilder();
        if (canEdit)
        {
            var routeValues = new Dictionary<string, object?> { ["id"] = RecordId };
            if (!string.IsNullOrWhiteSpace(EditRouteKey))
                routeValues[EditRouteKey] = EditRouteValue;
            var edit = new TagBuilder("a");
            edit.AddCssClass("btn btn-outline btn-small");
            edit.Attributes["href"] = url.Page(EditPage, routeValues) ?? "#";
            edit.InnerHtml.Append(SOP.Localization.UiText.Get(EditLabel));
            content.AppendHtml(edit);
        }
        if (canDelete && ShowDelete)
        {
            var delete = new TagBuilder("a");
            delete.AddCssClass("btn btn-danger btn-small bulk-row-delete");
            delete.Attributes["href"] = url.Page(
                "/RecordActions/Delete",
                new { kind = normalizedKind, id = RecordId, returnUrl = ReturnUrl }) ?? "#";
            DeleteIconTagHelper.AppendTo(delete);
            content.AppendHtml(delete);
        }

        output.TagName = "div";
        output.Attributes.SetAttribute("class", "record-actions");
        output.Content.SetHtmlContent(content);
    }

    private static readonly IReadOnlyDictionary<string, string> Resources =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["company"] = PermissionResources.Company,
            ["branch"] = PermissionResources.Branch,
            ["warehouse"] = PermissionResources.Warehouse,
            ["department"] = PermissionResources.Department,
            ["business-partner"] = PermissionResources.BusinessPartner,
            ["business-partner-group"] = PermissionResources.BusinessPartnerGroup,
            ["holiday-calendar"] = PermissionResources.HolidayCalendar,
            ["currency"] = PermissionResources.Currency,
            ["bank"] = PermissionResources.Bank,
            ["position"] = PermissionResources.Position,
            ["product"] = PermissionResources.Product,
            ["category"] = PermissionResources.Product,
            ["brand"] = PermissionResources.Product,
            ["product-type"] = PermissionResources.Product,
            ["uom-category"] = PermissionResources.Product,
            ["uom"] = PermissionResources.Product,
            ["exchange-rate"] = PermissionResources.ExchangeRate,
            ["sales-price-list"] = PermissionResources.SalesPriceList,
            ["purchase-price-list"] = PermissionResources.PurchasePriceList,
            ["payment-term"] = PermissionResources.PaymentTerm,
            ["payment-method"] = PermissionResources.PaymentMethod,
            ["finance-account"] = PermissionResources.FinanceAccount,
            ["finance-account-subtype"] = PermissionResources.FinanceAccount,
            ["tax-code"] = PermissionResources.TaxCode,
            ["fiscal-calendar"] = PermissionResources.FiscalPeriod,
            ["adjustment-reason"] = PermissionResources.Inventory,
            ["reorder"] = PermissionResources.Inventory,
            ["workflow"] = PermissionResources.Workflow,
            ["opportunity"] = PermissionResources.Opportunity,
            ["quotation"] = PermissionResources.Quotation,
            ["sales-order"] = PermissionResources.SalesOrder,
            ["sales-invoice"] = PermissionResources.SalesInvoice,
            ["purchase-request"] = PermissionResources.Purchasing,
            ["purchase-order"] = PermissionResources.Purchasing,
            ["goods-receipt"] = PermissionResources.Purchasing,
            ["supplier-invoice"] = PermissionResources.Purchasing,
            ["payment"] = PermissionResources.Payment,
            ["open-item"] = PermissionResources.Payment,
            ["general-journal"] = PermissionResources.GeneralJournal,
            ["reservation"] = PermissionResources.Inventory,
            ["transfer"] = PermissionResources.Inventory,
            ["adjustment"] = PermissionResources.Inventory,
            ["stock-count"] = PermissionResources.Inventory,
            ["task"] = PermissionResources.Task,
            ["form-configuration"] = PermissionResources.FormConfiguration,
            ["report-definition"] = PermissionResources.Reporting,
            ["report-saved-view"] = PermissionResources.Reporting,
            ["report-dashboard"] = PermissionResources.Reporting,
            ["report-schedule"] = PermissionResources.Reporting,
            ["api-client"] = PermissionResources.IntegrationApi,
            ["webhook"] = PermissionResources.IntegrationApi
        };

    internal static bool TryGetResource(string kind, out string resource) =>
        Resources.TryGetValue(kind.Trim().ToLowerInvariant(), out resource!);
}
