using FluentValidation;
using Seramik.Domain.Modules.CustomOrders;

namespace Seramik.Application.Modules.CustomOrders;

public sealed record CustomOrderAttachmentDto(
    Guid Id,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    DateTimeOffset CreatedAt
);

public sealed record CustomOrderQuoteDto(
    Guid Id,
    string QuoteNumber,
    decimal Amount,
    string Currency,
    int EstimatedProductionDays,
    DateTimeOffset ValidUntil,
    string? Note,
    QuoteStatus Status,
    DateTimeOffset CreatedAt
);

public sealed record CustomOrderStatusHistoryDto(
    Guid Id,
    CustomOrderStatus FromStatus,
    CustomOrderStatus ToStatus,
    string? Note,
    Guid? ActorId,
    DateTimeOffset CreatedAt
);

public sealed record CustomOrderSummaryDto(
    Guid Id,
    string RequestNumber,
    CustomOrderStatus Status,
    string DescriptionPreview,
    DateOnly? DesiredDate,
    decimal? BudgetMin,
    decimal? BudgetMax,
    string Currency,
    Guid? LinkedOrderId,
    string? LinkedOrderNumber,
    int AttachmentCount,
    int QuoteCount,
    DateTimeOffset CreatedAt
);

public sealed record CustomOrderDetailDto(
    Guid Id,
    string RequestNumber,
    Guid? UserId,
    string? CustomerEmail,
    string? CustomerName,
    string Description,
    DateOnly? DesiredDate,
    decimal? BudgetMin,
    decimal? BudgetMax,
    string Currency,
    string? AdminNote,
    CustomOrderStatus Status,
    Guid? LinkedOrderId,
    string? LinkedOrderNumber,
    IReadOnlyList<CustomOrderAttachmentDto> Attachments,
    IReadOnlyList<CustomOrderQuoteDto> Quotes,
    IReadOnlyList<CustomOrderStatusHistoryDto> StatusHistory,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt
);

public sealed record CustomOrderFileInput(
    Stream Stream,
    string FileName,
    string ContentType,
    long Length
);

public sealed record CreateCustomOrderRequestDto(
    string Description,
    DateOnly? DesiredDate,
    decimal? BudgetMin,
    decimal? BudgetMax,
    string Locale = "tr"
);

public sealed record AcceptCustomOrderQuoteRequest(
    Guid? ShippingAddressId,
    string Locale = "tr"
);

public sealed record AcceptCustomOrderQuoteResponse(
    Guid RequestId,
    string RequestNumber,
    Guid OrderId,
    string OrderNumber
);

public sealed record RejectCustomOrderQuoteRequest(
    string? Reason
);

public sealed record CancelCustomOrderRequest(
    string? Reason
);

public sealed record CreateCustomOrderQuoteDto(
    decimal Amount,
    int EstimatedProductionDays,
    DateTimeOffset ValidUntil,
    string? Note,
    string Locale = "tr"
);

public sealed record UpdateCustomOrderStatusRequest(
    CustomOrderStatus NewStatus,
    string? Note,
    string Locale = "tr"
);

public sealed record AddCustomOrderAdminNoteRequest(
    string Note
);

public sealed record PagedCustomOrderListDto(
    IReadOnlyList<CustomOrderSummaryDto> Items,
    int TotalCount,
    int Page,
    int PageSize
);

public sealed class CreateCustomOrderQuoteDtoValidator : AbstractValidator<CreateCustomOrderQuoteDto>
{
    public CreateCustomOrderQuoteDtoValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("Teklif tutarı sıfırdan büyük olmalıdır.");
        RuleFor(x => x.EstimatedProductionDays).InclusiveBetween(1, 365);
        RuleFor(x => x.ValidUntil).GreaterThan(_ => DateTimeOffset.UtcNow).WithMessage("Geçerlilik tarihi gelecekte olmalıdır.");
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public sealed class AddCustomOrderAdminNoteRequestValidator : AbstractValidator<AddCustomOrderAdminNoteRequest>
{
    public AddCustomOrderAdminNoteRequestValidator()
    {
        RuleFor(x => x.Note).NotEmpty().MaximumLength(1000);
    }
}

public interface ICustomOrderStateMachine
{
    bool CanTransition(CustomOrderStatus from, CustomOrderStatus to);
    void EnsureValidTransition(CustomOrderStatus from, CustomOrderStatus to);
}

public interface ICustomOrderService
{
    Task<CustomOrderDetailDto> CreateRequestAsync(
        Guid userId,
        CreateCustomOrderRequestDto request,
        IReadOnlyList<CustomOrderFileInput> files,
        CancellationToken ct = default);

    Task<IReadOnlyList<CustomOrderSummaryDto>> GetMyRequestsAsync(
        Guid userId,
        CancellationToken ct = default);

    Task<CustomOrderDetailDto> GetDetailAsync(
        Guid requestId,
        Guid? actorUserId,
        bool isAdminOrStaff,
        CancellationToken ct = default);

    Task<(byte[] Content, string ContentType, string FileName)> GetAttachmentAsync(
        Guid requestId,
        Guid attachmentId,
        Guid? actorUserId,
        bool isAdminOrStaff,
        CancellationToken ct = default);

    Task<AcceptCustomOrderQuoteResponse> AcceptQuoteAsync(
        Guid requestId,
        Guid quoteId,
        Guid userId,
        AcceptCustomOrderQuoteRequest? dto,
        CancellationToken ct = default);

    Task<CustomOrderDetailDto> RejectQuoteAsync(
        Guid requestId,
        Guid quoteId,
        Guid userId,
        string? reason,
        CancellationToken ct = default);

    Task<CustomOrderDetailDto> CancelMyRequestAsync(
        Guid requestId,
        Guid userId,
        string? reason,
        CancellationToken ct = default);

    // Admin/Staff
    Task<PagedCustomOrderListDto> ListAllAsync(
        CustomOrderStatus? status,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<CustomOrderDetailDto> ChangeStatusAsync(
        Guid requestId,
        UpdateCustomOrderStatusRequest dto,
        Guid actorId,
        CancellationToken ct = default);

    Task<CustomOrderDetailDto> CreateOrReviseQuoteAsync(
        Guid requestId,
        CreateCustomOrderQuoteDto dto,
        Guid actorId,
        bool isRevision,
        CancellationToken ct = default);

    Task<CustomOrderDetailDto> AddAdminNoteAsync(
        Guid requestId,
        string note,
        Guid actorId,
        CancellationToken ct = default);

    Task<int> ExpireOverdueQuotesAsync(CancellationToken ct = default);
}
