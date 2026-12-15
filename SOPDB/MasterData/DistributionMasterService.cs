using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.MasterData;

public sealed class DistributionMasterService(ApplicationDbContext db, IPermissionChecker permissions, IFieldAccessService fields, AuditService audit) : IDistributionMasterService
{
    public async Task<OperationalMasterResult> UpdateProfileAsync(string type, Guid id, long version, IReadOnlyDictionary<string, string?> values, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (type is not "product" and not "business-partner" and not "sales-invoice") return Fail("Jenis master tidak valid.");
        var resource = type == "product" ? PermissionResources.Product : type == "sales-invoice" ? PermissionResources.SalesInvoice : PermissionResources.BusinessPartner;
        if (!await permissions.HasPermissionAsync(user, resource, PermissionActions.Edit)) return Fail("Akses edit tidak diberikan.");
        using var scope = new RecordCommandScope(db, resource, PermissionActions.Edit);
        object? item = type switch { "product" => await db.Products.SingleOrDefaultAsync(x => x.Id == id, token), "sales-invoice" => await db.SalesInvoices.SingleOrDefaultAsync(x => x.Id == id, token), _ => await db.BusinessPartners.SingleOrDefaultAsync(x => x.Id == id, token) };
        if (item is null) return Fail("Master tidak ditemukan.");
        if (item is SOPMODEL.Entities.Sales.SalesInvoice invoice && invoice.Status != "Draft") return Fail("Referensi hanya dapat diedit saat faktur Draft.");
        var modelType = item.GetType();
        var versionProperty = modelType.GetProperty("Version")!;
        if ((long)versionProperty.GetValue(item)! != version) return Fail("Data sudah berubah. Muat ulang sebelum mengedit.");
        var policy = await fields.GetPolicyAsync(user, resource, cancellationToken: token);
        var specs = DistributionFields.For(type).ToDictionary(x => x.Name, StringComparer.Ordinal);
        var candidate = JsonSerializer.Deserialize(JsonSerializer.Serialize(item, modelType), modelType)!;
        foreach (var (name, raw) in values)
        {
            if (!specs.TryGetValue(name, out var spec)) return Fail("Field tidak dikenal: " + name);
            if (!policy.CanEdit(spec.Key) || spec.Sensitive && !policy.Rules[spec.Key].CanViewUnmasked) return Fail("Akses field tidak diberikan: " + spec.Label);
            var prop = modelType.GetProperty(name)!;
            try { prop.SetValue(candidate, Parse(prop, raw)); }
            catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException) { return Fail("Nilai tidak valid: " + spec.Label); }
        }
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(candidate, new ValidationContext(candidate), errors, true)) return Fail(string.Join("; ", errors.Select(x => x.ErrorMessage)));
        foreach (var spec in specs.Values.Where(x => x.ReferenceKind is not null))
        {
            var reference = modelType.GetProperty(spec.Name)!.GetValue(candidate) as Guid?;
            if (!reference.HasValue) continue;
            var valid = spec.ReferenceKind switch
            {
                "Branch" => await db.Branches.AnyAsync(x => x.Id == reference && x.IsActive, token),
                "Currency" => await db.Currencies.AnyAsync(x => x.Id == reference && x.IsActive && !x.IsDeleted, token),
                "PaymentTerm" => await db.PaymentTerms.AnyAsync(x => x.Id == reference && x.IsActive && !x.IsDeleted, token),
                _ => await db.DistributionReferences.AnyAsync(x => x.Id == reference && x.Kind == spec.ReferenceKind && x.IsActive, token)
            };
            if (!valid) return Fail("Referensi tidak valid: " + spec.Label);
        }
        if (candidate is BusinessPartner bp)
        {
            if (bp.BranchId != ((BusinessPartner)item).BranchId && !await RecordScopeGuard.AllowsAsync(db, user, resource, PermissionActions.Edit, bp.BranchId, token: token)) return Fail("Scope cabang tujuan tidak diberikan.");
            if (bp.CreditLimit < 0 || bp.DefaultDiscountPercent is < 0 or > 100) return Fail("Plafon atau diskon tidak valid.");
            if (bp.EnforceCreditLimit && !bp.CreditLimitCurrencyId.HasValue) return Fail("Mata uang plafon wajib diisi.");
            if (bp.IsBlacklisted && string.IsNullOrWhiteSpace(bp.BlacklistReason)) return Fail("Alasan blacklist wajib diisi.");
            if (bp.CityId.HasValue && bp.ProvinceId.HasValue && !await db.DistributionReferences.AnyAsync(x => x.Id == bp.CityId && x.ParentId == bp.ProvinceId, token)) return Fail("Kota harus berada pada provinsi yang dipilih.");
            if (!string.IsNullOrWhiteSpace(bp.MemberNumber) && await db.BusinessPartners.IgnoreQueryFilters().AnyAsync(x => x.Id != id && x.MemberNumber == bp.MemberNumber, token)) return Fail("Nomor member sudah digunakan.");
        }
        if (candidate is Product product && product.MinimumSellingPrice < 0) return Fail("Harga jual minimum tidak boleh negatif.");
        var before = specs.Values.ToDictionary(x => x.Name, x => x.Sensitive ? "[REDACTED]" : modelType.GetProperty(x.Name)!.GetValue(item));
        foreach (var spec in specs.Values) modelType.GetProperty(spec.Name)!.SetValue(item, modelType.GetProperty(spec.Name)!.GetValue(candidate));
        versionProperty.SetValue(item, version + 1);
        modelType.GetProperty("UpdatedAt")!.SetValue(item, DateTime.UtcNow);
        var after = specs.Values.ToDictionary(x => x.Name, x => x.Sensitive ? "[REDACTED]" : modelType.GetProperty(x.Name)!.GetValue(item));
        await audit.WriteAsync(user, "UPDATE", resource, id.ToString(), "memperbarui profil distribusi.", before, after, cancellationToken: token);
        return OperationalMasterResult.Success(id, (string)(modelType.GetProperty("Code") ?? modelType.GetProperty("Number"))!.GetValue(item)!, version + 1);
    }

    public async Task<OperationalMasterResult> SaveReferenceAsync(Guid? id, long version, string kind, string code, string name, Guid? parentId, Guid? branchId, Guid? userId, Guid? brandId, bool canSell, bool canTransfer, bool active, string? note, ClaimsPrincipal user, CancellationToken token = default)
    {
        var resource = ReferenceResource(kind);
        if (!await permissions.HasPermissionAsync(user, resource, id.HasValue ? PermissionActions.Edit : PermissionActions.Create)) return Fail("Akses referensi tidak diberikan.");
        if (!DistributionReferenceKinds.All.Contains(kind) || string.IsNullOrWhiteSpace(code) || code.Trim().Length > 50 || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200 || note?.Length > 1000) return Fail("Jenis, kode, nama atau catatan tidak valid.");
        code = code.Trim().ToUpperInvariant();
        if (await db.DistributionReferences.AnyAsync(x => x.Kind == kind && x.Code == code && x.Id != id, token)) return Fail("Kode referensi sudah digunakan.");
        var item = id.HasValue ? await db.DistributionReferences.SingleOrDefaultAsync(x => x.Id == id && x.Kind == kind, token) : new DistributionReference { Kind = kind };
        if (item is null) return Fail("Referensi tidak ditemukan.");
        if (id.HasValue && item.Version != version) return Fail("Referensi sudah berubah. Muat ulang.");
        if (id.HasValue && kind == "Condition" && item.CanSell != canSell && await db.StockLotSerials.IgnoreQueryFilters().AnyAsync(x => x.ConditionId == item.Id && x.Quantity > 0, token)) return Fail("Kondisi sedang dipakai unit stok. Buat kondisi baru lalu ubah kondisi unit agar saldo blokir dan histori tetap sesuai.");
        if (parentId.HasValue)
        {
            var parent = await db.DistributionReferences.SingleOrDefaultAsync(x => x.Id == parentId && x.IsActive, token);
            var parentKind = kind == "City" ? "Province" : kind == "Area" ? "City" : kind;
            if (parent is null || parent.Kind != parentKind) return Fail("Induk referensi tidak valid.");
            var visited = new HashSet<Guid> { item.Id };
            while (parent is not null)
            {
                if (!visited.Add(parent.Id)) return Fail("Hierarki referensi membentuk siklus.");
                parent = parent.ParentId.HasValue ? await db.DistributionReferences.SingleOrDefaultAsync(x => x.Id == parent.ParentId, token) : null;
            }
        }
        if (kind == "City" && !parentId.HasValue) return Fail("Kota wajib memiliki provinsi.");
        if (branchId.HasValue && !await db.Branches.AnyAsync(x => x.Id == branchId && x.IsActive, token)) return Fail("Cabang tidak valid.");
        if (branchId.HasValue && !await RecordScopeGuard.AllowsAsync(db, user, resource, id.HasValue ? PermissionActions.Edit : PermissionActions.Create, branchId, token: token)) return Fail("Scope cabang referensi tidak diberikan.");
        if (userId != item.UserId && !await permissions.HasPermissionAsync(user, PermissionResources.User, PermissionActions.View)) return Fail("Akses lookup user tidak diberikan.");
        if (userId.HasValue && !await db.Users.AnyAsync(x => x.Id == userId && !x.IsDeleted, token)) return Fail("User tidak valid.");
        if (brandId.HasValue && !await db.ProductBrands.AnyAsync(x => x.Id == brandId && x.IsActive, token)) return Fail("Merek tidak valid.");
        var before = id.HasValue ? JsonSerializer.Serialize(item) : null;
        item.Code = code; item.Name = name.Trim(); item.ParentId = parentId; item.BranchId = branchId; item.UserId = userId; item.BrandId = brandId;
        item.CanSell = canSell; item.CanTransfer = canTransfer; item.IsActive = active; item.Note = note?.Trim();
        if (id.HasValue) item.Version++; else db.DistributionReferences.Add(item);
        await audit.WriteAsync(user, id.HasValue ? "UPDATE" : "CREATE", resource, item.Id.ToString(), "memperbarui " + DistributionReferenceKinds.Label(kind) + " " + item.Code, before, item, cancellationToken: token);
        return OperationalMasterResult.Success(item.Id, item.Code, item.Version);
    }

    public static string ReferenceResource(string kind) => kind is "Province" or "City" or "Area" or "Salesperson" or "CustomerType" or "CustomerClass" ? PermissionResources.BusinessPartner : PermissionResources.Product;
    private static object? Parse(PropertyInfo property, string? raw)
    {
        raw = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        if (type == typeof(string)) return raw;
        if (raw is null && Nullable.GetUnderlyingType(property.PropertyType) is not null) return null;
        if (type == typeof(Guid)) return Guid.Parse(raw!);
        if (type == typeof(DateOnly)) return DateOnly.ParseExact(raw!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (type == typeof(decimal)) return decimal.Parse(raw!, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        if (type == typeof(bool)) return bool.Parse(raw!);
        throw new FormatException();
    }
    private static OperationalMasterResult Fail(string error) => OperationalMasterResult.Failure(error);
}
