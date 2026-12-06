using PropertyCare.Application.Abstractions;
using PropertyCare.Domain.Entities.Identity;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Domain.Entities.System;

namespace PropertyCare.Application.Modules.ScheduledJobs.Jobs;

/// <summary>
/// Recurring inspection and preventive maintenance: files a new request for the job's building, so
/// it goes through triage and assignment like any other request.
/// </summary>
public sealed class CreateScheduledRequestJob : IScheduledJob
{
    private readonly IAppDbContext _ctx;
    private readonly IAppCurrentUser _currentUser;

    public CreateScheduledRequestJob(IAppDbContext ctx, IAppCurrentUser currentUser)
    {
        _ctx = ctx;
        _currentUser = currentUser;
    }

    public IReadOnlyCollection<string> JobTypeCodes { get; } =
        [JobTypeEntity.Codes.Inspection, JobTypeEntity.Codes.Preventive];

    public async Task<string> RunAsync(ScheduledJobEntity job, CancellationToken ct)
    {
        var tenantId = job.TenantId;

        if (job.Building is null || job.Building.IsDeleted)
            throw new InvalidOperationException("The job has no building, or its building was deleted.");

        // "Run now" files it under the administrator who pressed it; the scheduler has nobody
        // signed in, so the request goes under the tenant's first active administrator.
        var adminIds = await _ctx.Users
            .Where(u => u.TenantId == tenantId
                && u.IsActive
                && !u.IsDeleted
                && u.Role.Name == UserRoleEntity.Names.Administrator)
            .OrderBy(u => u.Id)
            .Select(u => u.Id)
            .ToListAsync(ct);

        var reporterId = _currentUser.UserId
            ?? (adminIds.Count > 0
                ? adminIds[0]
                : throw new InvalidOperationException("The tenant has no active administrator to file the request."));

        var newStatus = await _ctx.RequestStatuses
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && s.Abrv == RequestStatusEntity.Codes.New && !s.IsDeleted, ct)
            ?? throw new InvalidOperationException("The NEW request status is not configured.");

        // Planned work is the least urgent kind: the priority with the longest SLA.
        var priorityId = await _ctx.RequestPriorities
            .Where(p => p.TenantId == tenantId && !p.IsDeleted)
            .OrderByDescending(p => p.SlaHours)
            .Select(p => (int?)p.Id)
            .FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("No request priority is configured.");

        var title = $"{job.JobType.Name}: {job.Building.Name}";
        if (title.Length > MaintenanceRequestEntity.Constraints.TitleMaxLength)
            title = title[..MaintenanceRequestEntity.Constraints.TitleMaxLength];

        var request = new MaintenanceRequestEntity
        {
            TenantId = tenantId,
            BuildingId = job.Building.Id,
            CreatedByUserId = reporterId,
            PriorityId = priorityId,
            StatusId = newStatus.Id,
            Title = title,
            Description = $"Scheduled {job.JobType.Name.ToLowerInvariant()} of {job.Building.Name}. "
                + $"Created automatically by scheduled job #{job.Id} (schedule \"{job.Schedule}\")."
        };
        request.StatusHistory.Add(new RequestStatusHistoryEntity
        {
            FromStatusId = null,
            ToStatusId = newStatus.Id,
            ChangedByUserId = reporterId,
            Note = "Created by the scheduler."
        });
        _ctx.MaintenanceRequests.Add(request);

        foreach (var adminId in adminIds)
        {
            _ctx.Notifications.Add(new NotificationEntity
            {
                TenantId = tenantId,
                UserId = adminId,
                Type = NotificationType.RequestSubmitted,
                Title = "Scheduled request created",
                Message = $"\"{title}\" was created by the scheduler and is waiting for triage."
            });
        }

        await _ctx.SaveChangesAsync(ct);

        return $"Created request #{request.Id} \"{title}\".";
    }
}
