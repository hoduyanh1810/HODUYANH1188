using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using MvcMovie.Data;
using MvcMovie.Models;

namespace MvcMovie.Services;

public static class ActionPermissionSynchronizer
{
    private const string AdminRoleName = "Admin";

    public static async Task SyncAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var services = scope.ServiceProvider;
        var dbContext = services.GetRequiredService<ApplicationDbContext>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var actionDescriptors = services.GetRequiredService<IActionDescriptorCollectionProvider>();

        if (!await HasPermissionTableAsync(dbContext))
            return;

        var discoveredActions = actionDescriptors.ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>()
            .Where(action => !IsExempt(action))
            .Select(action => new ActionKey(action.ControllerName, action.ActionName))
            .Distinct()
            .ToHashSet();

        var existingPermissions = await dbContext.ActionPermissions.ToListAsync();
        var existingByKey = existingPermissions.ToDictionary(
            permission => new ActionKey(permission.ControllerName, permission.ActionName));

        var stalePermissions = existingPermissions
            .Where(permission => !discoveredActions.Contains(new ActionKey(permission.ControllerName, permission.ActionName)))
            .ToList();
        if (stalePermissions.Count > 0)
            dbContext.ActionPermissions.RemoveRange(stalePermissions);

        var newPermissions = discoveredActions
            .Where(action => !existingByKey.ContainsKey(action))
            .Select(action => new ActionPermission
            {
                ControllerName = action.ControllerName,
                ActionName = action.ActionName
            })
            .ToList();
        if (newPermissions.Count > 0)
            dbContext.ActionPermissions.AddRange(newPermissions);

        if (stalePermissions.Count > 0 || newPermissions.Count > 0)
            await dbContext.SaveChangesAsync();

        if (newPermissions.Count == 0)
            return;

        var adminRole = await roleManager.FindByNameAsync(AdminRoleName);
        if (adminRole is null)
            return;

        var newPermissionIds = newPermissions.Select(permission => permission.Id).ToArray();
        var alreadyGranted = await dbContext.RoleActionPermissions
            .Where(permission => permission.RoleId == adminRole.Id
                && newPermissionIds.Contains(permission.ActionPermissionId))
            .Select(permission => permission.ActionPermissionId)
            .ToListAsync();
        var alreadyGrantedSet = alreadyGranted.ToHashSet();

        var grants = newPermissions
            .Where(permission => !alreadyGrantedSet.Contains(permission.Id))
            .Select(permission => new RoleActionPermission
            {
                RoleId = adminRole.Id,
                ActionPermissionId = permission.Id
            })
            .ToList();

        if (grants.Count > 0)
        {
            dbContext.RoleActionPermissions.AddRange(grants);
            await dbContext.SaveChangesAsync();
        }
    }

    private static bool IsExempt(ControllerActionDescriptor action) =>
        action.ControllerTypeInfo.IsDefined(typeof(DynamicPermissionExemptAttribute), inherit: true)
        || action.MethodInfo.IsDefined(typeof(DynamicPermissionExemptAttribute), inherit: true)
        || action.ControllerTypeInfo.IsDefined(typeof(AllowAnonymousAttribute), inherit: true)
        || action.MethodInfo.IsDefined(typeof(AllowAnonymousAttribute), inherit: true);

    private static async Task<bool> HasPermissionTableAsync(ApplicationDbContext dbContext)
    {
        var connection = dbContext.Database.GetDbConnection();
        var shouldCloseConnection = connection.State != System.Data.ConnectionState.Open;
        if (shouldCloseConnection)
            await dbContext.Database.OpenConnectionAsync();

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'ActionPermissions'";
            var result = await command.ExecuteScalarAsync();
            return Convert.ToInt32(result) > 0;
        }
        finally
        {
            if (shouldCloseConnection)
                await dbContext.Database.CloseConnectionAsync();
        }
    }

    private readonly record struct ActionKey(string ControllerName, string ActionName);
}
