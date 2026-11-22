using System.Threading.RateLimiting;
using Cartora.Data;
using Cartora.Middleware;
using Cartora.Models;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// Numbers and dates behave the same on every computer (Part 12a)
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = System.Globalization.CultureInfo.InvariantCulture;

// ------------------------------------------------------------------
// MVC and the database
// ------------------------------------------------------------------
builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<CartoraDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ------------------------------------------------------------------
// Store settings and our own services
// ------------------------------------------------------------------
builder.Services.Configure<StoreSettings>(builder.Configuration.GetSection("Store"));

builder.Services.AddSingleton<Cartora.Services.ImageStorage>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<Cartora.Services.EmailService>();
builder.Services.AddScoped<Cartora.Services.BuyerContext>();
builder.Services.AddScoped<Cartora.Services.SiteSettingsService>();
builder.Services.AddScoped<Cartora.Services.CheckoutService>();
builder.Services.AddScoped<Cartora.Services.ProductEditor>();

// Stripe (the key comes from User Secrets here, and from Azure settings online)
var stripeKey = builder.Configuration["Stripe:SecretKey"];
if (!string.IsNullOrWhiteSpace(stripeKey))
{
    Stripe.StripeConfiguration.ApiKey = stripeKey;
}

// ------------------------------------------------------------------
// Accounts (Identity)
// ------------------------------------------------------------------
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 6;
    options.User.RequireUniqueEmail = true;

    // 5 wrong passwords pause the account for 10 minutes
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
})
    .AddEntityFrameworkStores<CartoraDbContext>()
    .AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<Cartora.Services.ApplicationUserClaimsPrincipalFactory>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;

    options.Cookie.Name = ".Cartora.Auth";
    options.Cookie.HttpOnly = true;                              // scripts can't read it
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;     // only sent over https
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// Checks every minute whether a person's roles changed, so an approved seller or business buyer
// sees the new menu without having to log out and in again
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

// The cookie behind the anti-forgery tokens on every form
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = ".Cartora.Antiforgery";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// ------------------------------------------------------------------
// Running behind Azure's front door: trust the "original address and https" it forwards
// (needed for correct links in emails, Stripe return links and rate limiting by visitor)
// ------------------------------------------------------------------
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();   // a yellow "obsolete" warning on these two lines is fine
    options.KnownProxies.Clear();
});

// ------------------------------------------------------------------
// Rate limits: how often one visitor may call sensitive actions
// ------------------------------------------------------------------
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // login, register, change password: 10 per minute
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));

    // discount code check and placing an order: 30 per minute
    options.AddPolicy("checkout", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});

var app = builder.Build();

// ------------------------------------------------------------------
// The request pipeline: every visit passes through these, in this order
// ------------------------------------------------------------------
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Content-Security-Policy is on for the live site. Set "Security:EnableCsp" to true or false to override.
var enableCsp = app.Configuration.GetValue<bool?>("Security:EnableCsp") ?? !app.Environment.IsDevelopment();
app.UseMiddleware<SecurityHeadersMiddleware>(enableCsp);

// Friendly pages for 404, 429 and other error codes (Part 6)
app.UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}");

// Photos uploaded while the app is running (admin panel). MapStaticAssets only knows
// files that existed when the app was built, so uploads are served from here.
var uploadsPath = Cartora.Services.UploadsLocation.Resolve(app.Environment, app.Configuration);
Directory.CreateDirectory(Path.Combine(uploadsPath, "products"));
Directory.CreateDirectory(Path.Combine(uploadsPath, "categories"));
Directory.CreateDirectory(Path.Combine(uploadsPath, "sell-requests"));
app.UseStaticFiles(new StaticFileOptions
{
    RequestPath = "/uploads",
    FileProvider = new PhysicalFileProvider(uploadsPath),
    OnPrepareResponse = ctx =>
    {
        // Uploaded files get a new random name every time, so browsers may keep them for a week
        ctx.Context.Response.Headers.CacheControl = "public,max-age=604800";
    }
});

app.UseRouting();

app.UseRateLimiter();

app.UseAuthentication();   // who are you?
app.UseAuthorization();    // are you allowed?

app.MapStaticAssets();     // css, js, fonts and images that are part of the project

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// A tiny address that monitoring tools can call to ask "is the shop up and can it reach its database?"
app.MapGet("/health", async (CartoraDbContext db) =>
    await db.Database.CanConnectAsync() ? Results.Ok("healthy") : Results.StatusCode(503));

// Roles, admin account, sample data (when allowed) and product photos (Part 4)
await DbSeeder.SeedAsync(app.Services);

app.Run();