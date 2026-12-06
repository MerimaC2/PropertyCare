namespace PropertyCare.Domain.Entities.Maintenance;

/// <summary>
/// Allowed work order status changes. Anything not listed here is rejected,
/// so a closed order can never be reopened and a step can never be skipped.
/// </summary>
public static class WorkOrderStatusTransitions
{
    private static readonly Dictionary<string, string[]> Allowed = new()
    {
        [WorkOrderStatusEntity.Codes.Assigned] =
            [WorkOrderStatusEntity.Codes.InProgress],
        [WorkOrderStatusEntity.Codes.InProgress] =
            [WorkOrderStatusEntity.Codes.OnHold, WorkOrderStatusEntity.Codes.Completed],
        [WorkOrderStatusEntity.Codes.OnHold] =
            [WorkOrderStatusEntity.Codes.InProgress, WorkOrderStatusEntity.Codes.Cancelled]
    };

    public static IReadOnlyList<string> NextFrom(string fromCode)
        => Allowed.TryGetValue(fromCode, out var next) ? next : [];

    public static bool IsAllowed(string fromCode, string toCode)
        => NextFrom(fromCode).Contains(toCode);
}
