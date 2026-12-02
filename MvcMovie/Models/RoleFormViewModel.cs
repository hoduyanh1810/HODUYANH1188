using System.ComponentModel.DataAnnotations;

namespace MvcMovie.Models;

public sealed class RoleFormViewModel
{
    public string? RoleId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên Role.")]
    [StringLength(256, ErrorMessage = "Tên Role không được vượt quá 256 ký tự.")]
    [Display(Name = "Tên Role")]
    public string RoleName { get; set; } = string.Empty;
}
