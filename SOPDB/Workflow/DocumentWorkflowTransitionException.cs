namespace SOPDB.Workflow;

/// <summary>A source prerequisite failed; the enclosing workflow command must roll back.</summary>
public sealed class DocumentWorkflowTransitionException(string message) : InvalidOperationException(message);
