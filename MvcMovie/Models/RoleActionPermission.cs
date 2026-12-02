using Microsoft.AspNetCore.Identity;

namespace MvcMovie.Models;

public sealed class RoleActionPermission
{
    public string RoleId { get; set; } = string.Empty;
    public int ActionPermissionId { get; set; }

    public IdentityRole? Role { get; set; }
    public ActionPermission? ActionPermission { get; set; }
}
