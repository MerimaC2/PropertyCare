using Cronos;

namespace PropertyCare.Infrastructure.Jobs;

/// <summary>Next run of a cron expression, with Cronos (MIT, the parser Hangfire uses).</summary>
public static class CronSchedule
{
    /// <summary>
    /// The first time after <paramref name="fromUtc"/> that matches the expression, read in the local
    /// zone ("0 6 * * 1" is 06:00 Sarajevo time, summer or winter). Null for an invalid expression,
    /// so one bad row cannot stop the scheduler for every other job.
    /// </summary>
    public static DateTime? NextAfter(string expression, DateTime fromUtc, TimeZoneInfo zone)
    {
        try
        {
            return CronExpression.Parse(expression)
                .GetNextOccurrence(DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc), zone);
        }
        catch (CronFormatException)
        {
            return null;
        }
    }
}
