namespace RegalElfajr.Api.Features.Admin;

/// <summary>
/// The seeded super admin. Keep these in <c>dotnet user-secrets</c> (production: <c>SuperAdmin__Email</c> ... in the
/// environment), never in appsettings or git. The password is only used when the account does not exist yet.
/// </summary>
public sealed class SuperAdminOptions
{
    public const string Section = "SuperAdmin";

    public string? Email { get; set; }

    public string? Password { get; set; }

    public string? DisplayName { get; set; }
}
