using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Seramik.Application.Modules.CustomOrders;

namespace Seramik.Api.Controllers.V1;

[ApiController]
[Route("api/v1/custom-orders")]
[Authorize]
public sealed class CustomOrdersController : ControllerBase
{
    private readonly ICustomOrderService _service;

    public CustomOrdersController(ICustomOrderService service)
    {
        _service = service;
    }

    [HttpPost]
    [RequestSizeLimit(55 * 1024 * 1024)]
    [EnableRateLimiting("commerce")]
    public async Task<ActionResult<CustomOrderDetailDto>> Create(
        [FromForm] string description,
        [FromForm] DateOnly? desiredDate,
        [FromForm] decimal? budgetMin,
        [FromForm] decimal? budgetMax,
        [FromForm] string? locale,
        [FromForm] List<IFormFile>? files,
        CancellationToken ct)
    {
        var userId = GetUserId();
        var fileInputs = new List<CustomOrderFileInput>();
        var openedStreams = new List<Stream>();

        try
        {
            if (files is not null)
            {
                foreach (var file in files)
                {
                    var stream = file.OpenReadStream();
                    openedStreams.Add(stream);
                    fileInputs.Add(new CustomOrderFileInput(stream, file.FileName, file.ContentType, file.Length));
                }
            }

            var created = await _service.CreateRequestAsync(
                userId,
                new CreateCustomOrderRequestDto(description, desiredDate, budgetMin, budgetMax, locale ?? "tr"),
                fileInputs,
                ct);

            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        finally
        {
            foreach (var s in openedStreams)
            {
                await s.DisposeAsync();
            }
        }
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CustomOrderSummaryDto>>> GetMyRequests(CancellationToken ct)
    {
        var list = await _service.GetMyRequestsAsync(GetUserId(), ct);
        return Ok(list);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CustomOrderDetailDto>> GetById(Guid id, CancellationToken ct)
    {
        var isAdminOrStaff = User.IsInRole("Admin") || User.IsInRole("Staff");
        var detail = await _service.GetDetailAsync(id, GetUserId(), isAdminOrStaff, ct);
        return Ok(detail);
    }

    [HttpGet("{id:guid}/attachments/{attachmentId:guid}")]
    public async Task<IActionResult> GetAttachment(Guid id, Guid attachmentId, CancellationToken ct)
    {
        var isAdminOrStaff = User.IsInRole("Admin") || User.IsInRole("Staff");
        var (content, contentType, fileName) = await _service.GetAttachmentAsync(id, attachmentId, GetUserId(), isAdminOrStaff, ct);
        Response.Headers.CacheControl = "private, no-store";
        return File(content, contentType, fileName);
    }

    [HttpPost("{id:guid}/quotes/{quoteId:guid}/accept")]
    public async Task<ActionResult<AcceptCustomOrderQuoteResponse>> AcceptQuote(
        Guid id,
        Guid quoteId,
        [FromBody] AcceptCustomOrderQuoteRequest? dto,
        CancellationToken ct)
    {
        var res = await _service.AcceptQuoteAsync(id, quoteId, GetUserId(), dto, ct);
        return Ok(res);
    }

    [HttpPost("{id:guid}/quotes/{quoteId:guid}/reject")]
    public async Task<ActionResult<CustomOrderDetailDto>> RejectQuote(
        Guid id,
        Guid quoteId,
        [FromBody] RejectCustomOrderQuoteRequest? dto,
        CancellationToken ct)
    {
        var res = await _service.RejectQuoteAsync(id, quoteId, GetUserId(), dto?.Reason, ct);
        return Ok(res);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<CustomOrderDetailDto>> Cancel(
        Guid id,
        [FromBody] CancelCustomOrderRequest? dto,
        CancellationToken ct)
    {
        var res = await _service.CancelMyRequestAsync(id, GetUserId(), dto?.Reason, ct);
        return Ok(res);
    }

    private Guid GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var id)
            ? id
            : throw new UnauthorizedAccessException("Oturum geçersiz.");
    }
}
