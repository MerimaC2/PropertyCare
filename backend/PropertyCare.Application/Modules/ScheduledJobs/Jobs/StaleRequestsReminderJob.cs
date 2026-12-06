using PropertyCare.Application.Abstractions;
using PropertyCare.Domain.Entities.Identity;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Application.Modules.ScheduledJobs.Jobs;

/// <summary>
/// Reminds the administrators about requests still waiting for triage (status NEW) after their
/// priority's SLA has run out - a Critical request after 4 hours, a Low one after 72.
/// </summary>
public sealed class StaleRequestsReminderJob : IScheduledJob
{
    /// <summary>How many request numbers the notification lists before "and N more".</summary>
    private const int ListedInMessage = 5;

    private readonly IAppDbContext _ctx;
    private readonly TimeProvider _clock;

    public StaleRequestsReminderJob(IAppDbContext ctx, TimeProvider clock)
    {
        _ctx = ctx;
        _clock = clock;
    }

    public IReadOnlyCollection<string> JobTypeCodes { get; } = [JobTypeEntity.Codes.StaleRequests];

    public async Task<string> RunAsync(ScheduledJobEntity job, CancellationToken ct)
    {
        var tenantId = job.TenantId;
        var nowUtc = _clock.GetUtcNow().UtcDateTime;

        var staleIds = await _ctx.MaintenanceRequests.AsNoTracking()
            .Where(r => r.TenantId == tenantId
                && !r.IsDeleted
                && r.Status.Abrv == RequestStatusEntity.Codes.New
                && r.CreatedAtUtc.AddHours(r.Priority.SlaHours) < nowUtc)
            .OrderBy(r => r.CreatedAtUtc)
            .Select(r => r.Id)
            .ToListAsync(ct);

        if (staleIds.Count == 0)
            return "No requests are waiting past their SLA.";

        var list = string.Join(", ", staleIds.Take(ListedInMessage).Select(id => $"#{id}"));
        if (staleIds.Count > ListedInMessage)
            list += $" and {staleIds.Count - ListedInMessage} more";

        var adminIds = await _ctx.Users
            .Where(u => u.TenantId == tenantId
                && u.IsActive
                && !u.IsDeleted
                && u.Role.Name == UserRoleEntity.Names.Administrator)
            .Select(u => u.Id)
            .ToListAsync(ct);

        var message = staleIds.Count == 1
            ? $"1 request is still New past its SLA: {list}."
            : $"{staleIds.Count} requests are still New past their SLA: {list}.";

        foreach (var adminId in adminIds)
        {
            _ctx.Notifications.Add(new NotificationEntity
            {
                TenantId = tenantId,
                UserId = adminId,
                Type = NotificationType.General,
                Title = "Requests waiting for triage",
                Message = message
            });
        }

        await _ctx.SaveChangesAsync(ct);

        return $"{message} Notified {adminIds.Count} administrator(s).";
    }
}
