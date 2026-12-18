using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Admin;

public sealed class DbSizeDto
{
    public double UsedMb { get; init; }
    public int QuotaMb { get; init; }
    public double Percent { get; init; }
    /// <summary>ok (&lt; 70%), warning (70–89%), or critical (&gt;= 90%).</summary>
    public string Level { get; init; } = "ok";
}

/// <summary>System health metrics for SuperAdmin only (database storage vs configured quota).</summary>
[ApiController]
[Authorize(Policy = AdminPolicies.SuperAdminOnly)]
[Route("api/admin/system")]
[EnableRateLimiting(RateLimitPolicies.Admin)]
public class AdminSystemController(AppDbContext db, IConfiguration config) : ControllerBase
{
    [HttpGet("db-size")]
    public async Task<IActionResult> DbSize(CancellationToken ct)
    {
        var quotaMb = Math.Max(1, config.GetValue<int?>("Database:QuotaMb") ?? 1024);
        double usedMb = 0;

        if (db.Database.IsSqlServer())
        {
            var conn = db.Database.GetDbConnection();
            var shouldClose = conn.State != System.Data.ConnectionState.Open;
            if (shouldClose) await conn.OpenAsync(ct);
            try
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT CAST(COALESCE(SUM(size), 0) AS float) * 8.0 / 1024.0 FROM sys.database_files WHERE type = 0";
                var result = await cmd.ExecuteScalarAsync(ct);
                usedMb = result is double d ? d : Convert.ToDouble(result ?? 0);
            }
            finally
            {
                if (shouldClose) await conn.CloseAsync();
            }
        }

        usedMb = Math.Round(usedMb, 2);
        var percent = Math.Round(usedMb / quotaMb * 100.0, 1);
        var level = percent >= 90.0 ? "critical" : percent >= 70.0 ? "warning" : "ok";

        return Ok(new DbSizeDto
        {
            UsedMb = usedMb,
            QuotaMb = quotaMb,
            Percent = percent,
            Level = level,
        });
    }
}
