using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.MasterData;

public sealed partial class PriceListService
{
    private static readonly JsonSerializerOptions ImportJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public async Task<PriceListImportPreviewResult> PreviewImportAsync(
        ClaimsPrincipal principal,
        string kind,
        Guid priceListVersionId,
        string fileName,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        kind = NormalizeKind(kind) ?? string.Empty;
        if (kind.Length == 0)
        {
            return ImportFailure("Jenis Price List tidak valid.");
        }
        if (!await CanAsync(principal, kind, PermissionActions.Edit))
        {
            return ImportFailure(
                $"Tidak memiliki akses import item {Label(kind)}.");
        }
        if (!await IsDraftVersionAsync(
                kind,
                priceListVersionId,
                cancellationToken))
        {
            return ImportFailure(
                "Import hanya dapat dilakukan pada Draft version.");
        }

        var parsed = await PriceListImportParser.ReadAsync(
            fileName,
            content,
            cancellationToken);
        if (parsed.Error is not null || parsed.Data is null)
        {
            return ImportFailure(
                parsed.Error ?? "File import tidak dapat dibaca.");
        }

        var requiredHeaders = kind == PriceListKinds.Sales
            ? new[] { "productcode", "uomcode", "unitprice" }
            : new[]
            {
                "suppliercode",
                "productcode",
                "uomcode",
                "unitprice"
            };
        var missingHeaders = requiredHeaders
            .Where(required => !HasHeader(parsed.Data.Headers, required))
            .ToArray();
        if (missingHeaders.Length > 0)
        {
            return ImportFailure(
                $"Header wajib belum tersedia: {string.Join(", ", missingHeaders)}.");
        }

        var rows = await ValidateImportRowsAsync(
            kind,
            priceListVersionId,
            parsed.Data.Rows,
            cancellationToken);
        var batch = new PriceListImportBatch
        {
            Kind = kind,
            PriceListVersionId = priceListVersionId,
            FileName = Path.GetFileName(fileName)[..
                Math.Min(Path.GetFileName(fileName).Length, 255)],
            ContentHash = Convert.ToHexString(
                SHA256.HashData(parsed.Bytes)),
            RowsJson = JsonSerializer.Serialize(rows, ImportJsonOptions),
            RowCount = rows.Count,
            ErrorCount = rows.Count(x => x.Errors.Count > 0),
            WarningCount = rows.Sum(x => x.Warnings.Count),
            Status = PriceListImportStatuses.Previewed,
            CreatedBy = RequiredActorId(principal),
            ExpiresAt = DateTime.UtcNow.AddHours(2)
        };
        db.PriceListImportBatches.Add(batch);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "IMPORT_PREVIEW",
            Resource(kind),
            batch.Id.ToString(),
            $"preview import {batch.RowCount} item {Label(kind)}; " +
            $"{batch.ErrorCount} error, {batch.WarningCount} warning.",
            after: new
            {
                batch.Id,
                batch.Kind,
                batch.PriceListVersionId,
                batch.FileName,
                batch.ContentHash,
                batch.RowCount,
                batch.ErrorCount,
                batch.WarningCount,
                batch.ExpiresAt
            },
            cancellationToken: cancellationToken);
        return new PriceListImportPreviewResult(
            true,
            batch.Id,
            batch.Version,
            batch.RowCount,
            batch.ErrorCount,
            batch.WarningCount,
            rows,
            null);
    }

    public async Task<MasterMutationResult> CommitImportAsync(
        ClaimsPrincipal principal,
        Guid importBatchId,
        long expectedVersion,
        bool confirmZeroPrices,
        CancellationToken cancellationToken = default)
    {
        var batch = await db.PriceListImportBatches.SingleOrDefaultAsync(
            x => x.Id == importBatchId,
            cancellationToken);
        if (batch is null)
        {
            return Failure("Preview import tidak ditemukan.");
        }
        var kind = NormalizeKind(batch.Kind);
        if (kind is null)
        {
            return Failure("Jenis Price List pada preview tidak valid.");
        }
        if (!await CanAsync(principal, kind, PermissionActions.Edit))
        {
            return Failure(
                $"Tidak memiliki akses commit import {Label(kind)}.");
        }
        var actorId = RequiredActorId(principal);
        if (batch.CreatedBy != actorId)
        {
            return Failure(
                "Preview import hanya dapat dicommit oleh user pembuat.");
        }
        if (batch.Version != expectedVersion)
        {
            return Stale("Preview import", batch.Version);
        }
        if (batch.Status != PriceListImportStatuses.Previewed)
        {
            return Failure("Preview import sudah diproses.");
        }
        if (batch.ExpiresAt <= DateTime.UtcNow)
        {
            batch.Status = PriceListImportStatuses.Expired;
            batch.Version++;
            await db.SaveChangesAsync(cancellationToken);
            return Failure(
                "Preview import kedaluwarsa. Unggah ulang file untuk validasi terbaru.");
        }
        if (batch.ErrorCount > 0)
        {
            return Failure(
                "Import memiliki error dan tidak dapat dicommit.");
        }

        var rows = JsonSerializer.Deserialize<
                List<PriceListImportRowResult>>(
                batch.RowsJson,
                ImportJsonOptions) ?? [];
        if (rows.Count != batch.RowCount || rows.Count == 0)
        {
            return Failure("Data preview import tidak konsisten.");
        }
        if (rows.Any(x => x.UnitPrice == 0) && !confirmZeroPrices)
        {
            return Failure(
                "Import memiliki harga nol. Konfirmasi harga nol sebelum commit.");
        }
        if (!await IsDraftVersionAsync(
                kind,
                batch.PriceListVersionId,
                cancellationToken))
        {
            return Failure(
                "Version tidak lagi Draft; import dibatalkan tanpa perubahan.");
        }

        var revalidation = await RevalidateImportRowsAsync(
            kind,
            batch.PriceListVersionId,
            rows,
            confirmZeroPrices,
            cancellationToken);
        if (revalidation is not null)
        {
            return Failure(
                $"Commit dibatalkan tanpa perubahan: {revalidation}");
        }

        var now = DateTime.UtcNow;
        if (kind == PriceListKinds.Sales)
        {
            db.SalesPriceListItems.AddRange(rows.Select(row =>
                new SalesPriceListItem
                {
                    SalesPriceListVersionId = batch.PriceListVersionId,
                    ProductId = row.ProductId!.Value,
                    UnitOfMeasureId = row.UnitOfMeasureId!.Value,
                    MinimumQuantity = row.MinimumQuantity!.Value,
                    UnitPrice = row.UnitPrice!.Value,
                    InternalNote = row.InternalNote,
                    CreatedAt = now,
                    CreatedBy = actorId,
                    UpdatedAt = now,
                    UpdatedBy = actorId
                }));
        }
        else
        {
            db.PurchasePriceListItems.AddRange(rows.Select(row =>
                new PurchasePriceListItem
                {
                    PurchasePriceListVersionId = batch.PriceListVersionId,
                    ProductSupplierId = row.ProductSupplierId!.Value,
                    UnitOfMeasureId = row.UnitOfMeasureId!.Value,
                    MinimumQuantity = row.MinimumQuantity!.Value,
                    UnitPrice = row.UnitPrice!.Value,
                    InternalNote = row.InternalNote,
                    CreatedAt = now,
                    CreatedBy = actorId,
                    UpdatedAt = now,
                    UpdatedBy = actorId
                }));
        }
        batch.Status = PriceListImportStatuses.Committed;
        batch.CommittedAt = now;
        batch.CommittedBy = actorId;
        batch.Version++;

        try
        {
            // Seluruh item dan status batch berada dalam satu SaveChanges,
            // sehingga provider relational meng-commit secara atomik.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Failure(
                "Commit import ditolak karena data berubah atau tier duplikat. " +
                "Tidak ada item parsial yang tersimpan.");
        }
        await audit.WriteAsync(
            principal,
            "IMPORT_COMMIT",
            Resource(kind),
            batch.Id.ToString(),
            $"commit atomik {batch.RowCount} item {Label(kind)}.",
            after: new
            {
                batch.Id,
                batch.Kind,
                batch.PriceListVersionId,
                batch.ContentHash,
                batch.RowCount,
                batch.CommittedAt,
                batch.CommittedBy
            },
            cancellationToken: cancellationToken);
        return Success(
            batch.Id,
            $"{batch.RowCount} item",
            batch.Version);
    }

    private async Task<IReadOnlyList<PriceListImportRowResult>>
        ValidateImportRowsAsync(
            string kind,
            Guid versionId,
            IReadOnlyList<PriceListTabularRow> rawRows,
            CancellationToken cancellationToken)
    {
        var productCodes = rawRows
            .Select(x => Value(x.Values, "productcode", "product", "sku"))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim().ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var uomCodes = rawRows
            .Select(x => Value(x.Values, "uomcode", "uom"))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim().ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var supplierCodes = rawRows
            .Select(x => Value(x.Values, "suppliercode", "supplier"))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim().ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var products = (await db.Products.AsNoTracking()
                .Where(x => productCodes.Contains(x.Code))
                .ToListAsync(cancellationToken))
            .ToDictionary(x => x.Code, StringComparer.OrdinalIgnoreCase);
        var units = (await db.UnitsOfMeasure.AsNoTracking()
                .Where(x => uomCodes.Contains(x.Code))
                .ToListAsync(cancellationToken))
            .ToDictionary(x => x.Code, StringComparer.OrdinalIgnoreCase);
        var suppliers = (await db.BusinessPartners.AsNoTracking()
                .Where(x => supplierCodes.Contains(x.Code))
                .ToListAsync(cancellationToken))
            .ToDictionary(x => x.Code, StringComparer.OrdinalIgnoreCase);
        var productIds = products.Values.Select(x => x.Id).ToArray();
        var unitIds = units.Values.Select(x => x.Id).ToArray();
        var productUoms = await db.ProductUoms.AsNoTracking()
            .Where(x =>
                productIds.Contains(x.ProductId) &&
                unitIds.Contains(x.UnitOfMeasureId) &&
                x.IsCurrent &&
                x.IsActive)
            .ToListAsync(cancellationToken);
        var supplierIds = suppliers.Values.Select(x => x.Id).ToArray();
        var productSuppliers = await db.ProductSuppliers.AsNoTracking()
            .Where(x =>
                productIds.Contains(x.ProductId) &&
                supplierIds.Contains(x.BusinessPartnerId) &&
                x.IsActive)
            .ToListAsync(cancellationToken);
        var supplierRelationByKey = productSuppliers
            .GroupBy(x => (x.ProductId, x.BusinessPartnerId))
            .ToDictionary(x => x.Key, x => x.First());

        var existingKeys = kind == PriceListKinds.Sales
            ? (await db.SalesPriceListItems.AsNoTracking()
                .Where(x => x.SalesPriceListVersionId == versionId)
                .Select(x => new
                {
                    x.ProductId,
                    RelatedId = (Guid?)null,
                    x.UnitOfMeasureId,
                    x.MinimumQuantity
                })
                .ToListAsync(cancellationToken))
                .Select(x => ImportKey(
                    x.ProductId,
                    x.RelatedId,
                    x.UnitOfMeasureId,
                    x.MinimumQuantity))
                .ToHashSet(StringComparer.Ordinal)
            : (await db.PurchasePriceListItems.AsNoTracking()
                .Where(x => x.PurchasePriceListVersionId == versionId)
                .Select(x => new
                {
                    ProductId = Guid.Empty,
                    RelatedId = (Guid?)x.ProductSupplierId,
                    x.UnitOfMeasureId,
                    x.MinimumQuantity
                })
                .ToListAsync(cancellationToken))
                .Select(x => ImportKey(
                    x.ProductId,
                    x.RelatedId,
                    x.UnitOfMeasureId,
                    x.MinimumQuantity))
                .ToHashSet(StringComparer.Ordinal);
        var batchKeys = new HashSet<string>(StringComparer.Ordinal);
        var results = new List<PriceListImportRowResult>(rawRows.Count);

        foreach (var rawRow in rawRows)
        {
            var errors = new List<string>();
            var warnings = new List<string>();
            var productCode = NormalizeCode(
                Value(rawRow.Values, "productcode", "product", "sku"));
            var uomCode = NormalizeCode(
                Value(rawRow.Values, "uomcode", "uom"));
            var supplierCode = NormalizeCode(
                Value(rawRow.Values, "suppliercode", "supplier"));
            var note = Limit(
                Value(rawRow.Values, "internalnote", "note", "catatan"),
                1000);
            if (string.IsNullOrWhiteSpace(productCode))
            {
                errors.Add("ProductCode wajib diisi.");
            }
            if (string.IsNullOrWhiteSpace(uomCode))
            {
                errors.Add("UomCode wajib diisi.");
            }
            if (kind == PriceListKinds.Purchase &&
                string.IsNullOrWhiteSpace(supplierCode))
            {
                errors.Add("SupplierCode wajib diisi.");
            }

            products.TryGetValue(
                productCode ?? string.Empty,
                out var product);
            units.TryGetValue(uomCode ?? string.Empty, out var unit);
            suppliers.TryGetValue(
                supplierCode ?? string.Empty,
                out var supplier);
            if (product is null && productCode is not null)
            {
                errors.Add($"Product {productCode} tidak ditemukan.");
            }
            else if (product is not null &&
                (!product.IsActive ||
                 (kind == PriceListKinds.Sales && !product.IsSellable) ||
                 (kind == PriceListKinds.Purchase &&
                    !product.IsPurchasable)))
            {
                errors.Add(
                    $"Product {productCode} tidak aktif/diizinkan untuk {kind}.");
            }
            if (unit is null && uomCode is not null)
            {
                errors.Add($"UOM {uomCode} tidak ditemukan.");
            }
            else if (unit is not null && !unit.IsActive)
            {
                errors.Add($"UOM {uomCode} tidak aktif.");
            }
            if (kind == PriceListKinds.Purchase)
            {
                if (supplier is null && supplierCode is not null)
                {
                    errors.Add($"Supplier {supplierCode} tidak ditemukan.");
                }
                else if (supplier is not null &&
                    (!supplier.IsActive ||
                     supplier.PartnerType is not ("Supplier" or "Both")))
                {
                    errors.Add(
                        $"Business Partner {supplierCode} bukan Supplier aktif.");
                }
            }

            decimal? minimumQuantity = 0m;
            var minimumText = Value(
                rawRow.Values,
                "minimumquantity",
                "minquantity",
                "minqty");
            var parsedMinimum = 0m;
            if (!string.IsNullOrWhiteSpace(minimumText) &&
                !TryDecimal(minimumText, out parsedMinimum))
            {
                minimumQuantity = null;
                errors.Add("MinimumQuantity bukan angka valid.");
            }
            else if (!string.IsNullOrWhiteSpace(minimumText))
            {
                minimumQuantity = parsedMinimum;
            }
            var unitPriceText = Value(
                rawRow.Values,
                "unitprice",
                "price",
                "harga");
            decimal? unitPrice = null;
            if (string.IsNullOrWhiteSpace(unitPriceText) ||
                !TryDecimal(unitPriceText, out var parsedPrice))
            {
                errors.Add("UnitPrice wajib berupa angka valid.");
            }
            else
            {
                unitPrice = parsedPrice;
            }
            if (minimumQuantity.HasValue && minimumQuantity < 0)
            {
                errors.Add("MinimumQuantity tidak boleh negatif.");
            }
            if (unitPrice.HasValue && unitPrice < 0)
            {
                errors.Add("UnitPrice tidak boleh negatif.");
            }
            if (minimumQuantity.HasValue &&
                !HasMaximumScale(minimumQuantity.Value, 6))
            {
                errors.Add("MinimumQuantity maksimal 6 angka desimal.");
            }
            if (unitPrice.HasValue &&
                !HasMaximumScale(unitPrice.Value, 6))
            {
                errors.Add("UnitPrice maksimal 6 angka desimal.");
            }
            if (unitPrice == 0)
            {
                warnings.Add("Harga nol memerlukan konfirmasi saat commit/publish.");
            }

            ProductUom? productUom = null;
            if (product is not null && unit is not null)
            {
                productUom = productUoms.SingleOrDefault(x =>
                    x.ProductId == product.Id &&
                    x.UnitOfMeasureId == unit.Id);
                var processAllowed = kind == PriceListKinds.Sales
                    ? productUom?.IsSalesUom == true
                    : productUom?.IsPurchaseUom == true;
                if (!processAllowed)
                {
                    errors.Add(
                        $"{uomCode} bukan Product UOM {kind} aktif/current untuk {productCode}.");
                }
            }

            ProductSupplier? productSupplier = null;
            if (kind == PriceListKinds.Purchase &&
                product is not null &&
                supplier is not null &&
                !supplierRelationByKey.TryGetValue(
                    (product.Id, supplier.Id),
                    out productSupplier))
            {
                errors.Add(
                    $"Relasi Supplier {supplierCode} dan Product {productCode} tidak ditemukan/aktif.");
            }

            if (minimumQuantity.HasValue &&
                unit is not null &&
                (kind == PriceListKinds.Sales
                    ? product is not null
                    : productSupplier is not null))
            {
                var key = ImportKey(
                    product?.Id ?? Guid.Empty,
                    productSupplier?.Id,
                    unit.Id,
                    minimumQuantity.Value);
                if (!batchKeys.Add(key))
                {
                    errors.Add(
                        "Tier duplikat di dalam file import.");
                }
                if (existingKeys.Contains(key))
                {
                    errors.Add(
                        "Tier sudah ada pada Draft version.");
                }
            }

            results.Add(new PriceListImportRowResult(
                rawRow.RowNumber,
                supplierCode,
                productCode ?? string.Empty,
                uomCode ?? string.Empty,
                minimumQuantity,
                unitPrice,
                note,
                product?.Id,
                productSupplier?.Id,
                unit?.Id,
                errors,
                warnings));
        }
        return results;
    }

    private async Task<string?> RevalidateImportRowsAsync(
        string kind,
        Guid versionId,
        IReadOnlyList<PriceListImportRowResult> rows,
        bool confirmZeroPrices,
        CancellationToken cancellationToken)
    {
        if (rows.Any(x => !x.IsValid ||
            !x.MinimumQuantity.HasValue ||
            !x.UnitPrice.HasValue ||
            !x.UnitOfMeasureId.HasValue))
        {
            return "preview memuat row tidak valid.";
        }
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var numberError = ValidateItemNumbers(
                row.MinimumQuantity!.Value,
                row.UnitPrice!.Value,
                confirmZeroPrices);
            if (numberError is not null)
            {
                return $"row {row.RowNumber}: {numberError}";
            }

            string? relationError;
            if (kind == PriceListKinds.Sales)
            {
                if (!row.ProductId.HasValue)
                {
                    return $"row {row.RowNumber}: Product tidak valid.";
                }
                relationError = await ValidateSalesRelationAsync(
                    row.ProductId.Value,
                    row.UnitOfMeasureId!.Value,
                    cancellationToken);
            }
            else
            {
                if (!row.ProductSupplierId.HasValue)
                {
                    return $"row {row.RowNumber}: Supplier-Product tidak valid.";
                }
                relationError = await ValidatePurchaseRelationAsync(
                    row.ProductSupplierId.Value,
                    row.UnitOfMeasureId!.Value,
                    cancellationToken);
            }
            if (relationError is not null)
            {
                return $"row {row.RowNumber}: {relationError}";
            }
            var key = ImportKey(
                row.ProductId ?? Guid.Empty,
                row.ProductSupplierId,
                row.UnitOfMeasureId!.Value,
                row.MinimumQuantity!.Value);
            if (!keys.Add(key))
            {
                return $"row {row.RowNumber}: tier duplikat.";
            }
        }

        if (kind == PriceListKinds.Sales)
        {
            var existing = await db.SalesPriceListItems.AsNoTracking()
                .Where(x => x.SalesPriceListVersionId == versionId)
                .Select(x => new
                {
                    x.ProductId,
                    x.UnitOfMeasureId,
                    x.MinimumQuantity
                })
                .ToListAsync(cancellationToken);
            if (existing.Any(item => keys.Contains(ImportKey(
                    item.ProductId,
                    null,
                    item.UnitOfMeasureId,
                    item.MinimumQuantity))))
            {
                return "tier sudah ditambahkan setelah preview.";
            }
        }
        else
        {
            var existing = await db.PurchasePriceListItems.AsNoTracking()
                .Where(x => x.PurchasePriceListVersionId == versionId)
                .Select(x => new
                {
                    x.ProductSupplierId,
                    x.UnitOfMeasureId,
                    x.MinimumQuantity
                })
                .ToListAsync(cancellationToken);
            if (existing.Any(item => keys.Contains(ImportKey(
                    Guid.Empty,
                    item.ProductSupplierId,
                    item.UnitOfMeasureId,
                    item.MinimumQuantity))))
            {
                return "tier sudah ditambahkan setelah preview.";
            }
        }
        return null;
    }

    private async Task<bool> IsDraftVersionAsync(
        string kind,
        Guid versionId,
        CancellationToken cancellationToken) =>
        kind == PriceListKinds.Sales
            ? await db.SalesPriceListVersions.AsNoTracking().AnyAsync(
                x => x.Id == versionId &&
                    x.Status == PriceListVersionStatuses.Draft,
                cancellationToken)
            : await db.PurchasePriceListVersions.AsNoTracking().AnyAsync(
                x => x.Id == versionId &&
                    x.Status == PriceListVersionStatuses.Draft,
                cancellationToken);

    private static bool HasHeader(
        IReadOnlyList<string> headers,
        string required) =>
        headers.Contains(required, StringComparer.Ordinal) ||
        required switch
        {
            "productcode" => headers.Contains("product", StringComparer.Ordinal) ||
                headers.Contains("sku", StringComparer.Ordinal),
            "suppliercode" => headers.Contains("supplier", StringComparer.Ordinal),
            "uomcode" => headers.Contains("uom", StringComparer.Ordinal),
            "unitprice" => headers.Contains("price", StringComparer.Ordinal) ||
                headers.Contains("harga", StringComparer.Ordinal),
            _ => false
        };

    private static string? Value(
        IReadOnlyDictionary<string, string> values,
        params string[] names)
    {
        foreach (var name in names)
        {
            if (values.TryGetValue(name, out var value))
            {
                return value;
            }
        }
        return null;
    }

    private static string? NormalizeCode(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed)
            ? null
            : trimmed.ToUpperInvariant();
    }

    private static bool TryDecimal(string value, out decimal result) =>
        decimal.TryParse(
            value,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out result) ||
        decimal.TryParse(
            value,
            NumberStyles.Number,
            CultureInfo.GetCultureInfo("id-ID"),
            out result);

    private static string ImportKey(
        Guid productId,
        Guid? productSupplierId,
        Guid unitOfMeasureId,
        decimal minimumQuantity) =>
        string.Join(
            ":",
            productSupplierId?.ToString("N") ?? productId.ToString("N"),
            unitOfMeasureId.ToString("N"),
            minimumQuantity.ToString(
                "0.######",
                CultureInfo.InvariantCulture));

    private static PriceListImportPreviewResult ImportFailure(
        string error) =>
        new(false, null, null, 0, 0, 0, [], error);
}
