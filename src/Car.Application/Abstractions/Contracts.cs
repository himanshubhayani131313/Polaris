namespace Car.Application.Abstractions;

public interface IAttachmentStore
{
    Task SaveAsync(string storedName, Stream content, CancellationToken cancellationToken);
    Task<Stream?> OpenReadAsync(string storedName, CancellationToken cancellationToken);
}

public sealed record EmailMessage(string To, string Subject, string HtmlBody);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public sealed record TeamsCard(string Title, string Body);

public interface ITeamsNotifier
{
    Task PostAsync(TeamsCard card, CancellationToken cancellationToken);
}

public interface ICarNumberAllocator
{
    Task<string> NextAsync(CancellationToken cancellationToken);
}

public interface INotificationRedirect
{
    string? RedirectEmail(string originalRecipient);
}

public static class OutboxChannels
{
    public const string Email = "Email";
    public const string Teams = "Teams";
}

public static class NotificationPayload
{
    public static string Create(string carNumber, string title, string severity, string status, DateOnly? dueDate, string whatChanged, string link) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            carNumber,
            title,
            severity,
            status,
            dueDate = dueDate?.ToString("yyyy-MM-dd"),
            whatChanged,
            link
        });
}
