using System.Security.Claims;
using Car.Api.Security;
using Car.Infrastructure;
using Car.Infrastructure.Identity;
using Car.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services.AddControllers();
builder.Services.AddCors(options =>
{
    options.AddPolicy("local-ui", policy =>
        policy.WithOrigins("http://localhost:4200", "http://127.0.0.1:4200")
            .AllowAnyHeader()
            .AllowAnyMethod());
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<Car.Api.Security.CarExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddCarInfrastructure(builder.Configuration);
builder.Services.AddScoped<Car.Api.Notifications.ReminderRunner>();
builder.Services.AddHostedService<Car.Api.Notifications.OutboxDispatcher>();
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddSingleton<JwtTokenIssuer>();
var signingKey = new SymmetricSecurityKey(JwtTokenIssuer.KeyBytes(builder.Configuration));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = JwtTokenIssuer.Issuer,
            ValidAudience = JwtTokenIssuer.Audience,
            IssuerSigningKey = signingKey,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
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
if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();
app.UseCors("local-ui");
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

await PrepareDatabaseAsync(app);

app.Run();

static async Task PrepareDatabaseAsync(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    var db = scope.ServiceProvider.GetRequiredService<CarDbContext>();
    if (app.Configuration.GetValue("Database:ApplyMigrationsOnStartup", false))
    {
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (pending.Count > 0)
        {
            logger.LogInformation(
                "Applying {Count} pending migration(s): {Migrations}",
                pending.Count,
                string.Join(", ", pending));
            await db.Database.MigrateAsync();
            logger.LogInformation("Migrations applied.");
        }
    }

    try
    {
        await DemoUserSeeder.SeedAsync(db, app.Configuration["Seed:DemoPassword"], logger);
        var csv = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "..", "data", "car-seed.csv"));
        await CarSeedImporter.ImportAsync(db, csv, logger);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Demo users were not seeded.");
    }
}

public partial class Program;
