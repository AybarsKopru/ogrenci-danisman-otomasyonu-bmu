using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentAdvisory.Api.Http;
using StudentAdvisory.Api.Security;
using StudentAdvisory.Application.Common;
using StudentAdvisory.Application.Users;

namespace StudentAdvisory.Api.Controllers;

/// <summary>Kullanıcı hesapları yönetimi (yalnızca Admin).</summary>
[ApiController]
[Route("api/v1/users")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class UsersController(IUserAdminService users) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<UserListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<UserListItemDto>>> List([FromQuery] UserListQuery query, CancellationToken cancellationToken) =>
        Ok(await users.ListAsync(query, cancellationToken));

    /// <summary>Admin veya Okul Yetkilisi hesabı açar; kişiye şifre belirleme bağlantısı gönderilir.</summary>
    [HttpPost]
    [ProducesResponseType<UserListItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserListItemDto>> CreateStaff(CreateStaffUserRequest request, CancellationToken cancellationToken) =>
        this.ToActionResult(await users.CreateStaffAsync(request, cancellationToken));

    /// <summary>Hesabı pasifleştirir: açık oturumları anında kapanır. Aktif öğrencisi olan danışman pasifleştirilemez.</summary>
    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken) =>
        this.ToNoContent(await users.DeactivateAsync(id, cancellationToken));

    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken) =>
        this.ToNoContent(await users.ActivateAsync(id, cancellationToken));

    /// <summary>Kullanıcıya şifre sıfırlama bağlantısı gönderir (Admin şifreyi hiçbir zaman görmez).</summary>
    [HttpPost("{id:guid}/password-reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SendPasswordReset(Guid id, CancellationToken cancellationToken) =>
        this.ToNoContent(await users.SendPasswordResetAsync(id, cancellationToken));
}
