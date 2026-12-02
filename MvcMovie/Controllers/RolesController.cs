using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MvcMovie.Models;
using MvcMovie.Services;

namespace MvcMovie.Controllers;

[Authorize(Roles = "Admin")]
[DynamicPermissionExempt]
public sealed class RolesController : Controller
{
    private const string ProtectedRoleName = "Admin";
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UserManager<IdentityUser> _userManager;

    public RolesController(
        RoleManager<IdentityRole> roleManager,
        UserManager<IdentityUser> userManager)
    {
        _roleManager = roleManager;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var roles = await _roleManager.Roles
            .OrderBy(role => role.Name)
            .ToListAsync();
        var model = new List<RoleListItemViewModel>(roles.Count);

        foreach (var role in roles)
        {
            var users = await _userManager.GetUsersInRoleAsync(role.Name!);
            model.Add(new RoleListItemViewModel
            {
                RoleId = role.Id,
                RoleName = role.Name ?? string.Empty,
                UserCount = users.Count,
                IsProtected = IsProtectedRole(role.Name)
            });
        }

        return View(model);
    }

    [HttpGet]
    public IActionResult Create() => View(new RoleFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RoleFormViewModel model)
    {
        model.RoleName = model.RoleName?.Trim() ?? string.Empty;
        ValidateRoleName(model.RoleName);

        if (!ModelState.IsValid)
            return View(model);

        if (await _roleManager.RoleExistsAsync(model.RoleName))
        {
            ModelState.AddModelError(nameof(model.RoleName), "Tên Role này đã tồn tại.");
            return View(model);
        }

        var result = await _roleManager.CreateAsync(new IdentityRole(model.RoleName));
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(model);
        }

        TempData["StatusMessage"] = $"Đã tạo Role '{model.RoleName}'.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return NotFound();

        var role = await _roleManager.FindByIdAsync(id);
        if (role is null)
            return NotFound();

        return View(new RoleFormViewModel { RoleId = role.Id, RoleName = role.Name ?? string.Empty });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, RoleFormViewModel model)
    {
        if (id != model.RoleId)
            return NotFound();

        var role = await _roleManager.FindByIdAsync(id);
        if (role is null)
            return NotFound();

        model.RoleName = model.RoleName?.Trim() ?? string.Empty;
        ValidateRoleName(model.RoleName);

        if (IsProtectedRole(role.Name) && !string.Equals(role.Name, model.RoleName, StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.RoleName), "Không thể đổi tên Role Admin mặc định.");
        }

        if (!string.Equals(_roleManager.NormalizeKey(role.Name), _roleManager.NormalizeKey(model.RoleName), StringComparison.Ordinal)
            && await _roleManager.RoleExistsAsync(model.RoleName))
        {
            ModelState.AddModelError(nameof(model.RoleName), "Tên Role này đã tồn tại.");
        }

        if (!ModelState.IsValid)
            return View(model);

        if (string.Equals(role.Name, model.RoleName, StringComparison.Ordinal))
        {
            TempData["StatusMessage"] = "Không có thay đổi nào cần lưu.";
            return RedirectToAction(nameof(Index));
        }

        role.Name = model.RoleName;
        var result = await _roleManager.UpdateAsync(role);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(model);
        }

        TempData["StatusMessage"] = $"Đã cập nhật Role thành '{role.Name}'.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return NotFound();

        var role = await _roleManager.FindByIdAsync(id);
        if (role is null)
            return NotFound();

        var users = await _userManager.GetUsersInRoleAsync(role.Name!);
        return View(CreateDeleteViewModel(role, users.Count));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(RoleDeleteViewModel model)
    {
        var role = await _roleManager.FindByIdAsync(model.RoleId);
        if (role is null)
            return NotFound();

        var users = await _userManager.GetUsersInRoleAsync(role.Name!);
        var deleteModel = CreateDeleteViewModel(role, users.Count);

        if (deleteModel.IsProtected)
        {
            deleteModel.ErrorMessage = "Không thể xóa Role Admin mặc định.";
            return View(deleteModel);
        }

        if (users.Count > 0)
        {
            deleteModel.ErrorMessage = $"Không thể xóa Role đang được {users.Count} người dùng sử dụng.";
            return View(deleteModel);
        }

        var result = await _roleManager.DeleteAsync(role);
        if (!result.Succeeded)
        {
            deleteModel.ErrorMessage = string.Join(" ", result.Errors.Select(error => error.Description));
            return View(deleteModel);
        }

        TempData["StatusMessage"] = $"Đã xóa Role '{role.Name}'.";
        return RedirectToAction(nameof(Index));
    }

    private void ValidateRoleName(string roleName)
    {
        if (string.IsNullOrWhiteSpace(roleName))
            ModelState.AddModelError(nameof(RoleFormViewModel.RoleName), "Tên Role không được để trống.");
        else if (roleName.Length > 256)
            ModelState.AddModelError(nameof(RoleFormViewModel.RoleName), "Tên Role không được vượt quá 256 ký tự.");
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
            ModelState.AddModelError(string.Empty, error.Description);
    }

    private static bool IsProtectedRole(string? roleName) =>
        string.Equals(roleName, ProtectedRoleName, StringComparison.OrdinalIgnoreCase);

    private static RoleDeleteViewModel CreateDeleteViewModel(IdentityRole role, int userCount) => new()
    {
        RoleId = role.Id,
        RoleName = role.Name ?? string.Empty,
        UserCount = userCount,
        IsProtected = IsProtectedRole(role.Name)
    };
}
