using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PropertyCare.Application.Abstractions;
using PropertyCare.Domain.Entities.Identity;
using PropertyCare.Infrastructure.Auth;
using PropertyCare.Infrastructure.Database;
using PropertyCare.Infrastructure.Database.Seeders;
using PropertyCare.Infrastructure.Export;
using PropertyCare.Infrastructure.Jobs;
using PropertyCare.Infrastructure.Reports;

namespace PropertyCare.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration config)
    {
        // Database (connection string lives in appsettings.{Environment}.json)
        var connectionString = config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

        services.AddDbContext<DatabaseContext>(options =>
            options.UseSqlServer(
                connectionString,
                sqlOptions => sqlOptions.MigrationsAssembly("PropertyCare.Infrastructure")));

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<DatabaseContext>());

        // JWT settings + token service
        var jwtOptions = config.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
            ?? throw new InvalidOperationException("JWT options are not configured.");
        services.AddSingleton(jwtOptions);
        services.AddScoped<IJwtTokenService, JwtTokenService>();

        // Password hashing (same hasher ASP.NET Core Identity uses)
        services.AddScoped<IPasswordHasher<AppUserEntity>, PasswordHasher<AppUserEntity>>();

        // Demo data seeding
        services.AddScoped<IDatabaseSeeder, DynamicDataSeeder>();

        // PDF reports. QuestPDF is free under its Community license (individuals, students,
        // companies under 1M USD revenue); the license type has to be set before the first document.
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        services.AddSingleton(config.GetSection(ReportOptions.SectionName).Get<ReportOptions>() ?? new ReportOptions());
        services.AddSingleton<IReportPdfRenderer, QuestPdfReportRenderer>();

        // CSV / Excel exports (Excel with ClosedXML, MIT license)
        services.AddSingleton<ITableExportWriter, TableExportWriter>();

        // Background jobs: the scheduler (a hosted service that starts with the API), the runner it
        // shares with "Run now", and the per-scope tenant a job works for.
        services.AddSingleton(config.GetSection(JobsOptions.SectionName).Get<JobsOptions>() ?? new JobsOptions());
        services.AddScoped<JobExecutionContext>();
        services.AddSingleton<ScheduledJobRunner>();
        services.AddSingleton<IScheduledJobRunner>(sp => sp.GetRequiredService<ScheduledJobRunner>());
        services.AddHostedService<JobSchedulerService>();

        return services;
    }
}
