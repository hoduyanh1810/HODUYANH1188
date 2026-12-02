namespace MvcMovie.Models;

public sealed class RoleListItemViewModel
{
    public string RoleId { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public int UserCount { get; set; }
    public bool IsProtected { get; set; }
}
