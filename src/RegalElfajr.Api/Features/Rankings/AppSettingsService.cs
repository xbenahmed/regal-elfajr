using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Reads and updates app-wide settings (currently <see cref="AppSettingKeys.HijriOffset"/>).</summary>
public sealed class AppSettingsService(
    AppDbContext db,
    IMemoryCache cache,
    TimeProvider time,
    ILogger<AppSettingsService> logger)
{
    private const string CacheKey = "app-setting:hijri-offset";

    public async Task<int> GetHijriOffsetAsync(CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKey, out int cached))
        {
            return cached;
        }

        var row = await db.AppSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == AppSettingKeys.HijriOffset, ct);
        var offset = ParseOffset(row?.Value);
        cache.Set(CacheKey, offset);
        return offset;
    }

    public async Task SetHijriOffsetAsync(int offset, CancellationToken ct = default)
    {
        if (offset < -1 || offset > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "Hijri offset must be -1, 0, or 1.");
        }

        var now = time.GetUtcNow();
        var row = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == AppSettingKeys.HijriOffset, ct);
        var text = offset.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (row is null)
        {
            db.AppSettings.Add(new AppSetting
            {
                Key = AppSettingKeys.HijriOffset,
                Value = text,
                UpdatedAt = now,
            });
        }
        else
        {
            row.Value = text;
            row.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
        cache.Set(CacheKey, offset);
    }

    private int ParseOffset(string? raw)
    {
        if (raw is null)
        {
            return 0;
        }
        if (int.TryParse(raw, out var value) && value is >= -1 and <= 1)
        {
            return value;
        }
        logger.LogWarning("Invalid stored HijriOffset value {Value}; defaulting to 0", raw);
        return 0;
    }
}
