using EMCA.Application.Interfaces;
using EMCA.Application.Services;
using ECMA.Infrastructure;
using ECMA.Infrastructure.Data;
using ECMA.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsEnvironment("Testing")) builder.WebHost.UseStaticWebAssets();

if (Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") != "true")
{
    var envFile = FindFileUpward(builder.Environment.ContentRootPath, ".env");
    if (envFile is not null)
    {
        SetFromEnvFileIfMissing("ConnectionStrings:ECMA", "ECMA_CONNECTION_STRING");
        SetFromEnvFileIfMissing("Seed:AdminUsername", "SEED_ADMIN_USERNAME");
        SetFromEnvFileIfMissing("Seed:AdminFullName", "SEED_ADMIN_FULL_NAME");
        SetFromEnvFileIfMissing("Seed:AdminPassword", "SEED_ADMIN_PASSWORD");
    }

    void SetFromEnvFileIfMissing(string configurationKey, string envKey)
    {
        var value = ReadEnvValue(envFile, envKey);
        if (string.IsNullOrWhiteSpace(builder.Configuration[configurationKey]) && !string.IsNullOrWhiteSpace(value))
            builder.Configuration[configurationKey] = value;
    }
}

builder.Services.AddControllersWithViews();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<IEventService, EventService>();
builder.Services.AddScoped<PublicEventService>();
builder.Services.AddScoped<RegistrationService>();
builder.Services.AddScoped<CheckInService>();
builder.Services.AddScoped<UserManagementService>();
builder.Services.AddScoped<EventService>();
builder.Services.AddScoped<ReturnUrlAuthorizer>();
builder.Services.AddScoped<AuthCookieService>();
builder.Services.AddSingleton<AuthSessionStore>();
builder.Services.AddSingleton(new VietnamLocationCatalog(builder.Environment.ContentRootPath));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing") ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = false;
        options.LoginPath = "/account/login";
        options.LogoutPath = "/account/logout";
        options.AccessDeniedPath = "/account/access-denied";
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = context =>
                context.HttpContext.RequestServices.GetRequiredService<AuthCookieService>().ValidateAsync(context),
            OnRedirectToLogin = context =>
            {
                var returnUrl = ReturnUrlPolicy.Canonicalize(context.Request.PathBase + context.Request.Path + context.Request.QueryString);
                var tempData = context.HttpContext.RequestServices.GetRequiredService<ITempDataDictionaryFactory>()
                    .GetTempData(context.HttpContext);
                tempData["ErrorMessage"] = "Vui lòng đăng nhập bằng tài khoản đang hoạt động";
                // Authorization short-circuits before MVC runs its TempData save filter, so persist explicitly.
                tempData.Save();
                context.Response.Redirect(context.Options.LoginPath + (returnUrl is null ? "" : "?returnUrl=" + Uri.EscapeDataString(returnUrl)));
                return Task.CompletedTask;
            },
            OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return context.Response.WriteAsync("Bạn không có quyền thực hiện thao tác này");
            }
        };
    });
builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
    .Configure<AuthSessionStore, TimeProvider>((options, sessions, timeProvider) => { options.SessionStore = sessions; options.TimeProvider = timeProvider; });

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Configuration.GetValue<bool>("TestHooks:Enabled") &&
    (!(app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing")) || string.IsNullOrWhiteSpace(app.Configuration["TestHooks:Token"])))
    throw new InvalidOperationException("Test hooks chỉ được bật trong Development/Testing với token không rỗng.");

if (args.Contains("--seed-test", StringComparer.Ordinal) || args.Contains("--reset-db", StringComparer.Ordinal))
{
    if (!(app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))) throw new InvalidOperationException("Không chạy seed/reset kiểm thử trong môi trường vận hành.");
    await using var scope = app.Services.CreateAsyncScope();
    var seeder = scope.ServiceProvider.GetRequiredService<TestDataSeeder>();
    seeder.RequireDisposableDatabase();
    if (args.Contains("--reset-db", StringComparer.Ordinal))
        await scope.ServiceProvider.GetRequiredService<EcmaDbContext>().Database.EnsureDeletedAsync();
    await seeder.SeedAsync();
    return;
}

if (args.Contains("--seed", StringComparer.Ordinal))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<AdminSeeder>().SeedAsync(
        app.Configuration["Seed:AdminUsername"],
        app.Configuration["Seed:AdminFullName"],
        app.Configuration["Seed:AdminPassword"]);
    return;
}

// Safe errors in every environment; detailed diagnostics remain in server logs.
app.UseExceptionHandler("/error");
if (!app.Environment.IsDevelopment())
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

if (!(app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))) app.UseHttpsRedirection();
app.Use(async (context, next) =>
{
    if (context.Request.Path.Value?.Any(char.IsUpper) == true)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    await next();
});
app.UseRouting();

// Static files do not count as authenticated session activity (SRS 10.2).
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().ShortCircuit();

app.MapControllers().WithStaticAssets();

app.Run();

static string? FindFileUpward(string startPath, string fileName)
{
    for (var directory = new DirectoryInfo(startPath); directory is not null; directory = directory.Parent)
    {
        var path = Path.Combine(directory.FullName, fileName);
        if (File.Exists(path)) return path;
    }

    return null;
}

static string? ReadEnvValue(string path, string key)
{
    foreach (var line in File.ReadLines(path))
    {
        var trimmed = line.Trim();
        if (trimmed.Length == 0 || trimmed.StartsWith('#')) continue;

        var separator = trimmed.IndexOf('=');
        if (separator < 1 || !trimmed[..separator].Trim().Equals(key, StringComparison.Ordinal)) continue;

        return trimmed[(separator + 1)..].Trim().Trim('"', '\'');
    }

    return null;
}
