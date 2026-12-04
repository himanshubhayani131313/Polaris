using System.Net;
using System.Text.Json;

namespace Car.Application.Notifications;

public static class EmailBody
{
    public static (string Subject, string Html) FromPayload(string payloadJson, string eventType)
    {
        var number = "";
        var title = "";
        var severity = "";
        var status = "";
        var due = "";
        var changed = "";
        var link = "";
        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            var root = document.RootElement;
            number = Read(root, "carNumber");
            title = Read(root, "title");
            severity = Read(root, "severity");
            status = Read(root, "status");
            due = Read(root, "dueDate");
            changed = Read(root, "whatChanged");
            link = Read(root, "link");
        }
        catch (JsonException)
        {
            number = "";
        }

        var subject = string.IsNullOrWhiteSpace(number) ? $"CAR {eventType}" : $"CAR {number}: {eventType}";
        var href = link.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || link.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? link
            : "";
        var open = href.Length == 0
            ? ""
            : $"<p><a href=\"{WebUtility.HtmlEncode(href)}\">Open this CAR</a></p>";
        var dueText = string.IsNullOrWhiteSpace(due) ? "—" : due;
        var html = $"""
            <p><strong>{Encode(number)}</strong> {Encode(title)}</p>
            <p>Severity: {Encode(severity)}<br>Status: {Encode(status)}<br>Due date: {Encode(dueText)}<br>{Encode(changed)}</p>
            {open}
            """;
        return (subject, html);
    }

    private static string Read(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
