using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using MvcMovie.Data;
using MvcMovie.Services;

var builder = WebApplication.CreateBuilder(args);

// Cấu hình kết nối CSDL SQLite
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.")));

builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    // Keep email confirmation enabled for self-registered accounts; the startup seed confirms the built-in admin.
    options.SignIn.RequireConfirmedAccount = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
})
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.Configure<MailSettings>(builder.Configuration.GetSection("MailSettings"));
builder.Services.AddTransient<IEmailSender, EmailSender>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<ExcelImportService>();
builder.Services.AddScoped<DynamicActionAuthorizationFilter>();

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
    options.Filters.AddService<DynamicActionAuthorizationFilter>());
builder.Services.AddRazorPages();

var app = builder.Build();

// Ensure Identity tables exist before user and role seeding runs.
await using (var startupScope = app.Services.CreateAsyncScope())
{
    var dbContext = startupScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await dbContext.Database.MigrateAsync();
}

await DbInitializer.SeedUsersAsync(app.Services);
await ActionPermissionSynchronizer.SyncAsync(app.Services);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapRazorPages();

app.Run();