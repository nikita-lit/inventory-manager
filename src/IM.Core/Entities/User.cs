namespace IM.Core.Entities;

public enum UserRole
{
    Admin = 1,
    WarehouseWorker = 2,
    Service = 3
}

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; }

    // Raised when the role or password changes, so tokens issued before stop working.
    public int TokenVersion { get; set; }
}
