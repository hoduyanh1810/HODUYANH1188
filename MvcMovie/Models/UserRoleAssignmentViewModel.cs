namespace MvcMovie.Models;

public sealed class UserRoleAssignmentViewModel
{
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<RoleAssignmentOptionViewModel> Roles { get; set; } = [];
}

public sealed class RoleAssignmentOptionViewModel
{
    public string RoleId { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public bool IsSelected { get; set; }
}
