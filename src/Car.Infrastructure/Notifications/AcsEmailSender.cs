using Azure;
using Azure.Communication.Email;
using Azure.Identity;
using AppEmail = Car.Application.Abstractions.EmailMessage;

namespace Car.Infrastructure.Notifications;

public sealed class AcsEmailSender : Car.Application.Abstractions.IEmailSender
{
    private readonly EmailClient client;
    private readonly string senderAddress;

    public AcsEmailSender(string endpoint, string senderAddress)
    {
        client = new EmailClient(new Uri(endpoint), new DefaultAzureCredential());
        this.senderAddress = senderAddress;
    }

    public async Task SendAsync(AppEmail message, CancellationToken cancellationToken)
    {
        var content = new EmailContent(message.Subject) { Html = message.HtmlBody };
        var outbound = new EmailMessage(senderAddress, message.To, content);
        var operation = await client.SendAsync(WaitUntil.Completed, outbound, cancellationToken);
        if (operation.Value.Status != EmailSendStatus.Succeeded)
            throw new InvalidOperationException($"Email was not accepted ({operation.Value.Status}).");
    }
}
