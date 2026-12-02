namespace MvcMovie.Models;

public sealed class RolePermissionManagementViewModel
{
    public string? SelectedRoleId { get; set; }
    public List<RoleOptionViewModel> Roles { get; set; } = [];
    public List<ActionPermissionRowViewModel> Actions { get; set; } = [];
}

public sealed class RoleOptionViewModel
{
    public string RoleId { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
}

public sealed class ActionPermissionRowViewModel
{
    public int PermissionId { get; set; }
    public string ControllerName { get; set; } = string.Empty;
    public string ActionName { get; set; } = string.Empty;
    public bool IsGranted { get; set; }
}
