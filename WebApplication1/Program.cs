using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Extensions;
using WebApplication1.Middleware;
using WebApplication1.Models;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Caching;
using WebApplication1.Services.Implementations;
using WebApplication1.Services.Interfaces;
using Microsoft.Extensions.FileProviders;
using System.IO;

/// <summary>
/// Entry point cấu hình và khởi chạy ứng dụng.
/// </summary>
internal class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Cấu hình Database
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Không tìm thấy connection string 'DefaultConnection'.");

        builder.Services.AddDbContext<ApplicationDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.EnableRetryOnFailure(5, TimeSpan.FromSeconds(30), null);
                sqlOptions.CommandTimeout(60);
            });
            
            if (builder.Environment.IsDevelopment())
            {
                options.EnableSensitiveDataLogging();
                options.EnableDetailedErrors();
            }
        });

        builder.Services.AddDatabaseDeveloperPageExceptionFilter();

        // Cấu hình Identity
        builder.Services.AddIdentity<User, IdentityRole>(options =>
        {
            // Password settings
            options.Password.RequireDigit = true;
            options.Password.RequiredLength = 8;
            options.Password.RequireNonAlphanumeric = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Password.RequiredUniqueChars = 1;

            // Lockout settings
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(1);
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.AllowedForNewUsers = true;

            // User settings
            options.User.RequireUniqueEmail = true;

            // Sign-in settings
            options.SignIn.RequireConfirmedEmail = true;
            options.SignIn.RequireConfirmedAccount = true;
            
            options.ClaimsIdentity.RoleClaimType = "role";
        })
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddDefaultTokenProviders()
        .AddDefaultUI();

        // Cấu hình Token Expiration
        builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
        {
            options.TokenLifespan = TimeSpan.FromMinutes(5);
        });

        // Cấu hình Google Authentication
        builder.Services.AddAuthentication()
            .AddGoogle(options =>
            {
                var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
                var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];

                if (string.IsNullOrEmpty(googleClientId) || string.IsNullOrEmpty(googleClientSecret))
                    throw new InvalidOperationException("Google ClientId hoặc ClientSecret chưa được cấu hình.");

                options.ClientId = googleClientId;
                options.ClientSecret = googleClientSecret;
                options.CallbackPath = "/signin-google";
                options.SaveTokens = true;
                
                options.Scope.Add("https://www.googleapis.com/auth/userinfo.email");
                options.Scope.Add("https://www.googleapis.com/auth/userinfo.profile");
                
                options.Events.OnRemoteFailure = context =>
                {
                    var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>();
                    logger.LogError("Lỗi Google Authentication: {Error}", context.Failure?.Message);
                    context.Response.Redirect("/Identity/Account/Login?error=google_auth_failed");
                    context.HandleResponse();
                    return Task.CompletedTask;
                };
            });

        // Cấu hình Application Cookie
        builder.Services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.HttpOnly = true;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
            options.LoginPath = "/Identity/Account/Login";
            options.LogoutPath = "/Identity/Account/Logout";
            options.AccessDeniedPath = "/Identity/Account/AccessDenied";
            options.SlidingExpiration = true;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() 
                ? CookieSecurePolicy.SameAsRequest 
                : CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
        });

        // Cấu hình Redis & Cache
        var redisConfiguration = builder.Configuration.GetSection("Redis")["Configuration"];
        if (!string.IsNullOrWhiteSpace(redisConfiguration))
        {
            builder.Services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConfiguration;
                options.InstanceName = builder.Configuration.GetSection("Redis")["InstanceName"] ?? "PickleBallStore:";
            });
        }
        else
        {
            builder.Services.AddDistributedMemoryCache();
        }
        
        builder.Services.AddMemoryCache();
        builder.Services.AddHttpContextAccessor();

        // Cấu hình Session
        builder.Services.AddSession(options =>
        {
            options.IdleTimeout = TimeSpan.FromMinutes(30);
            options.Cookie.HttpOnly = true;
            options.Cookie.IsEssential = true;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
        });

        // Cấu hình Rate Limiting
        builder.Services.Configure<RateLimitOptions>(options =>
        {
            options.MaxRequests = 50;
            options.Window = TimeSpan.FromMinutes(1);
            options.MaxAuthRequests = 5;
            options.AuthWindow = TimeSpan.FromMinutes(1);
        });

        // Cấu hình WebOptimizer
        builder.Services.AddWebOptimizer(pipeline =>
        {
            pipeline.AddCssBundle("/css/bundle.css", "css/site.css", "lib/bootstrap/dist/css/bootstrap.min.css").UseContentRoot();
            pipeline.AddJavaScriptBundle("/js/bundle.js", "lib/jquery/dist/jquery.min.js", "lib/bootstrap/dist/js/bootstrap.bundle.min.js", "js/site.js").UseContentRoot();
            pipeline.MinifyCssFiles();
            pipeline.MinifyJsFiles();
        });

        // Đăng ký Services
        builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("EmailSettings"));
        builder.Services.AddScoped<IEmailService, EmailService>();
        builder.Services.AddScoped<IEmailSender, EmailSender>();

        builder.Services.AddScoped<ICartService, CartService>();
        builder.Services.AddScoped<ICouponService, CouponService>();

        builder.Services.AddSingleton<ICacheService, MemoryCacheService>();
        builder.Services.AddSingleton<ICacheInvalidationService, CacheInvalidationService>();
        builder.Services.AddScoped<ICloudinaryService, CloudinaryService>();
        builder.Services.AddHttpClient();
        builder.Services.AddResponseCaching();

        builder.Services.Configure<RateLimitOptions>(options =>
        {
            options.MaxRequests = builder.Configuration.GetValue<int?>("RateLimiting:MaxRequests") ?? 50;
            options.Window = builder.Configuration.GetValue<TimeSpan?>("RateLimiting:Window") ?? TimeSpan.FromMinutes(1);
            options.MaxAuthRequests = builder.Configuration.GetValue<int?>("RateLimiting:MaxAuthRequests") ?? 5;
            options.AuthWindow = builder.Configuration.GetValue<TimeSpan?>("RateLimiting:AuthWindow") ?? TimeSpan.FromMinutes(1);
            options.Whitelist = builder.Configuration.GetValue<string>("RateLimiting:Whitelist");
        });

        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() 
                ? CookieSecurePolicy.SameAsRequest 
                : CookieSecurePolicy.Always;
        });

        // Filters & MVC
        builder.Services.AddScoped<WebApplication1.Helpers.Filters.AdminTwoFactorEnforcementFilter>();
        builder.Services.AddScoped<WebApplication1.Helpers.Filters.PasswordExpirationFilter>();

        builder.Services.AddControllersWithViews(options =>
        {
            options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
            options.Conventions.Add(new WebApplication1.Extensions.AdminAreaTwoFactorConvention());
            options.Filters.Add(new ServiceFilterAttribute(typeof(WebApplication1.Helpers.Filters.PasswordExpirationFilter)));
        });

        builder.Services.AddRazorPages();

        var app = builder.Build();
        var env = app.Environment;
        var webRootPath = Path.Combine(env.ContentRootPath, "wwwroot");

        if (!Directory.Exists(webRootPath)) Directory.CreateDirectory(webRootPath);

        // Database Seeding (Development only)
        if (app.Environment.IsDevelopment())
        {
            using (var scope = app.Services.CreateScope())
            {
                var services = scope.ServiceProvider;
                var logger = services.GetRequiredService<ILogger<Program>>();
                
                var configConnectionString = app.Configuration.GetConnectionString("DefaultConnection");
                if (!string.IsNullOrWhiteSpace(configConnectionString))
                {
                    var masked = configConnectionString.Contains("Password=") 
                        ? configConnectionString.Substring(0, configConnectionString.IndexOf("Password=")) + "Password=***"
                        : configConnectionString;
                    logger.LogInformation("Connection String: {ConnectionString}", masked);
                }
                
                try
                {
                    logger.LogInformation("Seeding database (Development)...");
                    var context = services.GetRequiredService<ApplicationDbContext>();
                    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
                    await WebApplication1.Data.SeedData.InitializeAsync(context, roleManager, services.GetRequiredService<ILoggerFactory>().CreateLogger("SeedData"));
                    logger.LogInformation("Seeding hoàn tất.");
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Lỗi seeding.");
                    if (ex is InvalidOperationException || ex is Microsoft.Data.SqlClient.SqlException)
                        logger.LogCritical("Lỗi database nghiêm trọng.");
                }
            }
        }

        // Exception Handling
        if (app.Environment.IsDevelopment())
        {
            app.UseMigrationsEndPoint();
            app.UseDeveloperExceptionPage();
        }
        else
        {
            app.UseGlobalExceptionHandler();
            app.UseExceptionHandler("/Home/Error");
            app.UseHsts();
        }

        // Security Headers
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["X-XSS-Protection"] = "1; mode=block";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
            headers["Content-Security-Policy"] =
                "default-src 'self'; " +
                "img-src 'self' data: https://res.cloudinary.com; " +
                "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com https://cdnjs.cloudflare.com https://cdn.jsdelivr.net; " +
                "script-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://code.jquery.com https://cdn.ckeditor.com; " +
                "font-src 'self' data: https://fonts.gstatic.com https://cdnjs.cloudflare.com; " +
                "connect-src 'self' https://cdn.jsdelivr.net; " +
                "frame-ancestors 'none'";
            await next();
        });

        // Middleware Pipeline
        app.UseWebOptimizer();

        if (!app.Environment.IsDevelopment())
            app.UseHttpsRedirection();

        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(webRootPath),
            RequestPath = ""
        });

        app.UseRateLimiting();
        app.UseRouting();
        app.UseResponseCaching();
        app.UseAuthentication();
        app.UseMiddleware<ForcePasswordChangeMiddleware>();
        app.UseAuthorization();
        app.UseSession();

        // Routing
        app.MapControllerRoute(
            name: "admin",
            pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

        app.MapControllerRoute(
            name: "productDetail",
            pattern: "product/{slug}",
            defaults: new { area = "Customer", controller = "ProductDetails", action = "Index" });

        app.MapControllerRoute(
            name: "category",
            pattern: "category/{slug}",
            defaults: new { controller = "Products", action = "Index" });

        app.MapControllerRoute(
            name: "default",
            pattern: "{controller=Home}/{action=Index}/{id?}",
            defaults: new { area = "Customer" });

        app.MapRazorPages();

        app.Run();
    }
}
