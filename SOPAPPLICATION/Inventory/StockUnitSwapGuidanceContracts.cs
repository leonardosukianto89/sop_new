namespace SOPAPPLICATION.Inventory;

public sealed record StockUnitSwapExample(Guid UnitId, string Serial, string Direction, Guid InvoiceId,
    string InvoiceNumber, DateOnly InvoiceDate, Guid InvoiceLineId);
