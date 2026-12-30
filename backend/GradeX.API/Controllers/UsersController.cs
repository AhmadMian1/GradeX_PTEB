using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.Audit;
using GradeX.Application.Features.Users;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

[ApiController, Route("api/users"), Produces("application/json")]
public sealed class UsersController(ISender mediator) : ControllerBase
{
    public sealed record UpdateUserRequest(string FullName, string Email, string? PhoneNumber, byte[] RowVersion);
    public sealed record StatusRequest(bool IsActive);
    public sealed record RolesRequest(IReadOnlyList<int> RoleIds);
    public sealed record UserPermissionsRequest(IReadOnlyList<string> Codes);

    /// <summary>Searches users with filters, sorting and paging.</summary>
    [HttpGet, HasPermission(Permissions.UsersView)]
    public Task<PagedResult<UserListItemDto>> List([FromQuery] GetUsersQuery query, CancellationToken ct) => mediator.Send(query, ct);

    [HttpGet("{id:int}"), HasPermission(Permissions.UsersView)]
    public Task<UserDetailDto> Get(int id, CancellationToken ct) => mediator.Send(new GetUserQuery(id), ct);

    /// <summary>Creates a user and returns a temporary password, shown only once.</summary>
    [HttpPost, HasPermission(Permissions.UsersCreate), ProducesResponseType<TemporaryPasswordDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateUserCommand command, CancellationToken ct)
    {
        var result = await mediator.Send(command, ct);
        return CreatedAtAction(nameof(Get), new { id = result.UserId }, result);
    }

    /// <summary>Updates contact details. Send back the rowVersion you loaded; a 409 means someone else saved first.</summary>
    [HttpPut("{id:int}"), HasPermission(Permissions.UsersEdit)]
    public async Task<IActionResult> Update(int id, UpdateUserRequest r, CancellationToken ct)
    {
        await mediator.Send(new UpdateUserCommand(id, r.FullName, r.Email, r.PhoneNumber, r.RowVersion), ct);
        return NoContent();
    }

    /// <summary>Activates or deactivates an account. Deactivating ends its sessions at once.</summary>
    [HttpPut("{id:int}/status"), HasPermission(Permissions.UsersChangeStatus)]
    public async Task<IActionResult> SetStatus(int id, StatusRequest r, CancellationToken ct)
    {
        await mediator.Send(new SetUserStatusCommand(id, r.IsActive), ct);
        return NoContent();
    }

    /// <summary>Clears a lockout caused by failed sign-in attempts.</summary>
    [HttpPost("{id:int}/unlock"), HasPermission(Permissions.UsersChangeStatus)]
    public async Task<IActionResult> Unlock(int id, CancellationToken ct)
    {
        await mediator.Send(new UnlockUserCommand(id), ct);
        return NoContent();
    }

    /// <summary>Replaces the user's roles with the given list.</summary>
    [HttpPut("{id:int}/roles"), HasPermission(Permissions.UsersAssignRoles)]
    public async Task<IActionResult> SetRoles(int id, RolesRequest r, CancellationToken ct)
    {
        await mediator.Send(new SetUserRolesCommand(id, r.RoleIds), ct);
        return NoContent();
    }

    /// <summary>Issues a temporary password, shown only once, and signs the user out everywhere.</summary>
    [HttpPost("{id:int}/reset-password"), HasPermission(Permissions.UsersResetPassword)]
    public Task<TemporaryPasswordDto> ResetPassword(int id, CancellationToken ct) => mediator.Send(new ResetUserPasswordCommand(id), ct);

    /// <summary>Removes the authenticator. The user enrolls again at the next sign-in.</summary>
    [HttpPost("{id:int}/reset-mfa"), HasPermission(Permissions.UsersResetMfa)]
    public async Task<IActionResult> ResetMfa(int id, CancellationToken ct)
    {
        await mediator.Send(new ResetUserMfaCommand(id), ct);
        return NoContent();
    }

    /// <summary>What an Exam Admin may do: the Exam Admin role's permissions, each ticked or not.</summary>
    [HttpGet("{id:int}/permissions"), HasPermission(Permissions.UsersView)]
    public Task<UserPermissionsDto> GetPermissions(int id, CancellationToken ct) => mediator.Send(new GetUserPermissionsQuery(id), ct);

    /// <summary>Replaces what an Exam Admin may do. Super Admin only; approvals and account management can never be given.</summary>
    [HttpPut("{id:int}/permissions"), HasPermission(Permissions.UsersManagePermissions)]
    public async Task<IActionResult> SetPermissions(int id, UserPermissionsRequest r, CancellationToken ct)
    {
        await mediator.Send(new SetUserPermissionsCommand(id, r.Codes), ct);
        return NoContent();
    }

    /// <summary>Deletes an account that never did any work. One with work gets 422 and can only be deactivated.</summary>
    [HttpDelete("{id:int}"), HasPermission(Permissions.UsersDelete)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await mediator.Send(new DeleteUserCommand(id), ct);
        return NoContent();
    }

    /// <summary>Everything the user did, and everything done to the account.</summary>
    [HttpGet("{id:int}/activity"), HasPermission(Permissions.UsersViewActivity)]
    public Task<PagedResult<AuditLogDto>> Activity(int id, int page = 1, int pageSize = 10, CancellationToken ct = default) =>
        mediator.Send(new GetUserActivityQuery(id, page, pageSize), ct);
}
