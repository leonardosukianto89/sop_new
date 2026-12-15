namespace SOPMODEL.Setup;

public static class SetupWizardModes
{
    public const string Pending = "Pending";
    public const string Production = "Production";
    public const string Demo = "Demo";

    public static bool IsSupported(string? mode) =>
        string.Equals(mode, Production, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(mode, Demo, StringComparison.OrdinalIgnoreCase);

    public static string Normalize(string mode) =>
        string.Equals(mode, Demo, StringComparison.OrdinalIgnoreCase)
            ? Demo
            : Production;
}

public static class SetupWizardSettingKeys
{
    public const string Required = "setup.required";
    public const string Completed = "setup.completed";
    public const string Mode = "setup.mode";
    public const string DemoSeeded = "setup.demo_seeded";
    public const string CompletedAt = "setup.completed_at";
}

public sealed record SetupWizardState(
    bool IsRequired,
    bool IsCompleted,
    string Mode,
    bool DemoSeeded);

public sealed record SetupWizardResult(
    bool Succeeded,
    string? ErrorMessage)
{
    public static SetupWizardResult Success() => new(true, null);

    public static SetupWizardResult Failed(string errorMessage) =>
        new(false, errorMessage);
}
