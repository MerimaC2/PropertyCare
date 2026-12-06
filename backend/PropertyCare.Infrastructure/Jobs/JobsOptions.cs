namespace PropertyCare.Infrastructure.Jobs;

/// <summary>Settings of the background scheduler (section "Jobs" in appsettings).</summary>
public sealed class JobsOptions
{
    public const string SectionName = "Jobs";

    /// <summary>Turns the scheduler off; "Run now" still works.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>How often the scheduler looks for due jobs.</summary>
    public int PollSeconds { get; init; } = 30;

    /// <summary>A run still marked Running after this long is treated as dead (the app stopped mid-run).</summary>
    public int StuckAfterMinutes { get; init; } = 30;
}
