namespace SOP.Pages.Workflow;

public sealed record StepEditorView(
    CreateModel.StepInput Step,
    int Index,
    IReadOnlyList<CreateModel.ReferenceOption> Users,
    IReadOnlyList<CreateModel.ReferenceOption> Roles,
    IReadOnlyList<CreateModel.ReferenceOption> Positions);
