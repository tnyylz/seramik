using System.Net;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Seramik.Application.Modules.Bookings;
using Seramik.Domain.Modules.Bookings;
using Seramik.Domain.Modules.Notifications;
using Seramik.Domain.Modules.Payments;
using Seramik.Infrastructure.Persistence;

namespace Seramik.Infrastructure.Modules.Bookings;

public sealed class BookingService : IBookingService, IAdminBookingService
{
    private static readonly TimeZoneInfo IstanbulTz = ResolveIstanbulTimeZone();

    private readonly AppDbContext _db;

    public BookingService(AppDbContext db)
    {
        _db = db;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Public Query Endpoints
    // ─────────────────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<LocationDto>> GetLocationsAsync(CancellationToken ct = default)
    {
        return await _db.Locations
            .AsNoTracking()
            .Where(l => l.IsActive)
            .OrderBy(l => l.Name)
            .Select(l => new LocationDto(l.Id, l.Name, l.Address, l.City, l.IsActive))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ServiceSummaryDto>> GetServicesAsync(string locale = "tr", CancellationToken ct = default)
    {
        var loc = NormalizeLocale(locale);
        var services = await _db.Services
            .AsNoTracking()
            .Include(s => s.Location)
            .Include(s => s.Translations)
            .Where(s => s.IsActive)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(ct);

        return services.Select(s =>
        {
            var tr = PickTranslation(s.Translations, loc);
            return new ServiceSummaryDto(
                s.Id,
                tr.Slug,
                tr.Name,
                tr.Description,
                s.LocationId,
                s.Location?.Name,
                s.PaymentMode,
                s.DepositType,
                s.DepositAmount,
                s.Price,
                s.Currency,
                s.DurationMinutes,
                s.DefaultCapacity,
                s.CancellationHours,
                s.RequiresApproval);
        }).ToList();
    }

    public async Task<ServiceDetailDto> GetServiceBySlugAsync(string slug, string locale = "tr", CancellationToken ct = default)
    {
        var loc = NormalizeLocale(locale);
        var service = await _db.Services
            .AsNoTracking()
            .Include(s => s.Location)
            .Include(s => s.Translations)
            .FirstOrDefaultAsync(s => s.IsActive && s.Translations.Any(t => t.Slug == slug), ct)
            ?? throw new KeyNotFoundException("Hizmet bulunamadı.");

        var tr = PickTranslation(service.Translations, loc);
        var now = DateTimeOffset.UtcNow;
        var upcoming = await _db.Sessions
            .AsNoTracking()
            .Include(ses => ses.Location)
            .Where(ses => ses.ServiceId == service.Id && ses.IsActive && ses.StartsAt > now)
            .OrderBy(ses => ses.StartsAt)
            .Take(100)
            .Select(ses => new ServiceSessionDto(
                ses.Id,
                ses.ServiceId,
                ses.LocationId,
                ses.Location != null ? ses.Location.Name : null,
                ses.StartsAt,
                ses.EndsAt,
                ses.Capacity,
                ses.BookedCount,
                Math.Max(0, ses.Capacity - ses.BookedCount),
                ses.IsActive))
            .ToListAsync(ct);

        return new ServiceDetailDto(
            service.Id,
            tr.Slug,
            tr.Name,
            tr.Description,
            tr.MetaTitle,
            tr.MetaDescription,
            service.LocationId,
            service.Location?.Name,
            service.Location?.Address,
            service.Location?.City,
            service.PaymentMode,
            service.DepositType,
            service.DepositAmount,
            service.Price,
            service.Currency,
            service.DurationMinutes,
            service.DefaultCapacity,
            service.CancellationHours,
            service.RequiresApproval,
            upcoming);
    }

    public async Task<IReadOnlyList<ServiceSessionDto>> GetSessionsAsync(
        Guid serviceId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var start = from ?? now;
        if (start < now) start = now;
        var end = to ?? start.AddDays(60);

        return await _db.Sessions
            .AsNoTracking()
            .Include(ses => ses.Location)
            .Where(ses => ses.ServiceId == serviceId &&
                          ses.IsActive &&
                          ses.StartsAt >= start &&
                          ses.StartsAt <= end)
            .OrderBy(ses => ses.StartsAt)
            .Select(ses => new ServiceSessionDto(
                ses.Id,
                ses.ServiceId,
                ses.LocationId,
                ses.Location != null ? ses.Location.Name : null,
                ses.StartsAt,
                ses.EndsAt,
                ses.Capacity,
                ses.BookedCount,
                Math.Max(0, ses.Capacity - ses.BookedCount),
                ses.IsActive))
            .ToListAsync(ct);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Booking Creation, Query & Customer Cancellation
    // ─────────────────────────────────────────────────────────────────────────

    public async Task<BookingDto> CreateBookingAsync(CreateBookingRequest request, Guid? userId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var loc = NormalizeLocale(request.Locale);

        var session = await _db.Sessions
            .Include(ses => ses.Location)
            .Include(ses => ses.Service)
                .ThenInclude(srv => srv.Translations)
            .FirstOrDefaultAsync(ses => ses.Id == request.SessionId, ct)
            ?? throw new KeyNotFoundException("Seans bulunamadı.");

        if (!session.IsActive || !session.Service.IsActive || session.Service.IsDeleted)
        {
            throw new InvalidOperationException("Bu seans rezervasyona kapalıdır.");
        }

        if (session.StartsAt <= now)
        {
            throw new InvalidOperationException("Geçmiş veya başlamış seans için rezervasyon yapılamaz.");
        }

        var timeoutMinutes = await GetIntSettingAsync("BookingPaymentTimeoutMinutes", 15, ct);
        var referenceCode = await GenerateNextNumberAsync("booking_number_seq", "RNV", ct);

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        // Süresi dolmuş PendingPayment hold'ları aynı transaction içinde serbest bırak
        var expiredOnSession = await _db.Bookings
            .Where(b => b.SessionId == session.Id &&
                        b.Status == BookingStatus.PendingPayment &&
                        b.ExpiresAt != null &&
                        b.ExpiresAt <= now)
            .ToListAsync(ct);

        if (expiredOnSession.Count > 0)
        {
            var freedSeats = expiredOnSession.Sum(b => b.PartySize);
            foreach (var eb in expiredOnSession)
            {
                eb.Status = BookingStatus.CancelledByAdmin;
                eb.CancelledAt = now;
                eb.CancellationReason = "Ödeme süresi dolduğu için otomatik iptal edildi.";
                eb.ExpiresAt = null;
            }
            await _db.SaveChangesAsync(ct);

            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE sessions SET booked_count = GREATEST(0, booked_count - {freedSeats}), updated_at = {now} WHERE id = {session.Id}",
                ct);
        }

        // Kapasite için ATOMİK güncelleme
        var affected = await _db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE sessions SET booked_count = booked_count + {request.PartySize}, updated_at = {now} WHERE id = {session.Id} AND is_active = true AND booked_count + {request.PartySize} <= capacity",
            ct);

        if (affected == 0)
        {
            await tx.RollbackAsync(ct);
            throw new InvalidOperationException("Seçilen seans için yeterli kontenjan kalmadı (dolu).");
        }

        var service = session.Service;
        var priceSnapshot = decimal.Round(service.Price * request.PartySize, 2, MidpointRounding.AwayFromZero);
        decimal? depositSnapshot = null;

        if (service.PaymentMode == BookingPaymentMode.Deposit)
        {
            depositSnapshot = service.DepositType == DepositType.Percentage
                ? decimal.Round(priceSnapshot * ((service.DepositAmount ?? 0m) / 100m), 2, MidpointRounding.AwayFromZero)
                : Math.Min(priceSnapshot, decimal.Round((service.DepositAmount ?? 0m) * request.PartySize, 2, MidpointRounding.AwayFromZero));

            if (depositSnapshot < 0m) depositSnapshot = 0m;
        }

        var initialStatus = service.PaymentMode switch
        {
            BookingPaymentMode.Full or BookingPaymentMode.Deposit => BookingStatus.PendingPayment,
            BookingPaymentMode.None => service.RequiresApproval ? BookingStatus.PendingApproval : BookingStatus.Confirmed,
            _ => BookingStatus.PendingPayment
        };

        var booking = new Booking
        {
            ReferenceCode = referenceCode,
            SessionId = session.Id,
            UserId = userId,
            ContactName = request.ContactName.Trim(),
            ContactEmail = request.ContactEmail.Trim(),
            ContactPhone = request.ContactPhone.Trim(),
            PriceSnapshot = priceSnapshot,
            DepositAmountSnapshot = depositSnapshot,
            Currency = service.Currency,
            PaymentModeSnapshot = service.PaymentMode,
            PartySize = request.PartySize,
            Status = initialStatus,
            DepositPaid = false,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            ExpiresAt = initialStatus == BookingStatus.PendingPayment ? now.AddMinutes(timeoutMinutes) : null
        };

        _db.Bookings.Add(booking);
        await _db.SaveChangesAsync(ct);

        var tr = PickTranslation(service.Translations, loc);
        if (initialStatus == BookingStatus.Confirmed)
        {
            EnqueueBookingConfirmedEmail(booking, session, tr.Name, loc);
        }
        else
        {
            EnqueueBookingReceivedEmail(booking, session, tr.Name, loc);
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return MapBookingDto(booking, session, service, loc);
    }

    public async Task<IReadOnlyList<BookingDto>> GetMyBookingsAsync(Guid userId, string locale = "tr", CancellationToken ct = default)
    {
        var loc = NormalizeLocale(locale);
        var list = await _db.Bookings
            .AsNoTracking()
            .Include(b => b.Session)
                .ThenInclude(s => s.Location)
            .Include(b => b.Session)
                .ThenInclude(s => s.Service)
                    .ThenInclude(srv => srv.Translations)
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(ct);

        return list.Select(b => MapBookingDto(b, b.Session, b.Session.Service, loc)).ToList();
    }

    public async Task<BookingDto> GetBookingByReferenceAsync(
        string referenceCode,
        Guid? userId,
        string? guestEmail,
        string locale = "tr",
        CancellationToken ct = default)
    {
        var loc = NormalizeLocale(locale);
        var booking = await LoadBookingWithAccessAsync(referenceCode, userId, guestEmail, ct);
        return MapBookingDto(booking, booking.Session, booking.Session.Service, loc);
    }

    public async Task<string> GetBookingIcsAsync(
        string referenceCode,
        Guid? userId,
        string? guestEmail,
        string locale = "tr",
        CancellationToken ct = default)
    {
        var loc = NormalizeLocale(locale);
        var booking = await LoadBookingWithAccessAsync(referenceCode, userId, guestEmail, ct);
        var tr = PickTranslation(booking.Session.Service.Translations, loc);
        return BuildIcs(booking, booking.Session, tr.Name);
    }

    public async Task<BookingDto> CancelBookingByCustomerAsync(
        string referenceCode,
        Guid? userId,
        CancelBookingRequest request,
        CancellationToken ct = default)
    {
        var loc = NormalizeLocale(request.Locale);
        var now = DateTimeOffset.UtcNow;

        var booking = await LoadBookingWithAccessAsync(referenceCode, userId, request.GuestEmail, ct, asNoTracking: false);

        if (booking.Status is BookingStatus.CancelledByUser or BookingStatus.CancelledByAdmin or BookingStatus.Completed or BookingStatus.NoShow)
        {
            throw new InvalidOperationException("Bu randevu mevcut durumunda iptal edilemez.");
        }

        var service = booking.Session.Service;
        if (booking.Session.StartsAt <= now)
        {
            throw new InvalidOperationException("Başlamış veya geçmiş bir seans iptal edilemez.");
        }

        var minCancelBefore = TimeSpan.FromHours(service.CancellationHours);
        if (booking.Session.StartsAt - now < minCancelBefore)
        {
            throw new InvalidOperationException(
                $"İptal süresi dolmuştur. Seans başlangıcından en az {service.CancellationHours} saat önce iptal edilebilir.");
        }

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        booking.Status = BookingStatus.CancelledByUser;
        booking.CancelledAt = now;
        booking.CancellationReason = string.IsNullOrWhiteSpace(request.Reason)
            ? "Müşteri tarafından iptal edildi."
            : request.Reason.Trim();
        booking.ExpiresAt = null;

        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE sessions SET booked_count = GREATEST(0, booked_count - {booking.PartySize}), updated_at = {now} WHERE id = {booking.SessionId}",
            ct);

        await CreateRefundRequestIfPaidAsync(booking, userId, booking.CancellationReason, ct);

        var tr = PickTranslation(service.Translations, loc);
        EnqueueBookingSimpleEmail(
            booking,
            booking.Session,
            tr.Name,
            loc == "en" ? $"Booking Cancelled ({booking.ReferenceCode})" : $"Randevunuz İptal Edildi ({booking.ReferenceCode})",
            loc == "en"
                ? $"Your booking {booking.ReferenceCode} has been cancelled as requested."
                : $"{booking.ReferenceCode} numaralı randevunuz talebiniz üzerine iptal edildi.",
            loc);

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return MapBookingDto(booking, booking.Session, service, loc);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Background Workers
    // ─────────────────────────────────────────────────────────────────────────

    public async Task<int> GenerateUpcomingSessionsAsync(CancellationToken ct = default)
    {
        var daysAhead = await GetIntSettingAsync("SessionGenerationDays", 60, ct);
        var nowUtc = DateTimeOffset.UtcNow;
        var todayLocal = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(nowUtc, IstanbulTz).DateTime);
        var endDateLocal = todayLocal.AddDays(daysAhead);

        var services = await _db.Services
            .AsNoTracking()
            .Include(s => s.AvailabilityRules)
            .Include(s => s.AvailabilityExceptions)
            .Where(s => s.IsActive && !s.IsDeleted)
            .ToListAsync(ct);

        var created = 0;

        foreach (var service in services)
        {
            var activeRules = service.AvailabilityRules.Where(r => r.IsActive).ToList();
            var exceptions = service.AvailabilityExceptions.ToList();

            var existingStarts = await _db.Sessions
                .AsNoTracking()
                .Where(s => s.ServiceId == service.Id && s.StartsAt >= nowUtc && s.IsActive)
                .Select(s => s.StartsAt)
                .ToListAsync(ct);
            var existingSet = existingStarts.ToHashSet();

            for (var date = todayLocal; date <= endDateLocal; date = date.AddDays(1))
            {
                var dayExceptions = exceptions.Where(e => e.ExceptionDate == date).ToList();
                if (dayExceptions.Any(e => e.IsBlocked && e.StartTime is null))
                {
                    continue; // Tüm gün kapalı
                }

                var windows = new List<(TimeOnly Start, TimeOnly End)>();
                foreach (var rule in activeRules.Where(r => r.DayOfWeek == date.DayOfWeek))
                {
                    windows.Add((rule.StartTime, rule.EndTime));
                }

                foreach (var ex in dayExceptions.Where(e => !e.IsBlocked && e.StartTime.HasValue && e.EndTime.HasValue))
                {
                    windows.Add((ex.StartTime!.Value, ex.EndTime!.Value));
                }

                foreach (var (winStart, winEnd) in windows)
                {
                    var slotCursor = winStart;
                    var duration = TimeSpan.FromMinutes(service.DurationMinutes);
                    while (slotCursor.ToTimeSpan() + duration <= winEnd.ToTimeSpan())
                    {
                        var slotEnd = TimeOnly.FromTimeSpan(slotCursor.ToTimeSpan() + duration);

                        var blockedPartial = dayExceptions.Any(e =>
                            e.IsBlocked &&
                            e.StartTime.HasValue &&
                            e.EndTime.HasValue &&
                            slotCursor < e.EndTime.Value &&
                            slotEnd > e.StartTime.Value);

                        if (!blockedPartial)
                        {
                            var startsUtc = ToUtc(date, slotCursor);
                            var endsUtc = ToUtc(date, slotEnd);

                            if (startsUtc > nowUtc && !existingSet.Contains(startsUtc))
                            {
                                var session = new Session
                                {
                                    ServiceId = service.Id,
                                    LocationId = service.LocationId,
                                    StartsAt = startsUtc,
                                    EndsAt = endsUtc,
                                    Capacity = service.DefaultCapacity,
                                    BookedCount = 0,
                                    IsActive = true
                                };

                                _db.Sessions.Add(session);
                                try
                                {
                                    await _db.SaveChangesAsync(ct);
                                    existingSet.Add(startsUtc);
                                    created++;
                                }
                                catch (DbUpdateException ex) when (IsOverlapConstraintViolation(ex))
                                {
                                    _db.Entry(session).State = EntityState.Detached;
                                }
                            }
                        }

                        slotCursor = slotEnd;
                    }
                }
            }
        }

        return created;
    }

    public async Task<int> ExpirePendingBookingsAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var expired = await _db.Bookings
            .Where(b => b.Status == BookingStatus.PendingPayment &&
                        b.ExpiresAt != null &&
                        b.ExpiresAt <= now)
            .Take(50)
            .ToListAsync(ct);

        if (expired.Count == 0)
        {
            return 0;
        }

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        foreach (var b in expired)
        {
            b.Status = BookingStatus.CancelledByAdmin;
            b.CancelledAt = now;
            b.CancellationReason = "Ödeme süresi dolduğu için otomatik iptal edildi.";
            b.ExpiresAt = null;
        }

        var bookingIds = expired.Select(b => b.Id).ToList();
        await _db.Payments
            .Where(p => p.BookingId != null && bookingIds.Contains(p.BookingId.Value) && p.Status == PaymentStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Status, PaymentStatus.Cancelled)
                .SetProperty(p => p.FailureReason, "Randevu ödeme süresi doldu."), ct);

