namespace PropertyCare.Infrastructure.Jobs;

/// <summary>Settings of the background scheduler (section "Jobs" in appsettings).</summary>
public sealed class JobsOptions
{
    public const string SectionName = "Jobs";

    /// <summary>Turns the scheduler off; "Run now" still works.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// The scheduler sleeps until the next job is due, but never longer than this, so a job added
    /// or changed directly in the database is still noticed within this time.
    /// </summary>
    public int MaxWaitMinutes { get; init; } = 60;

    /// <summary>A run still marked Running after this long is treated as dead (the app stopped mid-run).</summary>
    public int StuckAfterMinutes { get; init; } = 30;
}
