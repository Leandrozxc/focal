using Focal.Web.Components;
using Focal.Web.Data;
using Focal.Web.Domain.Entities;
using Focal.Web.Endpoints;
using Focal.Web.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

var builder = WebApplication.CreateBuilder(args);

var rawConnectionString = DatabaseConnectionHelper.ResolveRawConnectionString(builder.Configuration);
var usePostgres = DatabaseConnectionHelper.IsPostgresConnection(rawConnectionString);

// Factory for Blazor Interactive Server concurrency safety + scoped DbContext for ASP.NET Core Identity.
if (usePostgres)
{
    var npgsqlConnectionString = DatabaseConnectionHelper.NormalizePostgresConnectionString(rawConnectionString);
    builder.Services.AddDbContextFactory<FocalDbContext>(options =>
        options.UseNpgsql(npgsqlConnectionString));
}
else
{
    builder.Services.AddSingleton<SqlitePragmaInterceptor>();
    builder.Services.AddDbContextFactory<FocalDbContext>((sp, options) =>
        options.UseSqlite(rawConnectionString)
               .AddInterceptors(sp.GetRequiredService<SqlitePragmaInterceptor>()));
}

builder.Services.AddScoped(sp =>
    sp.GetRequiredService<IDbContextFactory<FocalDbContext>>().CreateDbContext());

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies(options =>
    {
        options.ApplicationCookie?.Configure(cookie =>
        {
            cookie.LoginPath = "/account/login";
            cookie.AccessDeniedPath = "/account/login";
            cookie.Cookie.HttpOnly = true;
            cookie.Cookie.SameSite = SameSiteMode.Lax;
            cookie.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            cookie.SlidingExpiration = true;
        });
    });

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredLength = 8;
    })
    .AddEntityFrameworkStores<FocalDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

// Application services
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IUserTimeZoneService, UserTimeZoneService>();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IUserPreferencesService, UserPreferencesService>();
builder.Services.AddScoped<ISubjectService, SubjectService>();
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<IStudyPlanService, StudyPlanService>();
builder.Services.AddScoped<IReflectionService, ReflectionService>();
builder.Services.AddScoped<IHistoryService, HistoryService>();
builder.Services.AddScoped<IAdaptiveRecommendationService, AdaptiveRecommendationService>();
builder.Services.AddScoped<IFocusSessionService, FocusSessionService>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

// Initialize database schema on startup (EF migrations for SQLite; EnsureCreated + RLS lockdown for Supabase Postgres).
await using (var scope = app.Services.CreateAsyncScope())
{
    var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<FocalDbContext>>();
    await using var db = await dbFactory.CreateDbContextAsync();
    if (usePostgres)
    {
        // Supabase pre-populates internal schemas (auth, storage, realtime), which makes EnsureCreatedAsync()
        // think the database already has tables and skip creation. Check specifically for public."AspNetUsers".
        var hasFocalTables = await db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'AspNetUsers'")
            .SingleAsync();

        if (hasFocalTables == 0)
        {
            var creator = db.Database.GetService<IRelationalDatabaseCreator>();
            await creator.CreateTablesAsync();
        }

        await db.Database.ExecuteSqlRawAsync(DatabaseConnectionHelper.SupabaseRlsLockdownSql);
    }
    else
    {
        await db.Database.MigrateAsync();
    }
}

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RENDER")))
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapAccountEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
