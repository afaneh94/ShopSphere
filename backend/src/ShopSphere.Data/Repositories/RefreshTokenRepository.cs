using Microsoft.EntityFrameworkCore;
using ShopSphere.Core.Entities;
using ShopSphere.Core.Interfaces.Repositories;

namespace ShopSphere.Data.Repositories;

public class RefreshTokenRepository(ShopSphereDbContext context) : Repository<RefreshToken>(context), IRefreshTokenRepository
{
    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default) =>
        Set.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public async Task<bool> TryRevokeAsync(int id, DateTime now, string reason, string? replacedByTokenHash, CancellationToken ct = default)
    {
        // UPDATE ... WHERE Id = @id AND RevokedAt IS NULL: SQL Server serializes the two writers on the row,
        // so exactly one concurrent caller sees "1 row affected".
        var affected = await Set
            .Where(t => t.Id == id && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.RevokedReason, reason)
                .SetProperty(t => t.ReplacedByTokenHash, replacedByTokenHash), ct);
        return affected == 1;
    }

    public Task<int> RevokeFamilyAsync(Guid familyId, DateTime now, string reason, CancellationToken ct = default) =>
        Set.Where(t => t.FamilyId == familyId && t.RevokedAt == null)
           .ExecuteUpdateAsync(s => s
               .SetProperty(t => t.RevokedAt, now)
               .SetProperty(t => t.RevokedReason, reason), ct);
}
