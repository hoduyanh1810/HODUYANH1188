using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MvcMovie.Models;
using MvcMovie.Services;

namespace MvcMovie.Controllers;

[Authorize(Roles = "Admin")]
[DynamicPermissionExempt]
public sealed class UsersController : Controller
{
    private const string AdminRoleName = "Admin";
    private readonly UserManager<IdentityUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public UsersController(
        UserManager<IdentityUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<IActionResult> Index()
    {
        var users = await _userManager.Users
            .OrderBy(user => user.UserName)
            .ToListAsync();
        var model = new List<UserRoleListItemViewModel>(users.Count);

        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            model.Add(new UserRoleListItemViewModel
            {
                UserId = user.Id,
                UserName = user.UserName ?? string.Empty,
                Email = user.Email ?? string.Empty,
                Roles = roles.OrderBy(role => role).ToArray()
            });
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ManageRoles(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return NotFound();

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound();

        var model = await CreateAssignmentModelAsync(user);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ManageRoles(string id, UserRoleAssignmentViewModel model)
    {
        if (!string.Equals(id, model.UserId, StringComparison.Ordinal))
            return BadRequest();

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound();

        var availableRoles = await _roleManager.Roles
            .OrderBy(role => role.Name)
            .ToListAsync();
        var postedRoles = model.Roles ?? [];
        var postedRoleIds = postedRoles.Select(role => role.RoleId).ToArray();
        var validRoleIds = availableRoles.Select(role => role.Id).ToHashSet(StringComparer.Ordinal);

        if (postedRoleIds.Length != validRoleIds.Count
            || postedRoleIds.Distinct(StringComparer.Ordinal).Count() != postedRoleIds.Length
            || postedRoleIds.Any(roleId => !validRoleIds.Contains(roleId)))
        {
            ModelState.AddModelError(string.Empty, "Danh sách Role gửi lên không hợp lệ hoặc đã thay đổi. Vui lòng tải lại trang.");
            return View(await CreateAssignmentModelAsync(user, postedRoleIds.Where(validRoleIds.Contains).ToHashSet(StringComparer.Ordinal)));
        }

        var selectedRoleIds = postedRoles
            .Where(role => role.IsSelected)
            .Select(role => role.RoleId)
            .ToHashSet(StringComparer.Ordinal);
        var desiredRoleNames = availableRoles
            .Where(role => selectedRoleIds.Contains(role.Id))
            .Select(role => role.Name!)
            .ToArray();
        var desiredRoleKeys = desiredRoleNames
            .Select(_roleManager.NormalizeKey)
            .ToHashSet(StringComparer.Ordinal);
        var currentRoleNames = await _userManager.GetRolesAsync(user);
        var currentRoleKeys = currentRoleNames
            .Select(_roleManager.NormalizeKey)
            .ToHashSet(StringComparer.Ordinal);
        var rolesToAdd = desiredRoleNames
            .Where(roleName => !currentRoleKeys.Contains(_roleManager.NormalizeKey(roleName)))
            .ToArray();
        var rolesToRemove = currentRoleNames
            .Where(roleName => !desiredRoleKeys.Contains(_roleManager.NormalizeKey(roleName)))
            .ToArray();

        if (rolesToRemove.Any(IsAdminRole)
            && string.Equals(User.FindFirstValue(ClaimTypes.NameIdentifier), user.Id, StringComparison.Ordinal))
        {
            ModelState.AddModelError(string.Empty, "Bạn không thể gỡ Role Admin của chính tài khoản đang đăng nhập.");
            return View(await CreateAssignmentModelAsync(user, selectedRoleIds));
        }

        if (rolesToRemove.Any(IsAdminRole))
        {
            var admins = await _userManager.GetUsersInRoleAsync(AdminRoleName);
            if (admins.Count <= 1)
            {
                ModelState.AddModelError(string.Empty, "Không thể gỡ Role Admin khỏi người dùng cuối cùng có quyền quản trị.");
                return View(await CreateAssignmentModelAsync(user, selectedRoleIds));
            }
        }

        if (rolesToAdd.Length > 0)
        {
            var addResult = await _userManager.AddToRolesAsync(user, rolesToAdd);
            if (!addResult.Succeeded)
            {
                TempData["ErrorMessage"] = FormatIdentityErrors(addResult);
                return RedirectToAction(nameof(ManageRoles), new { id = user.Id });
            }
        }

        if (rolesToRemove.Length > 0)
        {
            var removeResult = await _userManager.RemoveFromRolesAsync(user, rolesToRemove);
            if (!removeResult.Succeeded)
            {
                TempData["ErrorMessage"] = rolesToAdd.Length > 0
                    ? $"Đã gán Role mới nhưng không gỡ được Role cũ: {FormatIdentityErrors(removeResult)}"
                    : FormatIdentityErrors(removeResult);
                return RedirectToAction(nameof(ManageRoles), new { id = user.Id });
            }
        }

        TempData["StatusMessage"] = "Đã cập nhật Role cho người dùng.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<UserRoleAssignmentViewModel> CreateAssignmentModelAsync(
        IdentityUser user,
        HashSet<string>? selectedRoleIds = null)
    {
        var availableRoles = await _roleManager.Roles
            .OrderBy(role => role.Name)
            .ToListAsync();

        if (selectedRoleIds is null)
        {
            var currentRoleNames = await _userManager.GetRolesAsync(user);
            var currentRoleKeys = currentRoleNames
                .Select(_roleManager.NormalizeKey)
                .ToHashSet(StringComparer.Ordinal);
            selectedRoleIds = availableRoles
                .Where(role => currentRoleKeys.Contains(_roleManager.NormalizeKey(role.Name)))
                .Select(role => role.Id)
                .ToHashSet(StringComparer.Ordinal);
        }

        return new UserRoleAssignmentViewModel
        {
            UserId = user.Id,
            UserName = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            Roles = availableRoles.Select(role => new RoleAssignmentOptionViewModel
            {
                RoleId = role.Id,
                RoleName = role.Name ?? string.Empty,
                IsSelected = selectedRoleIds.Contains(role.Id)
            }).ToList()
        };
    }

    private bool IsAdminRole(string roleName) =>
        string.Equals(_roleManager.NormalizeKey(roleName), _roleManager.NormalizeKey(AdminRoleName), StringComparison.Ordinal);

    private static string FormatIdentityErrors(IdentityResult result) =>
        string.Join(" ", result.Errors.Select(error => error.Description));
}
