using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyCare.Application.Common;
using PropertyCare.Application.Modules.ScheduledJobs.Commands.Run;
using PropertyCare.Application.Modules.ScheduledJobs.Queries.List;
using PropertyCare.Application.Modules.ScheduledJobs.Queries.ListRuns;
using PropertyCare.Domain.Entities.Identity;

namespace PropertyCare.API.Controllers;

/// <summary>Scheduled background jobs: their status, the run log and "Run now" (administrators).</summary>
[ApiController]
[Route("api/scheduled-jobs")]
[Authorize(Roles = UserRoleEntity.Names.Administrator)]
public sealed class ScheduledJobsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<List<ScheduledJobDto>> List(CancellationToken ct)
    {
        return await sender.Send(new ListScheduledJobsQuery(), ct);
    }

    /// <summary>The run log, newest first.</summary>
    [HttpGet("runs")]
    public async Task<PageResult<JobRunDto>> Runs([FromQuery] ListJobRunsQuery query, CancellationToken ct)
    {
        return await sender.Send(query, ct);
    }

    /// <summary>Runs the job now, outside its schedule, and returns the finished run.</summary>
    [HttpPost("{id:int}/run")]
    public async Task<JobRunDto> Run(int id, CancellationToken ct)
    {
        return await sender.Send(new RunScheduledJobCommand { Id = id }, ct);
    }
}
