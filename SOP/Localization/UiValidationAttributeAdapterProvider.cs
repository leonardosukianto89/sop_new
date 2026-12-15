using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.Extensions.Localization;

namespace SOP.Localization;

/// <summary>Localizes formatted built-in validation messages in client metadata too.</summary>
public sealed class UiValidationAttributeAdapterProvider : IValidationAttributeAdapterProvider
{
    private readonly ValidationAttributeAdapterProvider inner = new();

    public IAttributeAdapter? GetAttributeAdapter(ValidationAttribute attribute, IStringLocalizer? stringLocalizer)
    {
        var adapter = inner.GetAttributeAdapter(attribute, stringLocalizer);
        return adapter is null ? null : new Adapter(adapter);
    }

    private sealed class Adapter(IAttributeAdapter adapter) : IAttributeAdapter
    {
        private static readonly HashSet<string> MessageAttributes = new(StringComparer.Ordinal)
        {
            "data-val-required", "data-val-range", "data-val-length", "data-val-minlength", "data-val-maxlength",
            "data-val-regex", "data-val-equalto", "data-val-email", "data-val-phone", "data-val-creditcard", "data-val-url"
        };
        public string GetErrorMessage(ModelValidationContextBase validationContext)
            => UiText.Message(adapter.GetErrorMessage(validationContext));

        public void AddValidation(ClientModelValidationContext context)
        {
            adapter.AddValidation(context);
            foreach (var key in context.Attributes.Keys.Where(MessageAttributes.Contains).ToArray())
                context.Attributes[key] = UiText.Message(context.Attributes[key]);
        }
    }
}
