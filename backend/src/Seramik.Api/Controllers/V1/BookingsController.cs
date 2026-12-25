using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Seramik.Application.Modules.Bookings;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1")]
public sealed class BookingsController : ControllerBase
{
    private readonly IBookingService _service;

    public BookingsController(IBookingService service)
    {
        _service = service;
    }

    [HttpGet("locations")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<LocationDto>>> GetLocations(CancellationToken ct)
    {
        return Ok(await _service.GetLocationsAsync(ct));
    }

    [HttpGet("services")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<ServiceSummaryDto>>> GetServices(
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        return Ok(await _service.GetServicesAsync(locale, ct));
    }

    [HttpGet("services/{slug}")]
    [AllowAnonymous]
    public async Task<ActionResult<ServiceDetailDto>> GetServiceBySlug(
        string slug,
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        return Ok(await _service.GetServiceBySlugAsync(slug, locale, ct));
    }

    [HttpGet("services/{id:guid}/sessions")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<ServiceSessionDto>>> GetSessions(
        Guid id,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken ct = default)
    {
        return Ok(await _service.GetSessionsAsync(id, from, to, ct));
    }

    [HttpPost("bookings")]
    [AllowAnonymous]
    [EnableRateLimiting("commerce")]
    public async Task<ActionResult<BookingDto>> CreateBooking(
        [FromBody] CreateBookingRequest request,
        CancellationToken ct)
    {
        var userId = TryGetUserId();
        var booking = await _service.CreateBookingAsync(request, userId, ct);
        return CreatedAtAction(nameof(GetBookingByReference), new { referenceCode = booking.ReferenceCode }, booking);
    }

    [HttpGet("bookings")]
    [Authorize]
    public async Task<ActionResult<IReadOnlyList<BookingDto>>> GetMyBookings(
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        var userId = TryGetUserId() ?? throw new UnauthorizedAccessException("Oturum geçersiz.");
        return Ok(await _service.GetMyBookingsAsync(userId, locale, ct));
    }

    [HttpGet("bookings/{referenceCode}")]
    [AllowAnonymous]
    [EnableRateLimiting("commerce")]
    public async Task<ActionResult<BookingDto>> GetBookingByReference(
        string referenceCode,
        [FromQuery] string? guestEmail,
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        return Ok(await _service.GetBookingByReferenceAsync(referenceCode, TryGetUserId(), guestEmail, locale, ct));
    }

    [HttpPost("bookings/{referenceCode}/cancel")]
    [AllowAnonymous]
    [EnableRateLimiting("commerce")]
    public async Task<ActionResult<BookingDto>> CancelBooking(
        string referenceCode,
        [FromBody] CancelBookingRequest request,
        CancellationToken ct)
    {
        return Ok(await _service.CancelBookingByCustomerAsync(referenceCode, TryGetUserId(), request, ct));
    }

    [HttpGet("bookings/{referenceCode}/ics")]
    [AllowAnonymous]
    public async Task<IActionResult> DownloadIcs(
        string referenceCode,
        [FromQuery] string? guestEmail,
        [FromQuery] string locale = "tr",
        CancellationToken ct = default)
    {
        var ics = await _service.GetBookingIcsAsync(referenceCode, TryGetUserId(), guestEmail, locale, ct);
        return File(System.Text.Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", $"{referenceCode}.ics");
    }

    private Guid? TryGetUserId()
    {
        if (User.Identity?.IsAuthenticated == true &&
            Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            return id;
        }
        return null;
    }
}
