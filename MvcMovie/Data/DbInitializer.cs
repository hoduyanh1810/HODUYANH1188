using Microsoft.AspNetCore.Identity;

namespace MvcMovie.Data;

public static class DbInitializer
{
    private const string AdminEmail = "admin@humg.edu.vn";
    private const string AdminPassword = "Admin@123";
    private const string AdminRole = "Admin";

    public static async Task SeedUsersAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        if (!await roleManager.RoleExistsAsync(AdminRole))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole(AdminRole));
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not create the {AdminRole} role: {string.Join(", ", roleResult.Errors.Select(error => error.Description))}");
            }
        }

        var user = await userManager.FindByEmailAsync(AdminEmail)
            ?? await userManager.FindByNameAsync(AdminEmail);
        if (user is null)
        {
            user = new IdentityUser
            {
                UserName = AdminEmail,
                Email = AdminEmail,
                EmailConfirmed = true,
                LockoutEnabled = false,
                LockoutEnd = null
            };

            var createResult = await userManager.CreateAsync(user, AdminPassword);
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not create the default administrator: {string.Join(", ", createResult.Errors.Select(error => error.Description))}");
            }
        }
        else
        {
            // Repair legacy admin accounts in place; never require manually deleting the Identity database.
            user.UserName = AdminEmail;
            user.Email = AdminEmail;
            user.EmailConfirmed = true;
            user.LockoutEnabled = false;
            user.LockoutEnd = null;
            user.AccessFailedCount = 0;

            var updateResult = await userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not repair the default administrator account: {string.Join(", ", updateResult.Errors.Select(error => error.Description))}");
            }

            // This seeded administrator is intentionally restored to the documented default credential at startup.
            var resetToken = await userManager.GeneratePasswordResetTokenAsync(user);
            var resetResult = await userManager.ResetPasswordAsync(user, resetToken, AdminPassword);
            if (!resetResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not reset the default administrator password: {string.Join(", ", resetResult.Errors.Select(error => error.Description))}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, AdminRole))
        {
            var roleResult = await userManager.AddToRoleAsync(user, AdminRole);
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not assign the {AdminRole} role: {string.Join(", ", roleResult.Errors.Select(error => error.Description))}");
            }
        }
    }
}
