using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sprouty.Api.Services;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace Sprouty.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class DevicesController : ControllerBase
{
    private readonly IDeviceManagementService _deviceManagementService;

    public DevicesController(
        IDeviceManagementService deviceManagementService)
    {
        _deviceManagementService = deviceManagementService;
    }

    [HttpPost("connect/{plantId:guid}")]
    public async Task<IActionResult> ConnectToPlant(
        Guid plantId,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();

        var result = await _deviceManagementService.ConnectPlantAsync(
            plantId,
            userId,
            cancellationToken);

        if (!result.Success)
        {
            return BadRequest(new
            {
                success = false,
                message = result.Message
            });
        }

        return Ok(new
        {
            success = true,
            message = result.Message
        });
    }

    private Guid GetCurrentUserId()
    {
        var userIdClaim =
            User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value;

        if (string.IsNullOrEmpty(userIdClaim) ||
            !Guid.TryParse(userIdClaim, out var userId))
        {
            throw new UnauthorizedAccessException(
                "User ID claim is missing or invalid.");
        }

        return userId;
    }
}
