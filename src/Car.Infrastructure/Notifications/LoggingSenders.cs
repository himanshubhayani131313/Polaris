using Car.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Car.Infrastructure.Notifications;

public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Email recorded for {Recipient} with subject {Subject}. Azure Communication Services is not configured, so it was not handed to a mailbox.",
            message.To,
            message.Subject);
        return Task.CompletedTask;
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
