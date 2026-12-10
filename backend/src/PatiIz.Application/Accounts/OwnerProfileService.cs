using Microsoft.EntityFrameworkCore;
using PatiIz.Application.Abstractions;

namespace PatiIz.Application.Accounts;

public sealed class OwnerProfileService(IAppDbContext db, TimeProvider clock)
{
    /// <summary>
    /// Giriş başarılı olduğunda profili ekler veya günceller. Aynı anda iki giriş yarışsa da tek satır kalır
    /// (INSERT … ON CONFLICT).
    /// </summary>
    public async Task RecordSignInAsync(string subject, string email, bool emailVerified, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO owner_profiles (subject, email, email_verified, created_at_utc, last_sign_in_at_utc)
            VALUES ({subject}, {email}, {emailVerified}, {now}, {now})
            ON CONFLICT (subject) DO UPDATE
               SET email = EXCLUDED.email,
                   email_verified = EXCLUDED.email_verified,
                   last_sign_in_at_utc = EXCLUDED.last_sign_in_at_utc
            """, ct);
    }

    /// <summary>Bildirim gönderilebilecek, doğrulanmış e-posta; yoksa null.</summary>
    public Task<string?> FindVerifiedEmailAsync(string subject, CancellationToken ct) =>
        db.OwnerProfiles.AsNoTracking()
            .Where(p => p.Subject == subject && p.EmailVerified)
            .Select(p => p.Email)
            .SingleOrDefaultAsync(ct);
}
