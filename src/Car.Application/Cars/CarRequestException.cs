namespace Car.Application.Cars;

public sealed class CarRequestException(int statusCode, string detail, string? title = null) : Exception(detail)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title ?? detail;
}
