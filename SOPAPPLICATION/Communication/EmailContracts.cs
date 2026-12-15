namespace SOPAPPLICATION.Communication;

public sealed record EmailMessage(
    string Recipient,
    string Subject,
    string TextBody,
    string? HtmlBody = null);

public sealed record EmailDeliveryResult(
    bool Succeeded,
    string? ErrorCode = null,
    string Channel = "smtp");

public interface IEmailDelivery
{
    bool IsConfigured { get; }

    string Channel => "smtp";

    Task<EmailDeliveryResult> SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken = default);

    Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default);
}
