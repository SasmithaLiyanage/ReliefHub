using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReliefHub.Api.Security;
using ReliefHub.Application.DTOs;
using ReliefHub.Application.Services;

namespace ReliefHub.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = Policies.ManageUsers)]
public class UsersController : ControllerBase
{
    private readonly IUserAdminService _svc;
    public UsersController(IUserAdminService svc) => _svc = svc;

    private Guid ActorId => Guid.Parse(User.FindFirst("sub")!.Value);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<ActionResult<List<UserDto>>> List(CancellationToken ct) => Ok(await _svc.ListAsync(ct));

    /// <summary>Create a staff account with any role (admin only).</summary>
    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest req, CancellationToken ct)
        => StatusCode(201, await _svc.CreateAsync(ActorId, req, Ip, ct));

    [HttpPut("{id:guid}/role")]
    public async Task<ActionResult<UserDto>> ChangeRole(Guid id, ChangeRoleRequest req, CancellationToken ct)
        => Ok(await _svc.ChangeRoleAsync(ActorId, id, req.Role, Ip, ct));

    [HttpPut("{id:guid}/active")]
    public async Task<ActionResult<UserDto>> SetActive(Guid id, SetActiveRequest req, CancellationToken ct)
        => Ok(await _svc.SetActiveAsync(ActorId, id, req.IsActive, Ip, ct));
}
