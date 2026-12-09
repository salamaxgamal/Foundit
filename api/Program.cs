using System.Text;
using Foundit.Api.Data;
using Foundit.Api.Endpoints;
using Foundit.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 50 * 1024 * 1024);

var connection = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");
builder.Services.AddDbContext<AppDb>(options =>
    options.UseMySql(connection, new MySqlServerVersion(new Version(8, 0, 36))));
builder.Services.AddHttpClient<AiClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Ai:BaseUrl"] ?? "http://ai:8000");
    client.Timeout = TimeSpan.FromMinutes(3);
});
builder.Services.AddScoped<ImageCleanup>();
builder.Services.AddScoped<ReportMediaIndexer>();
builder.Services.AddHostedService<MatchWorker>();
builder.Services.AddSingleton<JwtTokens>();

var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Jwt:Key must be configured with a secret of at least 32 UTF-8 bytes.");
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "Foundit",
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "Foundit.Web",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = key,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();

// Reports whether the app can reach the initialized MySQL schema.
app.MapGet("/healthz", async (AppDb db, CancellationToken ct) =>
{
    try { return await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ready" }) : Results.StatusCode(503); }
    catch { return Results.StatusCode(503); }
}).AllowAnonymous();

AuthEndpoints.Map(app);
ReportsEndpoints.Map(app);
MatchesEndpoints.Map(app);
MessagesEndpoints.Map(app);
AdminEndpoints.Map(app);

// Create the base and additive schemas so an empty managed database is ready on first startup.
await WarmDatabaseAsync(app);
app.Run();

static async Task WarmDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseWarmup");
    var connected = false;
    for (var attempt = 1; attempt <= 60; attempt++)
    {
        try
        {
            connected = await db.Database.CanConnectAsync();
            if (connected) break;
        }
        catch (Exception ex) { logger.LogInformation("Waiting for MySQL ({Attempt}/60): {Message}", attempt, ex.Message); }
        await Task.Delay(TimeSpan.FromSeconds(2));
    }
    if (!connected) throw new InvalidOperationException("MySQL is not reachable. Check the mysql container and database initialization.");
    var assembly = typeof(AppDb).Assembly;
    using var baseSchema = new StreamReader(assembly.GetManifestResourceStream("Foundit.Api.Data.lost_found_db.sql")!);
    foreach (var statement in (await baseSchema.ReadToEndAsync()).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        await db.Database.ExecuteSqlRawAsync(statement);
    using var script = new StreamReader(assembly.GetManifestResourceStream("Foundit.Api.Data.features.sql")!);
    await db.Database.ExecuteSqlRawAsync(await script.ReadToEndAsync());
    await db.Database.ExecuteSqlRawAsync("INSERT IGNORE INTO report_match_queue (report_id) SELECT id FROM reports WHERE status IN ('active','matched')");
    await db.Database.ExecuteSqlRawAsync("""
        INSERT INTO report_match_queue (report_id)
        SELECT DISTINCT reports.id
        FROM reports
        INNER JOIN report_images ON report_images.report_id = reports.id
        LEFT JOIN report_ai_media ON report_ai_media.report_id = reports.id
        WHERE reports.status IN ('active','matched') AND report_ai_media.report_id IS NULL
        ON DUPLICATE KEY UPDATE revision = revision + 1, retry_after = NULL
        """);
    if (!await db.Categories.AnyAsync())
    {
        db.Categories.AddRange(new[] { "Bags", "Phones", "Wallets", "Electronics", "Keys", "Clothing", "Other" }
            .Select(name => new Category { Name = name }));
        await db.SaveChangesAsync();
    }
}
