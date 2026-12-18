using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace RegalElfajr.Api.Data;

/// <summary>
/// Environment <c>E2E</c> only (Playwright, <c>npm run e2e</c>): drops and re-creates a throwaway SQL Server database
/// from the real migrations, so every E2E run starts empty and also proves the migrations apply on SQL Server.
/// Guarded twice: the environment must be <c>E2E</c> and the database name must end with <c>_E2E</c>, so it can never
/// touch the dev or production database.
/// </summary>
public static class E2EDatabase
{
    public const string Environment = "E2E";
    private const string RequiredSuffix = "_E2E";

    public static async Task ResetAsync(WebApplication app)
    {
        if (!app.Environment.IsEnvironment(Environment))
        {
            throw new InvalidOperationException("E2EDatabase.ResetAsync runs only in the E2E environment.");
        }

        var connection = app.Configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("E2E needs ConnectionStrings:Default (set by playwright.config.ts).");
        var database = new SqlConnectionStringBuilder(connection).InitialCatalog;
        if (!database.EndsWith(RequiredSuffix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Refusing to reset '{database}': an E2E database name must end with {RequiredSuffix}.");
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
        app.Logger.LogInformation("E2E database {Database} dropped and migrated.", database);
    }
}
