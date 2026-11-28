using Common.Contracts.Errors;
using Common.Contracts.Users;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace housing_scheme_tracker_backend.Controllers;

/// <summary>User management for Admins (FSD §10.7). Temporary passwords appear only in these responses.</summary>
[Route($"{RoutePrefix}/users")]
[Authorize(Policy = Policies.RequireAdmin)]
public sealed class UsersController(UserService userService) : BaseApiController
{
    /// <summary>The organisation's users. Removed users are included only when asked for.</summary>
    [HttpGet]
    [ProducesResponseType<UserListResponse>(StatusCodes.Status200OK)]
    public Task<UserListResponse> List([FromQuery] Boolean includeRemoved, CancellationToken cancellationToken) =>
        userService.ListAsync(includeRemoved, cancellationToken);

    /// <summary>Adds a user with a temporary password, valid for 72 hours, shown only in this response.</summary>
    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<TemporaryPasswordResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TemporaryPasswordResponse>> Add(AddUserRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await userService.AddAsync(request, cancellationToken));

    /// <summary>Changes a user's role. The organisation must keep at least one Admin.</summary>
    [HttpPatch("{id:guid}")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public Task<UserResponse> ChangeRole(Guid id, ChangeRoleRequest request, CancellationToken cancellationToken) =>
        userService.ChangeRoleAsync(id, request, cancellationToken);

    /// <summary>Removes a user. They can no longer sign in; their name stays in the history.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<NoContentResult> Remove(Guid id, CancellationToken cancellationToken)
    {
        await userService.RemoveAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Resets a user's password: a new temporary password, and all their sessions end.</summary>
    [HttpPost("{id:guid}/reset-password")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<TemporaryPasswordResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public Task<TemporaryPasswordResponse> ResetPassword(Guid id, CancellationToken cancellationToken) =>
        userService.ResetPasswordAsync(id, cancellationToken);

    /// <summary>Restores a removed user with their previous role and a new temporary password.</summary>
    [HttpPost("{id:guid}/restore")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<TemporaryPasswordResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public Task<TemporaryPasswordResponse> Restore(Guid id, CancellationToken cancellationToken) =>
        userService.RestoreAsync(id, cancellationToken);
}
