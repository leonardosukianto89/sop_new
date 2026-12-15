using System.Security.Claims;

namespace SOPAPPLICATION.Demo;

public sealed record DemoStep(string Name, string Resource, string Url, string Role, string Effect);
public sealed record DemoExample(string Number, string Status, string Url);
public sealed record DemoScenario(string Code, string Title, string Description,
    IReadOnlyList<DemoStep> Steps, IReadOnlyList<string> AdditionalCases,
    IReadOnlyList<DemoExample> Examples);
public interface IDemoScenarioService
{
    Task<IReadOnlyList<DemoScenario>> GetAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default);
}
