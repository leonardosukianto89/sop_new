using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using SOP.Localization;

namespace SOP.Tests;

public sealed class UiModelBindingMessageTests
{
    [Theory]
    [InlineData("en", "Currency", "Business Partner", "Full name")]
    [InlineData("id", "Mata Uang", "Mitra Usaha", "Nama lengkap")]
    public void Validation_field_names_are_readable_without_changing_submitted_values(
        string culture, string currency, string partner, string fullName)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            Assert.Equal(currency, UiText.Field("CurrencyId"));
            Assert.Equal(partner, UiText.Field("Input.BusinessPartnerId"));
            Assert.Equal(fullName, UiText.Field("EditFullName"));
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Fact]
    public void Binding_delegates_use_the_current_request_language_and_preserve_the_attempted_value()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            var options = new MvcOptions();
            UiModelBindingMessages.Configure(options);
            var messages = options.ModelBindingMessageProvider;
            const string attempted = "A; {B} <C>&";
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            Assert.Equal("The field Amount must be a number.", messages.ValueMustBeANumberAccessor("Amount"));
            Assert.Equal($"The value '{attempted}' is not valid for Currency.", messages.AttemptedValueIsInvalidAccessor(attempted, "CurrencyId"));
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("id");
            Assert.Equal("Field Jumlah harus berupa angka.", messages.ValueMustBeANumberAccessor("Amount"));
            Assert.Equal($"Nilai '{attempted}' tidak valid untuk Mata Uang.", messages.AttemptedValueIsInvalidAccessor(attempted, "CurrencyId"));
            Assert.Equal("Field harus berupa angka.", messages.NonPropertyValueMustBeANumberAccessor());
            Assert.Equal("Nilai '' tidak valid.", messages.ValueMustNotBeNullAccessor(""));
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Theory]
    [InlineData("The field CurrencyId must be a string with a minimum length of 2 and a maximum length of 10.", "Field Mata Uang harus berupa teks dengan panjang minimum 2 dan maksimum 10.")]
    [InlineData("The field CurrencyId must be a string or array type with a maximum length of '10'.", "Field Mata Uang harus berupa teks atau array dengan panjang maksimum '10'.")]
    [InlineData("The field CurrencyId must be a string or array type with a minimum length of '2'.", "Field Mata Uang harus berupa teks atau array dengan panjang minimum '2'.")]
    [InlineData("The field CurrencyId must match the regular expression '^[A-Z]{3}$'.", "Field Mata Uang harus sesuai pola '^[A-Z]{3}$'.")]
    [InlineData("The value 'not-an-id' is not valid for CurrencyId.", "Nilai 'not-an-id' tidak valid untuk Mata Uang.")]
    public void Framework_validation_translates_labels_but_preserves_rule_parameters(string source, string expected)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("id");
            Assert.Equal(expected, UiText.Message(source));
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }
}
