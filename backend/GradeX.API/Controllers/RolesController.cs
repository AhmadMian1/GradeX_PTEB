using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.Roles;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

[ApiController, Route("api"), Produces("application/json")]
public sealed class RolesController(ISender mediator) : ControllerBase
{
    public sealed record UpdateRoleRequest(string Name, string? Description, bool IsActive, byte[] RowVersion);
    public sealed record PermissionsRequest(IReadOnlyList<string> Permissions);
    public sealed record CreatedResponse(int Id);

    [HttpGet("roles"), HasPermission(Permissions.RolesView)]
    public Task<PagedResult<RoleListItemDto>> List([FromQuery] GetRolesQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Active roles for filters and pickers.</summary>
    [HttpGet("roles/options"), HasPermission(Permissions.UsersView, Permissions.RolesView)]
    public Task<IReadOnlyList<RoleOptionDto>> Options(CancellationToken ct) => mediator.Send(new GetRoleOptionsQuery(), ct);

    [HttpGet("roles/{id:int}"), HasPermission(Permissions.RolesView)]
    public Task<RoleDetailDto> Get(int id, CancellationToken ct) => mediator.Send(new GetRoleQuery(id), ct);

    [HttpPost("roles"), HasPermission(Permissions.RolesManage), ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateRoleCommand command, CancellationToken ct)
    {
        var id = await mediator.Send(command, ct);
        return CreatedAtAction(nameof(Get), new { id }, new CreatedResponse(id));
    }

    [HttpPut("roles/{id:int}"), HasPermission(Permissions.RolesManage)]
    public async Task<IActionResult> Update(int id, UpdateRoleRequest r, CancellationToken ct)
    {
        await mediator.Send(new UpdateRoleCommand(id, r.Name, r.Description, r.IsActive, r.RowVersion), ct);
        return NoContent();
    }

    /// <summary>Replaces the role's permissions. Takes effect on each holder's next request.</summary>
    [HttpPut("roles/{id:int}/permissions"), HasPermission(Permissions.RolesManagePermissions)]
    public async Task<IActionResult> SetPermissions(int id, PermissionsRequest r, CancellationToken ct)
    {
        await mediator.Send(new SetRolePermissionsCommand(id, r.Permissions), ct);
        return NoContent();
    }

    /// <summary>Every permission the system knows, in display order.</summary>
    [HttpGet("permissions"), HasPermission(Permissions.RolesView)]
    public Task<IReadOnlyList<PermissionDto>> ListPermissions(CancellationToken ct) => mediator.Send(new GetPermissionsQuery(), ct);
}
