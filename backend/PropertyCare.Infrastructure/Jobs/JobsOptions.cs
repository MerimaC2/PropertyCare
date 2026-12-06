namespace PropertyCare.Infrastructure.Jobs;

/// <summary>Settings of the background scheduler (section "Jobs" in appsettings).</summary>
public sealed class JobsOptions
{
    public const string SectionName = "Jobs";

    /// <summary>Turns the scheduler off; "Run now" still works.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// How often the scheduler looks for due jobs. A cron schedule can't be finer than a minute,
    /// so once a minute is enough: a job due at 08:00 starts by 08:01.
    /// </summary>
    public int PollSeconds { get; init; } = 60;

    /// <summary>A run still marked Running after this long is treated as dead (the app stopped mid-run).</summary>
    public int StuckAfterMinutes { get; init; } = 30;
}
