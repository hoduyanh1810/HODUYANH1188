using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using MvcMovie.Data;

namespace MvcMovie.Services;

public sealed class DynamicActionAuthorizationFilter : IAsyncAuthorizationFilter
{
    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public DynamicActionAuthorizationFilter(
        ApplicationDbContext dbContext,
        UserManager<IdentityUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.ActionDescriptor is not ControllerActionDescriptor action)
            return;

        if (action.ControllerTypeInfo.IsDefined(typeof(DynamicPermissionExemptAttribute), inherit: true)
            || action.MethodInfo.IsDefined(typeof(DynamicPermissionExemptAttribute), inherit: true)
            || action.ControllerTypeInfo.IsDefined(typeof(AllowAnonymousAttribute), inherit: true)
            || action.MethodInfo.IsDefined(typeof(AllowAnonymousAttribute), inherit: true))
        {
            return;
        }

        if (context.HttpContext.User.Identity?.IsAuthenticated != true)
        {
            context.Result = new ChallengeResult();
            return;
        }

        var userId = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = string.IsNullOrWhiteSpace(userId)
            ? null
            : await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            context.Result = new ForbidResult();
            return;
        }

        var roleNames = await _userManager.GetRolesAsync(user);
        if (roleNames.Count == 0)
        {
            context.Result = new ForbidResult();
            return;
        }

        var roleIds = await _roleManager.Roles
            .Where(role => role.Name != null && roleNames.Contains(role.Name))
            .Select(role => role.Id)
            .ToListAsync();
        if (roleIds.Count == 0)
        {
            context.Result = new ForbidResult();
            return;
        }

        var permissionId = await _dbContext.ActionPermissions
            .Where(permission => permission.ControllerName == action.ControllerName
                && permission.ActionName == action.ActionName)
            .Select(permission => (int?)permission.Id)
            .SingleOrDefaultAsync();

        if (permissionId is null)
        {
            context.Result = new ForbidResult();
            return;
        }

        var isGranted = await _dbContext.RoleActionPermissions
            .AnyAsync(permission => permission.ActionPermissionId == permissionId.Value
                && roleIds.Contains(permission.RoleId));

        if (!isGranted)
            context.Result = new ForbidResult();
    }
}
