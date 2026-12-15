using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using SOPAPPLICATION.Communication;

namespace SOPDB.Communication;

public sealed class EmailDeliveryOptions
{
    public const string SectionName = "Email";

    public string Provider { get; set; } = "Smtp";

    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? FromAddress { get; set; }
    public string FromName { get; set; } = "SOP ERP";
}

public sealed class SmtpEmailDelivery(
    IOptions<EmailDeliveryOptions> options) : IEmailDelivery
{
    private readonly EmailDeliveryOptions _options = options.Value;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.Host) &&
        !string.IsNullOrWhiteSpace(_options.FromAddress) &&
        _options.Port is > 0 and <= 65535;

    public async Task<EmailDeliveryResult> SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            return new(false, "EMAIL_NOT_CONFIGURED");
        }

        try
        {
            using var mail = new MailMessage
            {
                From = new MailAddress(
                    _options.FromAddress!, _options.FromName),
                Subject = message.Subject,
                Body = message.HtmlBody ?? message.TextBody,
                IsBodyHtml = message.HtmlBody is not null
            };
            mail.To.Add(new MailAddress(message.Recipient));
            using var smtp = CreateClient();
            await smtp.SendMailAsync(mail, cancellationToken);
            return new(true);
        }
        catch (SmtpException)
        {
            return new(false, "SMTP_DELIVERY_FAILED");
        }
        catch (FormatException)
        {
            return new(false, "EMAIL_ADDRESS_INVALID");
        }
    }

    public async Task<bool> CheckHealthAsync(
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            return false;
        }

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(
                _options.Host!, cancellationToken);
            return addresses.Length > 0;
        }
        catch (Exception exception)
            when (exception is System.Net.Sockets.SocketException
                or OperationCanceledException)
        {
            return false;
        }
    }

    private SmtpClient CreateClient()
    {
        var smtp = new SmtpClient(_options.Host!, _options.Port)
        {
            EnableSsl = _options.UseSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = string.IsNullOrWhiteSpace(_options.Username)
        };
        if (!string.IsNullOrWhiteSpace(_options.Username))
        {
            smtp.Credentials = new NetworkCredential(
                _options.Username, _options.Password);
        }
        return smtp;
    }
}
