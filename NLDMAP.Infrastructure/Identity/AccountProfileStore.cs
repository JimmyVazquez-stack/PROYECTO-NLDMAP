using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NLDMAP.Application.Accounts;
using NLDMAP.Application.Administration;
using NLDMAP.Infrastructure.Persistence;

namespace NLDMAP.Infrastructure.Identity;

internal sealed class AccountProfileStore(IDbContextFactory<ApplicationDbContext> contexts, IDataProtectionProvider protection)
    : IAccountProfileStore
{
    private readonly IDataProtector curp = protection.CreateProtector("NLDMAP.AccountProfile.Curp.v1");
    private readonly IDataProtector address = protection.CreateProtector("NLDMAP.AccountProfile.StreetAddress.v1");
    private readonly IDataProtector postalCode = protection.CreateProtector("NLDMAP.AccountProfile.PostalCode.v1");

    public async Task<AccountProfileDetails> GetAsync(ActorSession actor, CancellationToken cancellation)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellation);
        await RequireActiveAsync(db, actor, cancellation);
        var row = await db.AccountDemographics.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == actor.UserId, cancellation);
        var hasPhoto = await db.AccountProfilePhotos.AnyAsync(x => x.UserId == actor.UserId, cancellation);

        return new(row is null ? new() : new()
        {
            Curp = row.ProtectedCurp is { } value ? curp.Unprotect(value) : null,
            StreetAddress = row.ProtectedStreetAddress is { } street ? address.Unprotect(street) : null,
            PostalCode = row.ProtectedPostalCode is { } code ? postalCode.Unprotect(code) : null,
            Sex = row.Sex, BirthYear = row.BirthYear, Municipality = row.Municipality, State = row.State,
            Country = row.Country, Occupation = row.Occupation, Education = row.Education
        }, hasPhoto);
    }

    public async Task SaveAsync(ActorSession actor, AccountDemographics values, CancellationToken cancellation)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellation);
        await RequireActiveAsync(db, actor, cancellation);
        var encryptedCurp = values.Curp is { } value ? curp.Protect(value) : null;
        var encryptedAddress = values.StreetAddress is { } street ? address.Protect(street) : null;
        var encryptedPostalCode = values.PostalCode is { } code ? postalCode.Protect(code) : null;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "AccountDemographics" ("UserId", "ProtectedCurp", "Sex", "BirthYear", "ProtectedStreetAddress",
                "ProtectedPostalCode", "Municipality", "State", "Country", "Occupation", "Education")
            VALUES ({actor.UserId}, {encryptedCurp}, {values.Sex}, {values.BirthYear}, {encryptedAddress},
                {encryptedPostalCode}, {values.Municipality}, {values.State}, {values.Country}, {values.Occupation}, {values.Education})
            ON CONFLICT ("UserId") DO UPDATE SET
                "ProtectedCurp" = EXCLUDED."ProtectedCurp", "Sex" = EXCLUDED."Sex", "BirthYear" = EXCLUDED."BirthYear",
                "ProtectedStreetAddress" = EXCLUDED."ProtectedStreetAddress", "ProtectedPostalCode" = EXCLUDED."ProtectedPostalCode",
                "Municipality" = EXCLUDED."Municipality", "State" = EXCLUDED."State", "Country" = EXCLUDED."Country",
                "Occupation" = EXCLUDED."Occupation", "Education" = EXCLUDED."Education"
            """, cancellation);
    }

    public async Task<byte[]?> GetPhotoAsync(ActorSession actor, CancellationToken cancellation)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellation);
        await RequireActiveAsync(db, actor, cancellation);
        return await db.AccountProfilePhotos.Where(x => x.UserId == actor.UserId).Select(x => x.Jpeg)
            .SingleOrDefaultAsync(cancellation);
    }

    public async Task SavePhotoAsync(ActorSession actor, byte[]? jpeg, CancellationToken cancellation)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellation);
        await RequireActiveAsync(db, actor, cancellation);
        if (jpeg is null)
        {
            await db.AccountProfilePhotos.Where(x => x.UserId == actor.UserId).ExecuteDeleteAsync(cancellation);
            return;
        }

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "AccountProfilePhotos" ("UserId", "Jpeg") VALUES ({actor.UserId}, {jpeg})
            ON CONFLICT ("UserId") DO UPDATE SET "Jpeg" = EXCLUDED."Jpeg"
            """, cancellation);
    }

    private static async Task RequireActiveAsync(ApplicationDbContext db, ActorSession actor, CancellationToken cancellation)
    {
        var now = DateTimeOffset.UtcNow;
        if (string.IsNullOrEmpty(actor.UserId) || string.IsNullOrEmpty(actor.SecurityStamp) ||
            !await db.Users.AnyAsync(user => user.Id == actor.UserId && user.IsActive &&
                user.SecurityStamp == actor.SecurityStamp && (!user.LockoutEnabled || user.LockoutEnd == null || user.LockoutEnd <= now),
                cancellation))
            throw new AdministrationException("Inicia sesión nuevamente para acceder a tu perfil.");
    }
}
