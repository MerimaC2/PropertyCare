using System.Text.Json;
using PropertyCare.Domain.Common;
using PropertyCare.Domain.Entities.Facilities;
using PropertyCare.Domain.Entities.Identity;
using PropertyCare.Domain.Entities.Maintenance;
using PropertyCare.Domain.Entities.System;
using PropertyCare.Infrastructure.Database.Auditing;

namespace PropertyCare.Infrastructure.Database.Seeders;

/// <summary>
/// The first tenant's requests, written as stories: a reporter reports a fault, the administrator
/// assigns it, the technician works on it, people comment. Every step leaves what the real handlers
/// leave behind (status history, notifications, work logs, comments, audit log rows), dated in the
/// past, so every screen and filter has believable data right after the first start.
/// </summary>
public partial class DynamicDataSeeder
{
    /// <summary>Storage subfolder for the seed photos; the same file can serve several requests.</summary>
    private const string SeedImageFolder = "seed";

    private enum StepKind { Assign, Move, Log, Comment }

    private sealed record Step(double AtHours, StepKind Kind, AppUserEntity? User = null, string? Code = null, string? Text = null, int Minutes = 0);

    /// <summary>One request and what happens to it, in hours after it was reported.</summary>
    private sealed record Story(
        AppUserEntity Reporter,
        BuildingEntity Building,
        UnitEntity? Unit,
        AssetEntity? Asset,
        int PriorityId,
        DateTime CreatedAtUtc,
        string Title,
        string Description,
        string[] Photos,
        Step[] Steps,
        bool ByScheduler = false);

    /// <summary>A played story: the saved request, and the audit rows that need its id.</summary>
    private sealed class SeededRequest(Story story, MaintenanceRequestEntity request)
    {
        public Story Story { get; } = story;
        public MaintenanceRequestEntity Request { get; } = request;
        public DateTime? FirstAssignedAtUtc { get; set; }
        public List<Func<AuditLogEntity>> Audit { get; } = [];
    }

    private static Step Assign(double atHours, AppUserEntity technician, string? note = null) => new(atHours, StepKind.Assign, technician, Text: note);
    private static Step Move(double atHours, string statusCode, string? note = null) => new(atHours, StepKind.Move, Code: statusCode, Text: note);
    private static Step Log(double atHours, int minutes, string note) => new(atHours, StepKind.Log, Text: note, Minutes: minutes);
    private static Step Say(double atHours, AppUserEntity user, string text) => new(atHours, StepKind.Comment, user, Text: text);

    // Static lookup ids and names (see StaticDataSeeder).
    private const string InProgress = WorkOrderStatusEntity.Codes.InProgress;
    private const string OnHold = WorkOrderStatusEntity.Codes.OnHold;
    private const string Completed = WorkOrderStatusEntity.Codes.Completed;
    private const string Cancelled = WorkOrderStatusEntity.Codes.Cancelled;

    private static readonly Dictionary<int, string> RequestStatusNames = new()
    {
        [1] = "New", [2] = "Assigned", [3] = "In progress", [4] = "On hold", [5] = "Completed", [6] = "Cancelled"
    };

    private static readonly Dictionary<int, (string Name, int SlaHours)> Priorities = new()
    {
        [1] = ("Low", 72), [2] = ("Medium", 48), [3] = ("High", 24), [4] = ("Critical", 4)
    };

    /// <summary>Work order status code -> (work order status id, name, request status id, terminal).</summary>
    private static readonly Dictionary<string, (int WorkOrderStatusId, string Name, int RequestStatusId, bool IsTerminal)> WorkOrderStatuses = new()
    {
        [WorkOrderStatusEntity.Codes.Assigned] = (1, "Assigned", 2, false),
        [InProgress] = (2, "In progress", 3, false),
        [OnHold] = (3, "On hold", 4, false),
        [Completed] = (4, "Completed", 5, true),
        [Cancelled] = (5, "Cancelled", 6, true)
    };

