using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using SOP.Localization;

namespace SOP.Tests;

public sealed class UiValidationAdapterTests
{
    [Fact]
    public void Translating_validation_messages_preserves_machine_readable_rules_and_parameters()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("id");
            var provider = new EmptyModelMetadataProvider();
            var metadata = provider.GetMetadataForType(typeof(decimal));
            var attributes = new Dictionary<string, string>();
            var context = new ClientModelValidationContext(new ActionContext(), metadata, provider, attributes);
            var adapters = new UiValidationAttributeAdapterProvider();
            adapters.GetAttributeAdapter(new RangeAttribute(typeof(decimal), "0.01", "1000"), null)!.AddValidation(context);
            Assert.StartsWith("Field ", attributes["data-val-range"]);
            Assert.Equal("0.01", attributes["data-val-range-min"]);
            Assert.Equal("1000", attributes["data-val-range-max"]);
            adapters.GetAttributeAdapter(new RegularExpressionAttribute("true"), null)!.AddValidation(context);
            Assert.Equal("true", attributes["data-val-regex-pattern"]);
            Assert.Equal("true", attributes["data-val"]);
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }
}
