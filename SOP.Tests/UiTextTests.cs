using System.Globalization;
using SOP.Localization;
using Xunit;

namespace SOP.Tests;

public sealed class UiTextTests
{
    [Theory]
    [InlineData("en", "Create Lead", "Create Lead", "2 selected")]
    [InlineData("id", "Create Lead", "Tambah Lead", "2 dipilih")]
    public void Shared_components_use_the_same_embedded_resources_as_Razor(
        string culture, string key, string expected, string count)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            Assert.Equal(expected, UiText.Get(key));
            Assert.Equal(count, UiText.Get("{0} selected", 2));
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Fact]
    public void Several_command_errors_are_localized_independently_without_losing_details()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            Assert.Equal("No comments; Case not found; SO-2026-0001",
                UiText.Message("Belum ada komentar; Case tidak ditemukan; SO-2026-0001"));
            Assert.Equal("The Name field is required.", UiText.Message("The Name field is required."));
            Assert.Equal("Invalid Count Type or Freeze Policy.", UiText.Message("Count type atau freeze policy tidak valid."));
            Assert.Equal("PT Nusantara Retail; 001/IX/2026", UiText.Message("PT Nusantara Retail; 001/IX/2026"));
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("id");
            Assert.Equal("Field Nama wajib diisi.", UiText.Message("The Name field is required."));
            Assert.Equal("Field Jumlah harus di antara 0.01 dan 1000.", UiText.Message("The field Amount must be between 0.01 and 1000."));
            Assert.Equal("Nilai '' tidak valid.", UiText.Message("The value '' is invalid."));
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Theory]
    [InlineData("en", "WORK ORDER / PERINTAH KERJA", "Work Order")]
    [InlineData("en", "Produk / Deskripsi", "Product / Description")]
    [InlineData("en", "Disetujui oleh", "Approved by")]
    [InlineData("id", "Product / Description", "Produk / Deskripsi")]
    public void Print_aliases_remain_available_when_the_English_key_uses_different_casing(string culture, string key, string expected)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            Assert.Equal(expected, new UiStringLocalizer()[key].Value);
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }
}
