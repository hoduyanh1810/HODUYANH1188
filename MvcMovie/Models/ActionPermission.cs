using System.ComponentModel.DataAnnotations;

namespace MvcMovie.Models;

public sealed class ActionPermission
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string ControllerName { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string ActionName { get; set; } = string.Empty;
}
