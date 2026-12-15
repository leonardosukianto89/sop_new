using System.Globalization;
using SOP.Localization;

namespace SOP.Tests;

public sealed class UiMessageTemplateTests
{
    [Theory]
    [InlineData("en", "Allocation melebihi outstanding Open Item. Sisa 12,500.50.", "Allocation exceeds the open item's outstanding balance. Remaining: 12,500.50.")]
    [InlineData("id", "Allocation exceeds the open item's outstanding balance. Remaining: 12,500.50.", "Allocation melebihi outstanding Open Item. Sisa 12,500.50.")]
    [InlineData("en", "Perubahan status Case Open ke Closed tidak valid.", "Invalid Case status transition from Open to Closed.")]
    [InlineData("en", "VERSION_CONFLICT: Work Order sudah berubah. Version saat ini 42.", "VERSION_CONFLICT: The Work Order changed. Current version: 42.")]
    [InlineData("en", "Setting “Retry; Owner {A} <B>&” berhasil diperbarui.", "Setting “Retry; Owner {A} <B>&” updated.")]
    [InlineData("id", "Setting “Retry; Owner {A} <B>&” updated.", "Setting “Retry; Owner {A} <B>&” berhasil diperbarui.")]
    [InlineData("en", "Component field_total: condition tidak valid: Operator all/any memerlukan array yang tidak kosong.", "Component field_total: invalid condition: The all/any operator requires a non-empty array.")]
    [InlineData("en", "Gagal: VERSION_CONFLICT: Case sudah berubah. Version saat ini 12.", "Failed: VERSION_CONFLICT: The Case changed. Current version: 12.")]
    [InlineData("en", "Tidak memiliki akses menghubungkan Order Delivery dan Goods Issue.", "You do not have permission to link Order Delivery and Goods Issue.")]
    [InlineData("en", "Header wajib belum tersedia: code, currency.", "Required headers are missing: code, currency.")]
    [InlineData("en", "Harga Sales tidak ditemukan untuk SKU PR001, UOM PCS, Price List SPL0001 v2, quantity 5, tanggal 2026-11-04.", "Sales price not found for SKU PR001, UOM PCS, Price List SPL0001 v2, quantity 5, date 2026-11-04.")]
    [InlineData("en", "Currency CUR0001 berhasil diperbarui.", "Currency CUR0001 updated.")]
    [InlineData("en", "Built-in Administrator berhasil login.", "Built-in Administrator signed in.")]
    [InlineData("en", "membuat user Demo; A {B} <C> dengan status Active.", "Created user Demo; A {B} <C> with status Active.")]
    public void Messages_translate_without_rewriting_numbers_ids_status_values_or_user_notes(string culture, string source, string expected)
    {
        var previous = CultureInfo.CurrentUICulture;
        try { CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);Assert.Equal(expected, UiText.Message(source)); }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Fact]
    public void Independent_errors_are_localized_before_they_are_joined()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            Assert.Equal("Invalid requester.; Invalid Payment Method.", UiText.Messages(["Requester tidak valid.", "Payment Method tidak valid."]));
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("id");
            Assert.Equal("Field Nama wajib diisi.; Field Email wajib diisi.",
                UiText.Message("The Name field is required.; The Email field is required."));
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Fact]
    public void Invariant_culture_and_unknown_messages_do_not_require_a_neutral_manifest()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("");
            Assert.Equal("SO-2026-0001", UiText.Get("SO-2026-0001"));
            Assert.Equal("Unknown diagnostic: [x] {y}", UiText.Message("Unknown diagnostic: [x] {y}"));
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }
}
