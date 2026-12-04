using Car.Application.Abstractions;
using Car.Infrastructure.Attachments;
using Car.Infrastructure.Identity;
using Car.Infrastructure.Notifications;
using Car.Infrastructure.Persistence;
using Car.Application.Reminders;
using Car.Infrastructure.Reminders;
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

        var root = configuration["Attachments:RootPath"];
        if (string.IsNullOrWhiteSpace(root))
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Car", "attachments");
        Directory.CreateDirectory(root);
        services.AddSingleton<IAttachmentStore>(_ => new LocalAttachmentStore(root));

        var emailProvider = configuration["Notifications:Email:Provider"] ?? "Logging";
        if (string.Equals(emailProvider, "Smtp", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else
            services.AddSingleton<IEmailSender, LoggingEmailSender>();
        services.AddSingleton<ITeamsNotifier, LoggingTeamsNotifier>();
        services.AddSingleton<INotificationRedirect>(_ => new ConfiguredNotificationRedirect(configuration["Notifications:RedirectAllEmailTo"]));

        var reminderProvider = configuration["Reminders:RepositoryProvider"] ?? "InMemory";
        if (string.Equals(reminderProvider, "EF", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IReminderItemRepository, EfReminderItemRepository>();
            services.AddScoped<IUserRoleRepository, EfUserRoleRepository>();
            services.AddScoped<INotificationLogRepository, EfNotificationLogRepository>();
        }
        else
        {
            services.AddSingleton<IReminderItemRepository, InMemoryReminderItemRepository>();
            services.AddSingleton<IUserRoleRepository, InMemoryUserRoleRepository>();
            services.AddSingleton<INotificationLogRepository, InMemoryNotificationLogRepository>();
        }
        services.AddScoped<ReminderService>();
        services.AddHostedService<ReminderBackgroundService>();
        return services;
    }
}
