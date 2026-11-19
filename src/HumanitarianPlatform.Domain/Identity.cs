using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Domain;

public class Organisation : Entity
{
    public string Name { get; set; } = "";
    public OrganisationType Type { get; set; }
    public string CountryCode { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public class User : Entity
{
    public Guid? OrganisationId { get; set; }
    public Organisation? Organisation { get; set; }
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    public string PreferredLanguage { get; set; } = "en";
    public bool IsActive { get; set; } = true;
    public ICollection<UserRole> Roles { get; set; } = new List<UserRole>();
}

public class Role : Entity
{
    public string Name { get; set; } = "";
    public ICollection<RolePermission> Permissions { get; set; } = new List<RolePermission>();
}

public class Permission : Entity
{
    public string Name { get; set; } = "";
}

public class UserRole
{
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public Guid RoleId { get; set; }
    public Role? Role { get; set; }
}

public class RolePermission
{
    public Guid RoleId { get; set; }
    public Role? Role { get; set; }
    public Guid PermissionId { get; set; }
    public Permission? Permission { get; set; }
}