    /// <summary>Adds the request of a story and everything its steps leave behind (not saved yet).</summary>
    private SeededRequest Play(Story story, AppUserEntity admin, DateTime nowUtc)
    {
        var createdAtUtc = story.CreatedAtUtc;
        var request = new MaintenanceRequestEntity
        {
            TenantId = TenantId,
            Building = story.Building,
            Unit = story.Unit,
            Asset = story.Asset,
            CreatedByUser = story.Reporter,
            PriorityId = story.PriorityId,
            StatusId = 1,
            Title = story.Title,
            Description = story.Description,
            CreatedAtUtc = createdAtUtc
        };
        request.StatusHistory.Add(new RequestStatusHistoryEntity
        {
            FromStatusId = null,
            ToStatusId = 1,
            ChangedByUser = story.Reporter,
            Note = story.ByScheduler ? "Created by the scheduler." : "Request created.",
            CreatedAtUtc = createdAtUtc
        });
        _ctx.MaintenanceRequests.Add(request);

        var seeded = new SeededRequest(story, request);
        seeded.Audit.Add(() => AuditRow(AuditLogEntity.EntityTypes.MaintenanceRequest, request.Id, AuditLogEntity.Actions.Created, story.Reporter, createdAtUtc,
            ("Title", null, story.Title),
            ("Description", null, request.Description),
            ("Building", null, story.Building.Name),
            ("Unit", null, story.Unit?.Label),
            ("Asset", null, story.Asset?.Name),
            ("Priority", null, Priorities[story.PriorityId].Name),
            ("Status", null, "New")));

        if (story.ByScheduler)
            Notify(admin, NotificationType.RequestSubmitted, "Scheduled request created",
                $"\"{story.Title}\" was created by the scheduler and is waiting for triage.", createdAtUtc, nowUtc);
        else
            Notify(story.Reporter, NotificationType.RequestSubmitted, "Request submitted",
                $"Your request \"{story.Title}\" was submitted and is awaiting triage.", createdAtUtc, nowUtc);

        foreach (var photo in story.Photos)
        {
            request.Images.Add(new RequestImageEntity
            {
                FileName = $"{photo}.png",
                ContentType = "image/png",
                RelativePath = $"{SeedImageFolder}/{photo}.png",
                SizeBytes = SeedImageSize(photo),
                CreatedAtUtc = createdAtUtc.AddMinutes(2)
            });
        }

        WorkOrderEntity? workOrder = null;
        var workOrderStatus = WorkOrderStatusEntity.Codes.Assigned;

        foreach (var step in story.Steps)
        {
            var atUtc = createdAtUtc.AddHours(step.AtHours);
            if (atUtc > nowUtc.AddMinutes(-5))
                throw new InvalidOperationException($"Seed story \"{story.Title}\" has a step in the future.");

            switch (step.Kind)
            {
                case StepKind.Assign:
                {
                    var technician = step.User!;
                    var order = workOrder = new WorkOrderEntity
                    {
                        TenantId = TenantId,
                        Request = request,
                        AssignedToUser = technician,
                        StatusId = 1,
                        Note = step.Text,
                        CreatedAtUtc = atUtc
                    };
                    _ctx.WorkOrders.Add(order);
                    seeded.FirstAssignedAtUtc ??= atUtc;

                    request.StatusHistory.Add(new RequestStatusHistoryEntity
                    {
                        FromStatusId = request.StatusId,
                        ToStatusId = 2,
                        ChangedByUser = admin,
                        Note = $"Assigned to {technician.FullName}.",
                        CreatedAtUtc = atUtc
                    });
                    var fromName = RequestStatusNames[request.StatusId];
                    request.StatusId = 2;

                    Notify(story.Reporter, NotificationType.Assigned, "Request assigned",
                        $"\"{story.Title}\" was assigned to {technician.FullName}.", atUtc, nowUtc);
                    Notify(technician, NotificationType.Assigned, "New work order",
                        $"You were assigned \"{story.Title}\".", atUtc, nowUtc);

                    seeded.Audit.Add(() => AuditRow(AuditLogEntity.EntityTypes.WorkOrder, order.Id, AuditLogEntity.Actions.Created, admin, atUtc,
                        ("Request", null, $"#{request.Id} {story.Title}"),
                        ("Technician", null, technician.FullName),
                        ("Status", null, "Assigned"),
                        ("Note", null, step.Text)));
                    seeded.Audit.Add(() => AuditRow(AuditLogEntity.EntityTypes.MaintenanceRequest, request.Id, AuditLogEntity.Actions.Updated, admin, atUtc,
                        ("Status", fromName, "Assigned")));
                    break;
                }

                case StepKind.Move:
                {
                    var order = workOrder!;
                    var technician = order.AssignedToUser;
                    var from = WorkOrderStatuses[workOrderStatus];
                    var to = WorkOrderStatuses[step.Code!];
                    var requestFromName = RequestStatusNames[request.StatusId];

                    order.StatusId = to.WorkOrderStatusId;
                    workOrderStatus = step.Code!;
                    request.StatusHistory.Add(new RequestStatusHistoryEntity
                    {
                        FromStatusId = request.StatusId,
                        ToStatusId = to.RequestStatusId,
                        ChangedByUser = technician,
                        Note = step.Text ?? $"{to.Name} by {technician.FullName}.",
                        CreatedAtUtc = atUtc
                    });
                    request.StatusId = to.RequestStatusId;

                    var isCompleted = step.Code == Completed;
                    var title = $"Request {to.Name.ToLowerInvariant()}";
                    var message = $"\"{story.Title}\" is now {to.Name.ToLowerInvariant()}.";
                    var type = isCompleted ? NotificationType.Completed : NotificationType.General;
                    Notify(story.Reporter, type, title, message, atUtc, nowUtc);
                    if (to.IsTerminal)
                        Notify(admin, type, title, $"{technician.FullName}: {message}", atUtc, nowUtc);

                    seeded.Audit.Add(() => AuditRow(AuditLogEntity.EntityTypes.WorkOrder, order.Id, AuditLogEntity.Actions.Updated, technician, atUtc,
                        ("Status", from.Name, to.Name)));
                    seeded.Audit.Add(() => AuditRow(AuditLogEntity.EntityTypes.MaintenanceRequest, request.Id, AuditLogEntity.Actions.Updated, technician, atUtc,
                        ("Status", requestFromName, RequestStatusNames[to.RequestStatusId])));
                    break;
                }

                case StepKind.Log:
                    _ctx.WorkLogs.Add(new WorkLogEntity
                    {
                        TenantId = TenantId,
                        WorkOrder = workOrder!,
                        Note = step.Text!,
                        MinutesSpent = step.Minutes,
                        CreatedAtUtc = atUtc
                    });
                    break;

                case StepKind.Comment:
                    request.Comments.Add(new RequestCommentEntity
                    {
                        TenantId = TenantId,
                        User = step.User!,
                        Text = step.Text!,
                        CreatedAtUtc = atUtc
                    });
                    break;
            }
        }

        return seeded;
    }

