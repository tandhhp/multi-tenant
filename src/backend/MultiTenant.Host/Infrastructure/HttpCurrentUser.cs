using System.Security.Claims;
using MultiTenant.BuildingBlocks.Application;

namespace MultiTenant.Host.Infrastructure;

public sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private HashSet<string> _permissions = new(StringComparer.OrdinalIgnoreCase);

    public Guid? UserId
    {
        get
        {
            var raw = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? httpContextAccessor.HttpContext?.User.FindFirstValue("sub");
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public string? Email =>
        httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Email)
        ?? httpContextAccessor.HttpContext?.User.FindFirstValue("email");

    public bool IsAuthenticated => httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;

    public bool IsSuperAdmin =>
        string.Equals(httpContextAccessor.HttpContext?.User.FindFirstValue("is_super_admin"), "true", StringComparison.OrdinalIgnoreCase);

    public IReadOnlySet<string> Permissions => _permissions;

    public bool HasPermission(string permission) =>
        IsSuperAdmin || _permissions.Contains(permission);

    public void SetPermissions(IReadOnlySet<string> permissions)
    {
        _permissions = new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase);
    }
}
