using Microsoft.EntityFrameworkCore;
using Seramik.Application.Modules.Orders;
using Seramik.Domain.Modules.Orders;
using Seramik.Infrastructure.Persistence;

namespace Seramik.Infrastructure.Modules.Orders;

public sealed class AddressService : IAddressService
{
    private readonly AppDbContext _db;

    public AddressService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<AddressDto>> GetMyAddressesAsync(Guid userId, CancellationToken ct = default)
    {
        return await _db.Addresses
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.CreatedAt)
            .Select(a => new AddressDto(
                a.Id, a.FirstName, a.LastName, a.Phone,
                a.AddressLine1, a.AddressLine2, a.City, a.District,
                a.PostalCode, a.Country, a.IsDefault))
            .ToListAsync(ct);
    }

    public async Task<Guid> CreateAddressAsync(Guid userId, UpsertAddressRequest request, CancellationToken ct = default)
    {
        if (request.IsDefault)
        {
            await ClearDefaultAsync(userId, ct);
        }

        var address = new Address
        {
            UserId = userId,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Phone = request.Phone.Trim(),
            AddressLine1 = request.AddressLine1.Trim(),
            AddressLine2 = request.AddressLine2?.Trim(),
            City = request.City.Trim(),
            District = request.District.Trim(),
            PostalCode = request.PostalCode?.Trim(),
            Country = "Türkiye",
            IsDefault = request.IsDefault
        };

        _db.Addresses.Add(address);
        await _db.SaveChangesAsync(ct);
        return address.Id;
    }

    public async Task UpdateAddressAsync(Guid userId, Guid addressId, UpsertAddressRequest request, CancellationToken ct = default)
    {
        var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Adres bulunamadı.");

        if (request.IsDefault && !address.IsDefault)
        {
            await ClearDefaultAsync(userId, ct);
        }

        address.FirstName = request.FirstName.Trim();
        address.LastName = request.LastName.Trim();
        address.Phone = request.Phone.Trim();
        address.AddressLine1 = request.AddressLine1.Trim();
        address.AddressLine2 = request.AddressLine2?.Trim();
        address.City = request.City.Trim();
        address.District = request.District.Trim();
        address.PostalCode = request.PostalCode?.Trim();
        address.IsDefault = request.IsDefault;

        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAddressAsync(Guid userId, Guid addressId, CancellationToken ct = default)
    {
        var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Adres bulunamadı.");

        address.IsDeleted = true;
        await _db.SaveChangesAsync(ct);
    }

    private async Task ClearDefaultAsync(Guid userId, CancellationToken ct)
    {
        await _db.Addresses
            .Where(a => a.UserId == userId && a.IsDefault)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDefault, false), ct);
    }
}
