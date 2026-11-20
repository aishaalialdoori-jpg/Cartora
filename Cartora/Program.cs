using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = System.Globalization.CultureInfo.InvariantCulture;

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<Cartora.Data.CartoraDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.Configure<Cartora.Models.StoreSettings>(builder.Configuration.GetSection("Store"));
builder.Services.AddSingleton<Cartora.Services.ImageStorage>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<Cartora.Services.EmailService>();
builder.Services.AddScoped<Cartora.Services.CheckoutService>();

// Stripe (test or live key comes from User Secrets / Azure settings)
var stripeKey = builder.Configuration["Stripe:SecretKey"];
if (!string.IsNullOrWhiteSpace(stripeKey))
{
    Stripe.StripeConfiguration.ApiKey = stripeKey;
}

builder.Services.AddIdentity<Cartora.Models.ApplicationUser, Microsoft.AspNetCore.Identity.IdentityRole>(options =>
{
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 6;
    options.User.RequireUniqueEmail = true;
})
    .AddEntityFrameworkStores<Cartora.Data.CartoraDbContext>()
    .AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<Cartora.Services.ApplicationUserClaimsPrincipalFactory>();

// Where Identity sends people who must log in or lack permission (pages come in Part 9)
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}");

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

await Cartora.Data.DbSeeder.SeedAsync(app.Services);

app.Run();