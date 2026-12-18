namespace RegalElfajr.Api.Domain;

/// <summary>Identity role names. <c>User</c> is implicit: every account is a user, so the role is not assigned.</summary>
public static class AppRoles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Admin = "Admin";
    public const string User = "User";

    public static readonly IReadOnlyList<string> All = [SuperAdmin, Admin, User];
}
