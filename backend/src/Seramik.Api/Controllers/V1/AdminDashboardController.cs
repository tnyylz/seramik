using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seramik.Application.Modules.Admin;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin/dashboard")]
[Authorize(Roles = "Admin,Staff")]
public sealed class AdminDashboardController : ControllerBase
{
    private readonly IAdminDashboardService _dashboardService;

    public AdminDashboardController(IAdminDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet]
    public async Task<ActionResult<AdminDashboardDto>> GetDashboard(CancellationToken ct)
    {
        return Ok(await _dashboardService.GetDashboardAsync(ct));
    }
}
