using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seramik.Application.Common.Interfaces;
using Seramik.Application.Modules.Bookings;
using Seramik.Domain.Modules.Bookings;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin,Staff")]
public sealed class AdminBookingsController : ControllerBase
{
    private readonly IAdminBookingService _adminService;
    private readonly IBookingService _bookingService;
    private readonly IAuditLogService _audit;

    public AdminBookingsController(
        IAdminBookingService adminService,
        IBookingService bookingService,
        IAuditLogService audit)
    {
        _adminService = adminService;
        _bookingService = bookingService;
        _audit = audit;
    }

    // Locations
    [HttpGet("locations")]
    public Task<IReadOnlyList<LocationDto>> GetLocations(CancellationToken ct) =>
        _adminService.GetAllLocationsAsync(ct);

    [HttpPost("locations")]
    public async Task<LocationDto> CreateLocation([FromBody] UpsertLocationRequest req, CancellationToken ct)
    {
        var created = await _adminService.CreateLocationAsync(req, ct);
        await _audit.LogAsync("Create", "Location", created.Id.ToString(), null, req, ct);
        return created;
    }

    [HttpPut("locations/{id:guid}")]
    public async Task<LocationDto> UpdateLocation(Guid id, [FromBody] UpsertLocationRequest req, CancellationToken ct)
    {
        var updated = await _adminService.UpdateLocationAsync(id, req, ct);
        await _audit.LogAsync("Update", "Location", id.ToString(), null, req, ct);
        return updated;
    }

    [HttpDelete("locations/{id:guid}")]
    public async Task<IActionResult> DeleteLocation(Guid id, CancellationToken ct)
    {
        await _adminService.DeleteLocationAsync(id, ct);
        await _audit.LogAsync("Delete", "Location", id.ToString(), null, new { deleted = true }, ct);
        return NoContent();
    }

    // Services
    [HttpGet("services")]
    public Task<IReadOnlyList<AdminServiceDetailDto>> GetServices(CancellationToken ct) =>
        _adminService.GetAllServicesAdminAsync(ct);

    [HttpPost("services")]
    public async Task<AdminServiceDetailDto> CreateService([FromBody] UpsertServiceRequest req, CancellationToken ct)
    {
        var created = await _adminService.CreateServiceAsync(req, ct);
        await _audit.LogAsync("Create", "Service", created.Id.ToString(), null, req, ct);
        return created;
    }

    [HttpPut("services/{id:guid}")]
    public async Task<AdminServiceDetailDto> UpdateService(Guid id, [FromBody] UpsertServiceRequest req, CancellationToken ct)
    {
        var updated = await _adminService.UpdateServiceAsync(id, req, ct);
        await _audit.LogAsync("Update", "Service", id.ToString(), null, req, ct);
        return updated;
    }

    [HttpDelete("services/{id:guid}")]
    public async Task<IActionResult> DeleteService(Guid id, CancellationToken ct)
    {
        await _adminService.DeleteServiceAsync(id, ct);
        await _audit.LogAsync("Delete", "Service", id.ToString(), null, new { isDeleted = true }, ct);
        return NoContent();
    }

    // Availability Rules & Exceptions
    [HttpPost("availability-rules")]
    public async Task<AvailabilityRuleDto> CreateRule([FromBody] CreateAvailabilityRuleRequest req, CancellationToken ct)
    {
        var created = await _adminService.CreateRuleAsync(req, ct);
        await _audit.LogAsync("Create", "AvailabilityRule", created.Id.ToString(), null, req, ct);
        return created;
    }

    [HttpDelete("availability-rules/{id:guid}")]
    public async Task<IActionResult> DeleteRule(Guid id, CancellationToken ct)
    {
        await _adminService.DeleteRuleAsync(id, ct);
        await _audit.LogAsync("Delete", "AvailabilityRule", id.ToString(), null, new { deleted = true }, ct);
        return NoContent();
    }

    [HttpPost("availability-exceptions")]
    public async Task<AvailabilityExceptionDto> CreateException([FromBody] CreateAvailabilityExceptionRequest req, CancellationToken ct)
    {
        var created = await _adminService.CreateExceptionAsync(req, ct);
        await _audit.LogAsync("Create", "AvailabilityException", created.Id.ToString(), null, req, ct);
        return created;
    }

    [HttpDelete("availability-exceptions/{id:guid}")]
    public async Task<IActionResult> DeleteException(Guid id, CancellationToken ct)
    {
        await _adminService.DeleteExceptionAsync(id, ct);
        await _audit.LogAsync("Delete", "AvailabilityException", id.ToString(), null, new { deleted = true }, ct);
        return NoContent();
    }

