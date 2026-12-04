using Car.Application.Abstractions;
using Car.Application.Cars;
using Car.Infrastructure.Attachments;
using Car.Infrastructure.Cars;
using Car.Infrastructure.Identity;
using Car.Infrastructure.Notifications;
using Car.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Car.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddCarInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("CarDb")
            ?? CarDbContextFactory.LocalConnectionString;

        services.AddDbContext<CarDbContext>(options => options.UseSqlServer(connectionString));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ICarNumberAllocator, CarNumberAllocator>();
        services.AddScoped<ICarService, CarService>();
        services.AddSingleton<CarIdempotencyStore>();

        var root = configuration["Attachments:RootPath"];
        if (string.IsNullOrWhiteSpace(root))
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Car", "attachments");
        Directory.CreateDirectory(root);
        services.AddSingleton<IAttachmentStore>(_ => new LocalAttachmentStore(root));

        services.AddSingleton<IEmailSender, LoggingEmailSender>();
        services.AddSingleton<ITeamsNotifier, LoggingTeamsNotifier>();
        services.AddSingleton<INotificationRedirect>(_ => new ConfiguredNotificationRedirect(configuration["Notifications:RedirectAllEmailTo"]));
        return services;
    }
}
