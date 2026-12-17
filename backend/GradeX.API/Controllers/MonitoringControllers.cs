using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.Audit;
using GradeX.Application.Features.Dashboard;
using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

[ApiController, Route("api/dashboard"), Produces("application/json")]
public sealed class DashboardController(ISender mediator) : ControllerBase
{
    /// <summary>Summary figures. Null means not visible to the caller, or not tracked until a later phase.</summary>
    [HttpGet, HasPermission(Permissions.DashboardView)]
    public Task<DashboardDto> Get(CancellationToken ct) => mediator.Send(new GetDashboardQuery(), ct);
}

[ApiController, Route("api/audit-logs"), Produces("application/json"), HasPermission(Permissions.AuditLogsView)]
public sealed class AuditLogsController(ISender mediator) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AuditLogDto>> List([FromQuery] GetAuditLogsQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Action codes available as filters.</summary>
    [HttpGet("actions")]
    public IReadOnlyList<string> Actions() => AuditActions.All;
}