    /// <summary>A notification as the handlers write it; anything older than a day has been read.</summary>
    private void Notify(AppUserEntity user, NotificationType type, string title, string message, DateTime atUtc, DateTime nowUtc)
    {
        _ctx.Notifications.Add(new NotificationEntity
        {
            TenantId = TenantId,
            User = user,
            Type = type,
            Title = title,
            Message = message,
            IsRead = atUtc < nowUtc.AddDays(-1),
            CreatedAtUtc = atUtc
        });
    }

    /// <summary>An audit row in the same shape the automatic audit trail writes.</summary>
    private static AuditLogEntity AuditRow(
        string entityType, int entityId, string action, AppUserEntity user, DateTime atUtc,
        params (string Field, string? From, string? To)[] changes)
    {
        var listed = changes
            .Where(c => !(action == AuditLogEntity.Actions.Created && string.IsNullOrEmpty(c.To)))
            .Select(c => new AuditChange(c.Field, c.From, c.To))
            .ToList();

        return new AuditLogEntity
        {
            TenantId = TenantId,
            User = user,
            EntityType = entityType,
            EntityId = entityId,
            Action = action,
            Changes = JsonSerializer.Serialize(listed, AuditTrail.JsonOptions),
            CreatedAtUtc = atUtc
        };
    }

