namespace Car.Application.Notifications;

public sealed class CarLinks(string publicBaseUrl)
{
    private readonly string root = string.IsNullOrWhiteSpace(publicBaseUrl)
        ? "http://localhost:4202"
        : publicBaseUrl.TrimEnd('/');

    public string Car(Guid id) => $"{root}/cars/{id}";

    public string OverdueList() => $"{root}/cars?overdue=yes";
}
