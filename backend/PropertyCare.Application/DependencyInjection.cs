using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using PropertyCare.Application.Common.Behaviors;
using PropertyCare.Application.Modules.ScheduledJobs.Jobs;

namespace PropertyCare.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        // MediatR handlers from the Application layer
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));

        // FluentValidation validators from the Application layer
        services.AddValidatorsFromAssembly(assembly);

        // Pipeline behaviors (validation runs before every handler)
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        services.AddSingleton(TimeProvider.System);

        // The work behind the scheduled job types; the runner picks one by job type code.
        services.AddScoped<IScheduledJob, CreateScheduledRequestJob>();
        services.AddScoped<IScheduledJob, StaleRequestsReminderJob>();

        return services;
    }
}
