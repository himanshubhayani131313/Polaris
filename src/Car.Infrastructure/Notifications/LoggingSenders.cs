using Car.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Mail;

namespace Car.Infrastructure.Notifications;

public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "DEMO EMAIL ONLY (not delivered): To={Recipient}; Subject={Subject}. Configure a real email provider to deliver messages.",
            message.To,
            message.Subject);
        return Task.CompletedTask;
    }
}

public sealed class SmtpEmailSender(IConfiguration configuration, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var host = configuration["Notifications:Email:SmtpHost"];
        var portText = configuration["Notifications:Email:SmtpPort"];
        var fromAddress = configuration["Notifications:Email:FromAddress"];
        var password = configuration["Notifications:Email:Password"];

        if (string.IsNullOrWhiteSpace(host))
            throw new InvalidOperationException("Notifications:Email:SmtpHost is not configured.");
        if (!int.TryParse(portText, out var port))
            throw new InvalidOperationException("Notifications:Email:SmtpPort is not configured.");
        if (string.IsNullOrWhiteSpace(fromAddress))
            throw new InvalidOperationException("Notifications:Email:FromAddress is not configured.");
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Notifications:Email:Password is not configured.");

        using var mail = new MailMessage
        {
            From = new MailAddress(fromAddress),
            Subject = message.Subject,
            Body = message.HtmlBody,
            IsBodyHtml = true
        };
        mail.To.Add(message.To);

        using var smtp = new SmtpClient(host, port)
        {
            EnableSsl = true,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(fromAddress, password)
        };

        await smtp.SendMailAsync(mail, cancellationToken);
        logger.LogInformation("Email sent: To={Recipient}; Subject={Subject}.", message.To, message.Subject);
    }
}

public sealed class LoggingTeamsNotifier(ILogger<LoggingTeamsNotifier> logger) : ITeamsNotifier
{
    public Task PostAsync(TeamsCard card, CancellationToken cancellationToken)
    {
        logger.LogInformation("Teams card queued: {Title}.", card.Title);
        return Task.CompletedTask;
    }
}

public sealed class ConfiguredNotificationRedirect(string? redirectTo) : INotificationRedirect
{
    public string? RedirectEmail(string originalRecipient) =>
        string.IsNullOrWhiteSpace(redirectTo) ? originalRecipient : redirectTo;
}