        await _db.SaveChangesAsync(ct);

        foreach (var grp in expired.GroupBy(b => b.SessionId))
        {
            var seats = grp.Sum(x => x.PartySize);
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE sessions SET booked_count = GREATEST(0, booked_count - {seats}), updated_at = {now} WHERE id = {grp.Key}",
                ct);
        }

        await tx.CommitAsync(ct);
        return expired.Count;
    }

    public async Task<int> SendUpcomingRemindersAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var windowEnd = now.AddHours(24);

        var targets = await _db.Bookings
            .AsNoTracking()
            .Include(b => b.Session)
                .ThenInclude(s => s.Location)
            .Include(b => b.Session)
                .ThenInclude(s => s.Service)
                    .ThenInclude(srv => srv.Translations)
            .Where(b => b.Status == BookingStatus.Confirmed &&
                        b.ReminderSentAt == null &&
                        b.Session.StartsAt > now &&
                        b.Session.StartsAt <= windowEnd)
            .OrderBy(b => b.Session.StartsAt)
            .Take(50)
            .ToListAsync(ct);

        if (targets.Count == 0)
        {
            return 0;
        }

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var sentCount = 0;

        foreach (var booking in targets)
        {
            var claimed = await _db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE bookings SET reminder_sent_at = {now}, updated_at = {now} WHERE id = {booking.Id} AND reminder_sent_at IS NULL",
                ct);
            if (claimed == 0)
            {
                continue;
            }

            var tr = PickTranslation(booking.Session.Service.Translations, "tr");
            var istStart = TimeZoneInfo.ConvertTime(booking.Session.StartsAt, IstanbulTz);
            var ics = BuildIcs(booking, booking.Session, tr.Name);

            _db.EmailOutboxes.Add(new EmailOutbox
            {
                ToAddress = booking.ContactEmail,
                Subject = $"Randevu Hatırlatması ({booking.ReferenceCode}) — Toprak & Sır",
                HtmlBody = $"""
                    <h2>Yaklaşan Atölye Randevunuz — {WebUtility.HtmlEncode(booking.ReferenceCode)}</h2>
                    <p>Merhaba {WebUtility.HtmlEncode(booking.ContactName)},</p>
                    <p><strong>{WebUtility.HtmlEncode(tr.Name)}</strong> randevunuza 24 saatten az kaldı.</p>
                    <p><strong>Tarih / Saat:</strong> {istStart:dd.MM.yyyy HH:mm} (Europe/Istanbul)</p>
                    <p><strong>Kişi Sayısı:</strong> {booking.PartySize}</p>
                    """,
                PlainTextBody = $"Randevu hatırlatması: {booking.ReferenceCode} — {tr.Name} ({istStart:dd.MM.yyyy HH:mm})",
                CalendarIcs = ics,
                Locale = "tr",
                Status = OutboxStatus.Pending
            });

            sentCount++;
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return sentCount;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Admin / Staff CRUD & Operations
    // ─────────────────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<LocationDto>> GetAllLocationsAsync(CancellationToken ct = default)
    {
        return await _db.Locations.AsNoTracking()
            .OrderBy(l => l.Name)
            .Select(l => new LocationDto(l.Id, l.Name, l.Address, l.City, l.IsActive))
            .ToListAsync(ct);
    }

    public async Task<LocationDto> CreateLocationAsync(UpsertLocationRequest req, CancellationToken ct = default)
    {
        var entity = new Location
        {
            Name = req.Name.Trim(),
            Address = req.Address.Trim(),
            City = req.City.Trim(),
            IsActive = req.IsActive
        };
        _db.Locations.Add(entity);
        await _db.SaveChangesAsync(ct);
        return new LocationDto(entity.Id, entity.Name, entity.Address, entity.City, entity.IsActive);
    }

    public async Task<LocationDto> UpdateLocationAsync(Guid id, UpsertLocationRequest req, CancellationToken ct = default)
    {
        var entity = await _db.Locations.FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new KeyNotFoundException("Mekân bulunamadı.");

        entity.Name = req.Name.Trim();
        entity.Address = req.Address.Trim();
        entity.City = req.City.Trim();
        entity.IsActive = req.IsActive;
        await _db.SaveChangesAsync(ct);
        return new LocationDto(entity.Id, entity.Name, entity.Address, entity.City, entity.IsActive);
    }

    public async Task DeleteLocationAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _db.Locations.FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new KeyNotFoundException("Mekân bulunamadı.");

        entity.IsActive = false;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AdminServiceDetailDto>> GetAllServicesAdminAsync(CancellationToken ct = default)
    {
        var list = await _db.Services.AsNoTracking()
            .Include(s => s.Translations)
            .Include(s => s.AvailabilityRules)
            .Include(s => s.AvailabilityExceptions)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(ct);

        return list.Select(MapAdminServiceDetail).ToList();
    }

    public async Task<AdminServiceDetailDto> CreateServiceAsync(UpsertServiceRequest req, CancellationToken ct = default)
    {
        var service = new Service
        {
            LocationId = req.LocationId,
            PaymentMode = req.PaymentMode,
            DepositType = req.DepositType,
            DepositAmount = req.DepositAmount,
            Price = req.Price,
            Currency = "TRY",
            RequiresApproval = req.RequiresApproval,
            CancellationHours = req.CancellationHours,
            DefaultCapacity = req.DefaultCapacity,
            DurationMinutes = req.DurationMinutes,
            IsActive = req.IsActive,
            SortOrder = req.SortOrder
        };

        _db.Services.Add(service);
        foreach (var t in req.Translations)
        {
            _db.ServiceTranslations.Add(new ServiceTranslation
            {
                ServiceId = service.Id,
                Locale = NormalizeLocale(t.Locale),
                Name = t.Name.Trim(),
                Slug = t.Slug.Trim().ToLowerInvariant(),
                Description = t.Description,
                MetaTitle = t.MetaTitle,
                MetaDescription = t.MetaDescription
            });
        }

        await _db.SaveChangesAsync(ct);
        return await LoadAdminServiceDetailAsync(service.Id, ct);
    }

    public async Task<AdminServiceDetailDto> UpdateServiceAsync(Guid id, UpsertServiceRequest req, CancellationToken ct = default)
    {
        var service = await _db.Services
            .Include(s => s.Translations)
            .FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new KeyNotFoundException("Hizmet bulunamadı.");

        service.LocationId = req.LocationId;
        service.PaymentMode = req.PaymentMode;
        service.DepositType = req.DepositType;
        service.DepositAmount = req.DepositAmount;
        service.Price = req.Price;
        service.RequiresApproval = req.RequiresApproval;
        service.CancellationHours = req.CancellationHours;
        service.DefaultCapacity = req.DefaultCapacity;
        service.DurationMinutes = req.DurationMinutes;
        service.IsActive = req.IsActive;
        service.SortOrder = req.SortOrder;

        foreach (var t in req.Translations)
        {
            var loc = NormalizeLocale(t.Locale);
            var existing = service.Translations.FirstOrDefault(x => x.Locale == loc);
            if (existing is null)
            {
                _db.ServiceTranslations.Add(new ServiceTranslation
                {
                    ServiceId = service.Id,
                    Locale = loc,
                    Name = t.Name.Trim(),
                    Slug = t.Slug.Trim().ToLowerInvariant(),
                    Description = t.Description,
                    MetaTitle = t.MetaTitle,
                    MetaDescription = t.MetaDescription
                });
            }
            else
            {
                existing.Name = t.Name.Trim();
                existing.Slug = t.Slug.Trim().ToLowerInvariant();
                existing.Description = t.Description;
                existing.MetaTitle = t.MetaTitle;
                existing.MetaDescription = t.MetaDescription;
            }
        }

        await _db.SaveChangesAsync(ct);
        return await LoadAdminServiceDetailAsync(service.Id, ct);
    }

    public async Task DeleteServiceAsync(Guid id, CancellationToken ct = default)
    {
        var service = await _db.Services.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new KeyNotFoundException("Hizmet bulunamadı.");
        service.IsDeleted = true;
        service.IsActive = false;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<AvailabilityRuleDto> CreateRuleAsync(CreateAvailabilityRuleRequest req, CancellationToken ct = default)
    {
        var exists = await _db.Services.AnyAsync(s => s.Id == req.ServiceId, ct);
        if (!exists) throw new KeyNotFoundException("Hizmet bulunamadı.");

        var rule = new AvailabilityRule
        {
            ServiceId = req.ServiceId,
            DayOfWeek = req.DayOfWeek,
            StartTime = req.StartTime,
            EndTime = req.EndTime,
            IsActive = req.IsActive
        };
        _db.AvailabilityRules.Add(rule);
        await _db.SaveChangesAsync(ct);
        return new AvailabilityRuleDto(rule.Id, rule.ServiceId, rule.DayOfWeek, rule.StartTime, rule.EndTime, rule.IsActive);
    }

    public async Task DeleteRuleAsync(Guid ruleId, CancellationToken ct = default)
    {
        var rule = await _db.AvailabilityRules.FirstOrDefaultAsync(r => r.Id == ruleId, ct)
            ?? throw new KeyNotFoundException("Müsaitlik kuralı bulunamadı.");
        _db.AvailabilityRules.Remove(rule);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<AvailabilityExceptionDto> CreateExceptionAsync(CreateAvailabilityExceptionRequest req, CancellationToken ct = default)
    {
        var exists = await _db.Services.AnyAsync(s => s.Id == req.ServiceId, ct);
        if (!exists) throw new KeyNotFoundException("Hizmet bulunamadı.");

        var ex = new AvailabilityException
        {
            ServiceId = req.ServiceId,
            ExceptionDate = req.ExceptionDate,
            IsBlocked = req.IsBlocked,
            StartTime = req.StartTime,
            EndTime = req.EndTime,
            Note = req.Note?.Trim()
        };
        _db.AvailabilityExceptions.Add(ex);
        await _db.SaveChangesAsync(ct);
        return new AvailabilityExceptionDto(ex.Id, ex.ServiceId, ex.ExceptionDate, ex.IsBlocked, ex.StartTime, ex.EndTime, ex.Note);
    }

    public async Task DeleteExceptionAsync(Guid exceptionId, CancellationToken ct = default)
    {
        var ex = await _db.AvailabilityExceptions.FirstOrDefaultAsync(e => e.Id == exceptionId, ct)
            ?? throw new KeyNotFoundException("İstisna kaydı bulunamadı.");
        _db.AvailabilityExceptions.Remove(ex);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ServiceSessionDto>> GetSessionsAdminAsync(
        Guid? serviceId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken ct = default)
    {
        var query = _db.Sessions.AsNoTracking().Include(s => s.Location).AsQueryable();
        if (serviceId.HasValue) query = query.Where(s => s.ServiceId == serviceId.Value);
        if (from.HasValue) query = query.Where(s => s.StartsAt >= from.Value);
        if (to.HasValue) query = query.Where(s => s.StartsAt <= to.Value);

        return await query
            .OrderBy(s => s.StartsAt)
            .Take(200)
            .Select(s => new ServiceSessionDto(
                s.Id,
                s.ServiceId,
                s.LocationId,
                s.Location != null ? s.Location.Name : null,
                s.StartsAt,
                s.EndsAt,
                s.Capacity,
                s.BookedCount,
                Math.Max(0, s.Capacity - s.BookedCount),
                s.IsActive))
            .ToListAsync(ct);
    }

    public async Task<ServiceSessionDto> CreateCustomSessionAsync(CreateCustomSessionRequest req, CancellationToken ct = default)
    {
        var service = await _db.Services.AsNoTracking()
            .Include(s => s.Location)
            .FirstOrDefaultAsync(s => s.Id == req.ServiceId, ct)
            ?? throw new KeyNotFoundException("Hizmet bulunamadı.");

        var locationId = req.LocationId ?? service.LocationId;
        var session = new Session
        {
            ServiceId = service.Id,
            LocationId = locationId,
            StartsAt = req.StartsAt.ToUniversalTime(),
            EndsAt = req.EndsAt.ToUniversalTime(),
            Capacity = req.Capacity ?? service.DefaultCapacity,
            BookedCount = 0,
            IsActive = true
        };

        _db.Sessions.Add(session);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsOverlapConstraintViolation(ex))
        {
            throw new InvalidOperationException("Seçilen mekânda bu saat aralığıyla çakışan başka bir aktif seans bulunmaktadır.");
        }

        string? locationName = null;
        if (locationId.HasValue)
        {
            locationName = await _db.Locations.AsNoTracking()
                .Where(l => l.Id == locationId.Value)
                .Select(l => l.Name)
                .FirstOrDefaultAsync(ct);
        }

        return new ServiceSessionDto(
            session.Id,
            session.ServiceId,
            session.LocationId,
            locationName,
            session.StartsAt,
            session.EndsAt,
            session.Capacity,
            session.BookedCount,
            session.Capacity,
            session.IsActive);
    }

    public async Task CancelSessionAsync(Guid sessionId, string? reason, Guid actorId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var session = await _db.Sessions
            .Include(s => s.Service)
                .ThenInclude(srv => srv.Translations)
            .Include(s => s.Bookings)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new KeyNotFoundException("Seans bulunamadı.");

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        session.IsActive = false;
        session.BookedCount = 0;

        var tr = PickTranslation(session.Service.Translations, "tr");
        var cancelMsg = string.IsNullOrWhiteSpace(reason) ? "Seans atölye tarafından iptal edildi." : reason.Trim();

        foreach (var booking in session.Bookings.Where(b =>
            b.Status is BookingStatus.PendingPayment or BookingStatus.PendingApproval or BookingStatus.Confirmed))
        {
            booking.Status = BookingStatus.CancelledByAdmin;
            booking.CancelledAt = now;
            booking.CancellationReason = cancelMsg;
            booking.ExpiresAt = null;

            await CreateRefundRequestIfPaidAsync(booking, actorId, cancelMsg, ct);

            EnqueueBookingSimpleEmail(
                booking,
                session,
                tr.Name,
                $"Seans İptali ({booking.ReferenceCode})",
                $"{booking.ReferenceCode} numaralı randevunuzun bulunduğu seans iptal edilmiştir. Sebep: {cancelMsg}",
                "tr");
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<BookingDto>> GetSessionBookingsAsync(Guid sessionId, CancellationToken ct = default)
    {
        var list = await _db.Bookings
            .AsNoTracking()
            .Include(b => b.Session).ThenInclude(s => s.Location)
            .Include(b => b.Session).ThenInclude(s => s.Service).ThenInclude(srv => srv.Translations)
            .Where(b => b.SessionId == sessionId)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(ct);
        return list.Select(b => MapBookingDto(b, b.Session, b.Session.Service, "tr")).ToList();
    }

    public async Task<IReadOnlyList<BookingDto>> GetBookingsAdminAsync(
        BookingStatus? status,
        Guid? serviceId,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        CancellationToken ct = default)
    {
        var query = _db.Bookings
            .AsNoTracking()
            .Include(b => b.Session)
                .ThenInclude(s => s.Location)
            .Include(b => b.Session)
                .ThenInclude(s => s.Service)
                    .ThenInclude(srv => srv.Translations)
            .AsQueryable();

        if (status.HasValue) query = query.Where(b => b.Status == status.Value);
        if (serviceId.HasValue) query = query.Where(b => b.Session.ServiceId == serviceId.Value);
        if (from.HasValue) query = query.Where(b => b.Session.StartsAt >= from.Value);
        if (to.HasValue) query = query.Where(b => b.Session.StartsAt <= to.Value);

        var list = await query.OrderByDescending(b => b.CreatedAt).Take(200).ToListAsync(ct);
        return list.Select(b => MapBookingDto(b, b.Session, b.Session.Service, "tr")).ToList();
    }

    public async Task<BookingDto> AddBookingNoteAsync(Guid bookingId, string note, CancellationToken ct = default)
    {
        var booking = await LoadBookingByIdAsync(bookingId, ct);
        var trimmed = note.Trim();
        booking.Notes = string.IsNullOrWhiteSpace(booking.Notes)
            ? $"[Yönetim] {trimmed}"
            : $"{booking.Notes}\n[Yönetim] {trimmed}";
        await _db.SaveChangesAsync(ct);
        return MapBookingDto(booking, booking.Session, booking.Session.Service, "tr");
    }

    public async Task<BookingDto> ApproveBookingAsync(Guid bookingId, Guid actorId, string locale = "tr", CancellationToken ct = default)
    {
        var loc = NormalizeLocale(locale);
        var booking = await LoadBookingByIdAsync(bookingId, ct);

        if (booking.Status != BookingStatus.PendingApproval)
        {
            throw new InvalidOperationException("Yalnızca onay bekleyen randevular onaylanabilir.");
        }

        booking.Status = BookingStatus.Confirmed;
        var tr = PickTranslation(booking.Session.Service.Translations, loc);
        EnqueueBookingConfirmedEmail(booking, booking.Session, tr.Name, loc);

        await _db.SaveChangesAsync(ct);
        return MapBookingDto(booking, booking.Session, booking.Session.Service, loc);
    }

    public async Task<BookingDto> RejectBookingAsync(Guid bookingId, string? reason, Guid actorId, string locale = "tr", CancellationToken ct = default)
    {
        var loc = NormalizeLocale(locale);
        var now = DateTimeOffset.UtcNow;
        var booking = await LoadBookingByIdAsync(bookingId, ct);

        if (booking.Status != BookingStatus.PendingApproval)
        {
            throw new InvalidOperationException("Yalnızca onay bekleyen randevular reddedilebilir.");
        }

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        booking.Status = BookingStatus.CancelledByAdmin;
        booking.CancelledAt = now;
        booking.CancellationReason = string.IsNullOrWhiteSpace(reason) ? "Talep reddedildi." : reason.Trim();

        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE sessions SET booked_count = GREATEST(0, booked_count - {booking.PartySize}), updated_at = {now} WHERE id = {booking.SessionId}",
            ct);

        var tr = PickTranslation(booking.Session.Service.Translations, loc);
        EnqueueBookingSimpleEmail(
            booking,
            booking.Session,
            tr.Name,
            loc == "en" ? $"Booking Request Declined ({booking.ReferenceCode})" : $"Randevu Talebiniz Onaylanamadı ({booking.ReferenceCode})",
            booking.CancellationReason,
            loc);

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return MapBookingDto(booking, booking.Session, booking.Session.Service, loc);
    }

    public async Task<BookingDto> CancelBookingByAdminAsync(Guid bookingId, string? reason, Guid actorId, string locale = "tr", CancellationToken ct = default)
    {
        var loc = NormalizeLocale(locale);
        var now = DateTimeOffset.UtcNow;
        var booking = await LoadBookingByIdAsync(bookingId, ct);

        if (booking.Status is BookingStatus.CancelledByUser or BookingStatus.CancelledByAdmin or BookingStatus.Completed or BookingStatus.NoShow)
        {
            throw new InvalidOperationException("Bu randevu mevcut durumunda iptal edilemez.");
        }

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        booking.Status = BookingStatus.CancelledByAdmin;
        booking.CancelledAt = now;
        booking.CancellationReason = string.IsNullOrWhiteSpace(reason) ? "Yönetici tarafından iptal edildi." : reason.Trim();
        booking.ExpiresAt = null;

        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE sessions SET booked_count = GREATEST(0, booked_count - {booking.PartySize}), updated_at = {now} WHERE id = {booking.SessionId}",
            ct);

        await CreateRefundRequestIfPaidAsync(booking, actorId, booking.CancellationReason, ct);

        var tr = PickTranslation(booking.Session.Service.Translations, loc);
        EnqueueBookingSimpleEmail(
            booking,
            booking.Session,
            tr.Name,
            loc == "en" ? $"Booking Cancelled ({booking.ReferenceCode})" : $"Randevu İptali ({booking.ReferenceCode})",
            booking.CancellationReason,
            loc);

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return MapBookingDto(booking, booking.Session, booking.Session.Service, loc);
    }

    public async Task<BookingDto> MarkNoShowAsync(Guid bookingId, Guid actorId, CancellationToken ct = default)
    {
        var booking = await LoadBookingByIdAsync(bookingId, ct);
        if (booking.Status != BookingStatus.Confirmed)
        {
            throw new InvalidOperationException("Yalnızca onaylı randevular 'NoShow' işaretlenebilir.");
        }

        booking.Status = BookingStatus.NoShow;
        await _db.SaveChangesAsync(ct);
        return MapBookingDto(booking, booking.Session, booking.Session.Service, "tr");
    }

    public async Task<BookingDto> MarkCompletedAsync(Guid bookingId, Guid actorId, CancellationToken ct = default)
    {
        var booking = await LoadBookingByIdAsync(bookingId, ct);
        if (booking.Status != BookingStatus.Confirmed)
        {
            throw new InvalidOperationException("Yalnızca onaylı randevular tamamlandı olarak işaretlenebilir.");
        }

        booking.Status = BookingStatus.Completed;
        await _db.SaveChangesAsync(ct);
        return MapBookingDto(booking, booking.Session, booking.Session.Service, "tr");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Helpers
    // ─────────────────────────────────────────────────────────────────────────

    private async Task<Booking> LoadBookingByIdAsync(Guid bookingId, CancellationToken ct)
    {
        return await _db.Bookings
            .Include(b => b.Session)
                .ThenInclude(s => s.Location)
            .Include(b => b.Session)
                .ThenInclude(s => s.Service)
                    .ThenInclude(srv => srv.Translations)
            .FirstOrDefaultAsync(b => b.Id == bookingId, ct)
            ?? throw new KeyNotFoundException("Randevu bulunamadı.");
    }

    private async Task<Booking> LoadBookingWithAccessAsync(
        string referenceCode,
        Guid? userId,
        string? guestEmail,
        CancellationToken ct,
        bool asNoTracking = true)
    {
        var query = _db.Bookings.AsQueryable();
        if (asNoTracking) query = query.AsNoTracking();

        var booking = await query
            .Include(b => b.Session)
                .ThenInclude(s => s.Location)
            .Include(b => b.Session)
                .ThenInclude(s => s.Service)
                    .ThenInclude(srv => srv.Translations)
            .FirstOrDefaultAsync(b => b.ReferenceCode == referenceCode, ct)
            ?? throw new KeyNotFoundException("Randevu bulunamadı.");

        var hasAccess = (userId.HasValue && booking.UserId == userId.Value) ||
                        (!string.IsNullOrWhiteSpace(guestEmail) &&
                         string.Equals(booking.ContactEmail, guestEmail.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!hasAccess)
        {
            throw new KeyNotFoundException("Randevu bulunamadı.");
        }

        return booking;
    }

    private async Task CreateRefundRequestIfPaidAsync(Booking booking, Guid? actorId, string reason, CancellationToken ct)
    {
        var paidPayment = await _db.Payments
            .FirstOrDefaultAsync(p => p.BookingId == booking.Id && p.Status == PaymentStatus.Paid, ct);

        if (paidPayment is null) return;

        var existingRefund = await _db.PaymentRefunds
            .AnyAsync(r => r.PaymentId == paidPayment.Id &&
                           (r.Status == RefundStatus.Requested || r.Status == RefundStatus.Pending || r.Status == RefundStatus.Success), ct);

        if (!existingRefund)
        {
            _db.PaymentRefunds.Add(new PaymentRefund
            {
                PaymentId = paidPayment.Id,
                Amount = paidPayment.Amount,
                Status = RefundStatus.Requested,
                Reason = reason,
                RequestedByUserId = actorId
            });
        }
    }

    private async Task<AdminServiceDetailDto> LoadAdminServiceDetailAsync(Guid id, CancellationToken ct)
    {
        var service = await _db.Services.AsNoTracking()
            .Include(s => s.Translations)
            .Include(s => s.AvailabilityRules)
            .Include(s => s.AvailabilityExceptions)
            .FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new KeyNotFoundException("Hizmet bulunamadı.");

        return MapAdminServiceDetail(service);
    }

    private static AdminServiceDetailDto MapAdminServiceDetail(Service s) => new(
        s.Id,
        s.LocationId,
        s.PaymentMode,
        s.DepositType,
        s.DepositAmount,
        s.Price,
        s.Currency,
        s.RequiresApproval,
        s.CancellationHours,
        s.DefaultCapacity,
        s.DurationMinutes,
        s.IsActive,
        s.SortOrder,
        s.Translations.Select(t => new ServiceTranslationInput(t.Locale, t.Name, t.Slug, t.Description, t.MetaTitle, t.MetaDescription)).ToList(),
        s.AvailabilityRules.Select(r => new AvailabilityRuleDto(r.Id, r.ServiceId, r.DayOfWeek, r.StartTime, r.EndTime, r.IsActive)).ToList(),
        s.AvailabilityExceptions.Select(e => new AvailabilityExceptionDto(e.Id, e.ServiceId, e.ExceptionDate, e.IsBlocked, e.StartTime, e.EndTime, e.Note)).ToList()
    );

    private static BookingDto MapBookingDto(Booking b, Session session, Service service, string locale)
    {
        var tr = PickTranslation(service.Translations, locale);
        var payableOnline = b.PaymentModeSnapshot switch
        {
            BookingPaymentMode.Full => b.PriceSnapshot,
            BookingPaymentMode.Deposit => b.DepositAmountSnapshot ?? b.PriceSnapshot,
            _ => 0m
        };

        var now = DateTimeOffset.UtcNow;
        var canCancel = b.Status is BookingStatus.PendingPayment or BookingStatus.PendingApproval or BookingStatus.Confirmed &&
                        session.StartsAt > now &&
                        session.StartsAt - now >= TimeSpan.FromHours(service.CancellationHours);

        return new BookingDto(
            b.Id,
            b.ReferenceCode,
            b.SessionId,
            service.Id,
            tr.Name,
            tr.Slug,
            session.LocationId,
            session.Location?.Name,
            session.Location is null ? null : $"{session.Location.Address}, {session.Location.City}",
            session.StartsAt,
            session.EndsAt,
            b.PartySize,
            b.PriceSnapshot,
            b.DepositAmountSnapshot,
            payableOnline,
            b.Currency,
            b.PaymentModeSnapshot,
            b.Status,
            b.DepositPaid,
            canCancel,
            service.CancellationHours,
            b.ContactName,
            b.ContactEmail,
            b.ContactPhone,
            b.Notes,
            b.ExpiresAt,
            b.CancelledAt,
            b.CancellationReason,
            b.CreatedAt);
    }

    private void EnqueueBookingReceivedEmail(Booking booking, Session session, string serviceName, string locale)
    {
        var istStart = TimeZoneInfo.ConvertTime(session.StartsAt, IstanbulTz);
        var msg = locale == "en"
            ? $"Your booking request {booking.ReferenceCode} for {serviceName} ({istStart:yyyy-MM-dd HH:mm}, {booking.PartySize} guest(s)) has been received. Status: {booking.Status}."
            : $"{serviceName} ({istStart:dd.MM.yyyy HH:mm}, {booking.PartySize} kişi) için {booking.ReferenceCode} numaralı randevu talebiniz alındı. Durum: {booking.Status}.";

        EnqueueBookingSimpleEmail(
            booking,
            session,
            serviceName,
            locale == "en" ? $"Booking Received ({booking.ReferenceCode})" : $"Randevu Talebiniz Alındı ({booking.ReferenceCode})",
            msg,
            locale);
    }

    private void EnqueueBookingConfirmedEmail(Booking booking, Session session, string serviceName, string locale)
    {
        var istStart = TimeZoneInfo.ConvertTime(session.StartsAt, IstanbulTz);
        var ics = BuildIcs(booking, session, serviceName);
        var subject = locale == "en"
            ? $"Booking Confirmed ({booking.ReferenceCode}) — Toprak & Sır"
            : $"Randevunuz Onaylandı ({booking.ReferenceCode}) — Toprak & Sır";

        var html = locale == "en"
            ? $"<h2>Booking Confirmed — {WebUtility.HtmlEncode(booking.ReferenceCode)}</h2><p>Hello {WebUtility.HtmlEncode(booking.ContactName)},</p><p>Your reservation for <strong>{WebUtility.HtmlEncode(serviceName)}</strong> is confirmed.</p><p><strong>Date:</strong> {istStart:yyyy-MM-dd HH:mm} (Istanbul)</p><p><strong>Guests:</strong> {booking.PartySize}</p>"
            : $"<h2>Randevunuz Onaylandı — {WebUtility.HtmlEncode(booking.ReferenceCode)}</h2><p>Merhaba {WebUtility.HtmlEncode(booking.ContactName)},</p><p><strong>{WebUtility.HtmlEncode(serviceName)}</strong> randevunuz kesinleşmiştir.</p><p><strong>Tarih / Saat:</strong> {istStart:dd.MM.yyyy HH:mm} (Europe/Istanbul)</p><p><strong>Kişi Sayısı:</strong> {booking.PartySize}</p>";

        _db.EmailOutboxes.Add(new EmailOutbox
        {
            ToAddress = booking.ContactEmail,
            Subject = subject,
            HtmlBody = html,
            PlainTextBody = $"{serviceName} | {booking.ReferenceCode} | {istStart:dd.MM.yyyy HH:mm}",
            CalendarIcs = ics,
            Locale = locale,
            Status = OutboxStatus.Pending
        });
    }

    private void EnqueueBookingSimpleEmail(Booking booking, Session session, string serviceName, string subject, string body, string locale)
    {
        _db.EmailOutboxes.Add(new EmailOutbox
        {
            ToAddress = booking.ContactEmail,
            Subject = $"{subject} — Toprak & Sır",
            HtmlBody = $"<h2>{WebUtility.HtmlEncode(subject)}</h2><p>{WebUtility.HtmlEncode(booking.ContactName)},</p><p>{WebUtility.HtmlEncode(body)}</p>",
            PlainTextBody = body,
            Locale = locale,
            Status = OutboxStatus.Pending
        });
    }

    private static string BuildIcs(Booking booking, Session session, string serviceName)
    {
        var locationText = session.Location is null
            ? "Toprak & Sır Seramik Atölyesi"
            : $"{session.Location.Name} — {session.Location.Address}, {session.Location.City}";

        return IcsCalendarHelper.BuildEvent(
            booking.ReferenceCode,
            $"{serviceName} ({booking.ReferenceCode})",
            $"Kişi sayısı / Party size: {booking.PartySize}",
            locationText,
            session.StartsAt,
            session.EndsAt);
    }

    private async Task<string> GenerateNextNumberAsync(string sequenceName, string prefix, CancellationToken ct)
    {
        var conn = _db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
        {
            await conn.OpenAsync(ct);
        }

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT nextval('{sequenceName}')";
        var seqObj = await cmd.ExecuteScalarAsync(ct);
        var seq = Convert.ToInt64(seqObj);
        return $"{prefix}-{DateTime.UtcNow:yyyy}-{seq:D5}";
    }

    private async Task<int> GetIntSettingAsync(string key, int fallback, CancellationToken ct)
    {
        var val = await _db.SiteSettings.AsNoTracking()
            .Where(s => s.Key == key)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(ct);
        return int.TryParse(val, out var parsed) && parsed > 0 ? parsed : fallback;
    }

    private static ServiceTranslation PickTranslation(ICollection<ServiceTranslation> translations, string locale)
    {
        return translations.FirstOrDefault(t => t.Locale == locale)
            ?? translations.FirstOrDefault(t => t.Locale == "tr")
            ?? translations.First();
    }

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "tr";

    private static DateTimeOffset ToUtc(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        var offset = IstanbulTz.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    private static bool IsOverlapConstraintViolation(DbUpdateException ex)
    {
        return ex.InnerException is PostgresException pg &&
               (pg.SqlState == "23P01" || string.Equals(pg.ConstraintName, "session_no_overlap", StringComparison.Ordinal));
    }

    private static TimeZoneInfo ResolveIstanbulTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul"); }
        catch { return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time"); }
    }
}
