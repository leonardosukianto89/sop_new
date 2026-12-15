using System.Security.Claims;

namespace SOPAPPLICATION.Common;

public sealed record ApplicationCommandContext(
    ClaimsPrincipal Principal,
    string CorrelationId,
    string? IdempotencyKey,
    long? ExpectedVersion);

public sealed record ApplicationCommandError(
    string Code,
    string Message,
    string? Field = null);

public sealed record ApplicationCommandResult<T>(
    bool Succeeded,
    T? Value,
    long? Version,
    IReadOnlyList<ApplicationCommandError> Errors)
{
    public static ApplicationCommandResult<T> Success(T value, long? version = null)
        => new(true, value, version, []);

    public static ApplicationCommandResult<T> Failure(
        string code,
        string message,
        string? field = null,
        long? version = null)
        => new(false, default, version, [new(code, message, field)]);
}

public interface IApplicationCommandHandler<in TCommand, TResult>
{
    Task<ApplicationCommandResult<TResult>> HandleAsync(
        ApplicationCommandContext context,
        TCommand command,
        CancellationToken cancellationToken = default);
}
