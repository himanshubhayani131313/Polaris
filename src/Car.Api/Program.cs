using Car.Api.Security;
using Car.Infrastructure;
using Car.Infrastructure.Identity;
using Car.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddCarInfrastructure(builder.Configuration);
builder.Services.AddScoped<Car.Api.Notifications.ReminderRunner>();
builder.Services.AddHostedService<Car.Api.Notifications.OutboxDispatcher>();
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "Car.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});
builder.Services.AddHealthChecks()
    .AddDbContextCheck<CarDbContext>("database", tags: ["ready"]);

var app = builder.Build();

app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        context.Response.Headers.CacheControl = "no-store";
        return Task.CompletedTask;
    });
    await next();
});
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "CAR v1");
    options.RoutePrefix = "swagger";
    options.DocumentTitle = "CAR API";
    options.UseRequestInterceptor("(req) => { req.headers['X-Requested-With'] = 'CAR'; return req; }");
});
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<CsrfHeaderGate>();
app.UseMiddleware<ApiRoleGate>();

app.MapOpenApi().AllowAnonymous();
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
app.MapControllers();

await SeedDemoUsersAsync(app);

app.Run();

static async Task SeedDemoUsersAsync(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DemoUserSeeder");
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<CarDbContext>();
        await DemoUserSeeder.SeedAsync(db, app.Configuration["Seed:DemoPassword"], logger);
        var csv = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "..", "data", "car-seed.csv"));
        await CarSeedImporter.ImportAsync(db, csv, logger);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Demo users were not seeded. Apply the database migration, then start the API again.");
    }
}

public partial class Program;
