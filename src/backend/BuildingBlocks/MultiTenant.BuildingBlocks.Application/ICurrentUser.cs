namespace MultiTenant.BuildingBlocks.Application;

public interface ICurrentUser
{
    Guid? UserId { get; }
    string? Email { get; }
    bool IsAuthenticated { get; }
    bool IsSuperAdmin { get; }
    IReadOnlySet<string> Permissions { get; }
    bool HasPermission(string permission);
}
