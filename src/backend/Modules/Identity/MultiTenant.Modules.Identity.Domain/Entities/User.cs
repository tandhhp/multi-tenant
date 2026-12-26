using MultiTenant.BuildingBlocks.Domain;

namespace MultiTenant.Modules.Identity.Domain.Entities;

public sealed class User : Entity
{
    public string Email { get; private set; } = default!;
    public string PasswordHash { get; private set; } = default!;
    public string FullName { get; private set; } = default!;
    public bool IsSuperAdmin { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime? LastLoginAtUtc { get; private set; }

    private User() { }

    public User(string email, string passwordHash, string fullName, bool isSuperAdmin = false)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new DomainException("identity.invalid_email", "Email is required.");
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException("identity.invalid_name", "FullName is required.");

        Email = NormalizeEmail(email);
        PasswordHash = passwordHash;
        FullName = fullName.Trim();
        IsSuperAdmin = isSuperAdmin;
        IsActive = true;
    }

    public void RecordLogin(DateTime utcNow) => LastLoginAtUtc = utcNow;
    public void SetActive(bool active) => IsActive = active;
    public void UpdateProfile(string fullName) => FullName = fullName.Trim();
    public void ChangePasswordHash(string hash) => PasswordHash = hash;

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}

public sealed class RefreshToken : Entity
{
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = default!;
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }

    private RefreshToken() { }

    public RefreshToken(Guid userId, string tokenHash, DateTime expiresAtUtc)
    {
        UserId = userId;
        TokenHash = tokenHash;
        ExpiresAtUtc = expiresAtUtc;
    }

    public bool IsActive(DateTime utcNow) => RevokedAtUtc is null && ExpiresAtUtc > utcNow;
    public void Revoke(DateTime utcNow) => RevokedAtUtc = utcNow;
}
