using Microsoft.AspNetCore.Mvc;

namespace SOP.Localization;

public static class UiModelBindingMessages
{
    public static void Configure(MvcOptions options)
    {
        var messages = options.ModelBindingMessageProvider;
        messages.SetValueMustBeANumberAccessor(name => UiText.Get("The field {0} must be a number.", UiText.Field(name)));
        messages.SetNonPropertyValueMustBeANumberAccessor(() => UiText.Get("The field must be a number."));
        messages.SetAttemptedValueIsInvalidAccessor((value, name) => UiText.Get("The value '{0}' is not valid for {1}.", value, UiText.Field(name)));
        messages.SetValueMustNotBeNullAccessor(value => UiText.Get("The value '{0}' is invalid.", value));
    }
}
