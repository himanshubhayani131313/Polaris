using Car.Application.Cars;
using Microsoft.AspNetCore.Diagnostics;

namespace Car.Api.Security;

public sealed class CarExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not CarRequestException car)
            return false;

        httpContext.Response.StatusCode = car.StatusCode;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Status = car.StatusCode,
                Title = car.Title,
                Detail = car.Message
            }
        });
    }
}
