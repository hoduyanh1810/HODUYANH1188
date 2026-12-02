using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MvcMovie.Data;
using MvcMovie.Models;
using MvcMovie.Services;

namespace MvcMovie.Controllers;

[Authorize(Roles = "Admin")]
[DynamicPermissionExempt]
public sealed class PermissionsController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly RoleManager<IdentityRole> _roleManager;

    public PermissionsController(
        ApplicationDbContext dbContext,
        RoleManager<IdentityRole> roleManager)
    {
        _dbContext = dbContext;
        _roleManager = roleManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? roleId)
    {
        var roles = await _roleManager.Roles
            .OrderBy(role => role.Name)
            .ToListAsync();
        if (roles.Count == 0)
            return View(new RolePermissionManagementViewModel());

        var selectedRole = roles.FirstOrDefault(role => role.Id == roleId)
            ?? roles.FirstOrDefault(role => string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase))
            ?? roles[0];

        return View(await BuildViewModelAsync(roles, selectedRole.Id));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(string? roleId, List<int>? grantedPermissionIds)
    {
        var role = string.IsNullOrWhiteSpace(roleId)
            ? null
            : await _roleManager.FindByIdAsync(roleId);
        if (role is null)
        {
            TempData["ErrorMessage"] = "Role được chọn không tồn tại.";
            return RedirectToAction(nameof(Index));
        }

        var selectedIds = grantedPermissionIds ?? [];
        var allPermissionIds = await _dbContext.ActionPermissions
            .Select(permission => permission.Id)
            .ToListAsync();
        var validIds = allPermissionIds.ToHashSet();

        if (selectedIds.Distinct().Count() != selectedIds.Count
            || selectedIds.Any(permissionId => !validIds.Contains(permissionId)))
        {
            TempData["ErrorMessage"] = "Danh sách quyền gửi lên không hợp lệ. Vui lòng tải lại trang.";
            return RedirectToAction(nameof(Index), new { roleId = role.Id });
        }

        var selectedSet = selectedIds.ToHashSet();
        var currentGrants = await _dbContext.RoleActionPermissions
            .Where(permission => permission.RoleId == role.Id)
            .ToListAsync();
        var currentSet = currentGrants
            .Select(permission => permission.ActionPermissionId)
            .ToHashSet();

        _dbContext.RoleActionPermissions.RemoveRange(
            currentGrants.Where(permission => !selectedSet.Contains(permission.ActionPermissionId)));
        _dbContext.RoleActionPermissions.AddRange(
            selectedSet.Except(currentSet).Select(permissionId => new RoleActionPermission
            {
                RoleId = role.Id,
                ActionPermissionId = permissionId
            }));

        await _dbContext.SaveChangesAsync();
        TempData["StatusMessage"] = $"Đã cập nhật quyền truy cập cho Role '{role.Name}'.";
        return RedirectToAction(nameof(Index), new { roleId = role.Id });
    }

    private async Task<RolePermissionManagementViewModel> BuildViewModelAsync(
        IReadOnlyCollection<IdentityRole> roles,
        string selectedRoleId)
    {
        var grantedIds = await _dbContext.RoleActionPermissions
            .Where(permission => permission.RoleId == selectedRoleId)
            .Select(permission => permission.ActionPermissionId)
            .ToHashSetAsync();
        var actions = await _dbContext.ActionPermissions
            .OrderBy(permission => permission.ControllerName)
            .ThenBy(permission => permission.ActionName)
            .Select(permission => new ActionPermissionRowViewModel
            {
                PermissionId = permission.Id,
                ControllerName = permission.ControllerName,
                ActionName = permission.ActionName
            })
            .ToListAsync();

        foreach (var action in actions)
            action.IsGranted = grantedIds.Contains(action.PermissionId);

        return new RolePermissionManagementViewModel
        {
            SelectedRoleId = selectedRoleId,
            Roles = roles.Select(role => new RoleOptionViewModel
            {
                RoleId = role.Id,
                RoleName = role.Name ?? string.Empty
            }).ToList(),
            Actions = actions
        };
    }
}
