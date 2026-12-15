namespace SOPDB.Finance;

/// <summary>A recoverable posting prerequisite; infrastructure and audit faults remain exceptions.</summary>
public sealed class OperationalPostingException(string message) : InvalidOperationException(message);