    // Sessions
    [HttpGet("sessions")]
    public Task<IReadOnlyList<ServiceSessionDto>> GetSessions(
        [FromQuery] Guid? serviceId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken ct) =>
        _adminService.GetSessionsAdminAsync(serviceId, from, to, ct);

    [HttpGet("sessions/{id:guid}/bookings")]
    public Task<IReadOnlyList<BookingDto>> GetSessionBookings(Guid id, CancellationToken ct) =>
        _adminService.GetSessionBookingsAsync(id, ct);

    [HttpPost("sessions")]
    public async Task<ServiceSessionDto> CreateCustomSession([FromBody] CreateCustomSessionRequest req, CancellationToken ct)
    {
        var created = await _adminService.CreateCustomSessionAsync(req, ct);
        await _audit.LogAsync("Create", "Session", created.Id.ToString(), null, req, ct);
        return created;
    }

    [HttpPost("sessions/generate")]
    public async Task<ActionResult<object>> GenerateSessions(CancellationToken ct)
    {
        var count = await _bookingService.GenerateUpcomingSessionsAsync(ct);
        await _audit.LogAsync("GenerateSessions", "Session", "batch", null, new { created = count }, ct);
        return Ok(new { created = count });
    }

    [HttpPost("sessions/{id:guid}/cancel")]
    public async Task<IActionResult> CancelSession(Guid id, [FromBody] AdminBookingDecisionRequest? req, CancellationToken ct)
    {
        await _adminService.CancelSessionAsync(id, req?.Reason, GetActorId(), ct);
        await _audit.LogAsync("CancelSession", "Session", id.ToString(), null, req, ct);
        return NoContent();
    }

    // Bookings
    [HttpGet("bookings")]
    public Task<IReadOnlyList<BookingDto>> GetBookings(
        [FromQuery] BookingStatus? status,
        [FromQuery] Guid? serviceId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken ct) =>
        _adminService.GetBookingsAdminAsync(status, serviceId, from, to, ct);

    [HttpPost("bookings/{id:guid}/approve")]
    public async Task<BookingDto> ApproveBooking(Guid id, [FromBody] AdminBookingDecisionRequest? req, CancellationToken ct)
    {
        var res = await _adminService.ApproveBookingAsync(id, GetActorId(), req?.Locale ?? "tr", ct);
        await _audit.LogAsync("Approve", "Booking", id.ToString(), null, new { res.Status }, ct);
        return res;
    }

    [HttpPost("bookings/{id:guid}/reject")]
    public async Task<BookingDto> RejectBooking(Guid id, [FromBody] AdminBookingDecisionRequest? req, CancellationToken ct)
    {
        var res = await _adminService.RejectBookingAsync(id, req?.Reason, GetActorId(), req?.Locale ?? "tr", ct);
        await _audit.LogAsync("Reject", "Booking", id.ToString(), null, new { res.Status, req?.Reason }, ct);
        return res;
    }

    [HttpPost("bookings/{id:guid}/cancel")]
    public async Task<BookingDto> CancelBooking(Guid id, [FromBody] AdminBookingDecisionRequest? req, CancellationToken ct)
    {
        var res = await _adminService.CancelBookingByAdminAsync(id, req?.Reason, GetActorId(), req?.Locale ?? "tr", ct);
        await _audit.LogAsync("Cancel", "Booking", id.ToString(), null, new { res.Status, req?.Reason }, ct);
        return res;
    }

    [HttpPost("bookings/{id:guid}/no-show")]
    public async Task<BookingDto> MarkNoShow(Guid id, CancellationToken ct)
    {
        var res = await _adminService.MarkNoShowAsync(id, GetActorId(), ct);
        await _audit.LogAsync("NoShow", "Booking", id.ToString(), null, new { res.Status }, ct);
        return res;
    }

    [HttpPost("bookings/{id:guid}/complete")]
    public async Task<BookingDto> MarkCompleted(Guid id, CancellationToken ct)
    {
        var res = await _adminService.MarkCompletedAsync(id, GetActorId(), ct);
        await _audit.LogAsync("Complete", "Booking", id.ToString(), null, new { res.Status }, ct);
        return res;
    }

    [HttpPost("bookings/{id:guid}/notes")]
    public async Task<BookingDto> AddNote(Guid id, [FromBody] AddBookingNoteRequest req, CancellationToken ct)
    {
        var res = await _adminService.AddBookingNoteAsync(id, req.Note, ct);
        await _audit.LogAsync("AddNote", "Booking", id.ToString(), null, req, ct);
        return res;
    }

    private Guid GetActorId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id)
            ? id
            : throw new UnauthorizedAccessException("Oturum geçersiz.");
    }
}