    /// <summary>
    /// Past runs of the three scheduled jobs: the weekly inspection and the monthly preventive
    /// maintenance each filed a request (their stories), and the daily reminder checked for requests
    /// left in NEW past their SLA every morning of the last few days.
    /// </summary>
    private void AddJobRuns(
        ScheduledJobEntity inspectionJob, SeededRequest inspection,
        ScheduledJobEntity preventiveJob, SeededRequest preventive,
        ScheduledJobEntity reminderJob, IReadOnlyList<SeededRequest> all,
        AppUserEntity admin, DateTime nowUtc)
    {
        foreach (var (job, seeded) in new[] { (inspectionJob, inspection), (preventiveJob, preventive) })
        {
            var startedAtUtc = seeded.Story.CreatedAtUtc;
            AddRun(job, startedAtUtc, $"Created request #{seeded.Request.Id} \"{seeded.Story.Title}\".");
        }

        for (var daysAgo = 3; daysAgo >= 0; daysAgo--)
        {
            // 08:00 in Sarajevo is 07:00 UTC in winter. Today's run only if that time has passed.
            var startedAtUtc = nowUtc.Date.AddDays(-daysAgo).AddHours(7);
            if (startedAtUtc > nowUtc.AddMinutes(-5))
                continue;

            var staleIds = all
                .Where(s => s.Story.CreatedAtUtc < startedAtUtc
                    && s.Story.CreatedAtUtc.AddHours(Priorities[s.Story.PriorityId].SlaHours) < startedAtUtc
                    && (s.FirstAssignedAtUtc is null || s.FirstAssignedAtUtc > startedAtUtc))
                .OrderBy(s => s.Story.CreatedAtUtc)
                .Select(s => s.Request.Id)
                .ToList();

            if (staleIds.Count == 0)
            {
                AddRun(reminderJob, startedAtUtc, "No requests are waiting past their SLA.");
                continue;
            }

            var list = string.Join(", ", staleIds.Select(id => $"#{id}"));
            var message = staleIds.Count == 1
                ? $"1 request is still New past its SLA: {list}."
                : $"{staleIds.Count} requests are still New past their SLA: {list}.";
            Notify(admin, NotificationType.General, "Requests waiting for triage", message, startedAtUtc, nowUtc);
            AddRun(reminderJob, startedAtUtc, $"{message} Notified 1 administrator(s).");
        }
    }

    private void AddRun(ScheduledJobEntity job, DateTime startedAtUtc, string message)
    {
        _ctx.JobRuns.Add(new JobRunEntity
        {
            TenantId = TenantId,
            ScheduledJob = job,
            Trigger = JobRunEntity.Triggers.Schedule,
            StartedAtUtc = startedAtUtc,
            FinishedAtUtc = startedAtUtc.AddSeconds(1),
            Status = JobRunEntity.Statuses.Succeeded,
            Message = message,
            CreatedAtUtc = startedAtUtc
        });
        if (job.LastRunAtUtc is null || job.LastRunAtUtc < startedAtUtc)
            job.LastRunAtUtc = startedAtUtc;
    }

    // --- Seed photos ---
    // The PNGs are embedded in this assembly (Database/Seeders/Images). They are written to the file
    // storage on every start when missing, so a restored database backup shows its photos too.

    private static string SeedImageResource(string name) => $"SeedImages.{name}.png";

    private static long SeedImageSize(string name)
    {
        using var stream = typeof(DynamicDataSeeder).Assembly.GetManifestResourceStream(SeedImageResource(name))
            ?? throw new InvalidOperationException($"Seed image \"{name}\" is not embedded.");
        return stream.Length;
    }

    private async Task EnsureSeedImagesAsync(CancellationToken ct)
    {
        var assembly = typeof(DynamicDataSeeder).Assembly;
        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith("SeedImages.")))
        {
            var fileName = resource["SeedImages.".Length..];
            var relativePath = $"{SeedImageFolder}/{fileName}";

            await using (var existing = _storage.OpenRead(relativePath))
            {
                if (existing is not null)
                    continue;
            }

            await using var content = assembly.GetManifestResourceStream(resource)!;
            await _storage.SaveAtAsync(relativePath, content, ct);
        }
    }
}
