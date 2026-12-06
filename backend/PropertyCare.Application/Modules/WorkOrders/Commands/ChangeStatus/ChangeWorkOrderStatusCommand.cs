namespace PropertyCare.Application.Modules.WorkOrders.Commands.ChangeStatus;

/// <summary>Technician moves one of their work orders to the next status (start, pause, resume, complete, cancel).</summary>
public sealed class ChangeWorkOrderStatusCommand : IRequest<int>
{
    public int WorkOrderId { get; set; }

    /// <summary>Target status code, one of <c>WorkOrderStatusEntity.Codes</c>.</summary>
    public string StatusCode { get; set; } = null!;

    public string? Note { get; set; }
}
