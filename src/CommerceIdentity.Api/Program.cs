using System.IdentityModel.Tokens.Jwt;
using CommerceIdentity.Api.Domain;
using CommerceIdentity.Api.Infrastructure;
using CommerceIdentity.Api.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Preserve original OIDC claim names (sub, roles, preferred_username, etc.)
JwtSecurityTokenHandler.DefaultMapInboundClaims = false;

var useInMemory = builder.Configuration.GetValue("UseInMemoryDatabase", false);
var connStr = builder.Configuration.GetConnectionString("DefaultConnection");

builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (!useInMemory && !string.IsNullOrWhiteSpace(connStr))
    {
        options.UseNpgsql(connStr);
    }
    else
    {
        var dbName = builder.Configuration["InMemoryDatabaseName"] ?? "FederaComDb";
        options.UseInMemoryDatabase(dbName);
    }
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IClaimsNormalizer, MultiProviderClaimsNormalizer>();
builder.Services.AddSingleton<LocalDevTokenService>();
builder.Services.AddScoped<IAccessAuditService, AccessAuditService>();
builder.Services.AddScoped<IAuthorizationHandler, OrganizationAuthorizationHandler>();

var audience = builder.Configuration["Auth:Audience"] ?? LocalDevTokenService.DefaultAudience;
var authority = builder.Configuration["Auth:Authority"];
var signingKey = new LocalDevTokenService(builder.Configuration).GetSecurityKey();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        if (!string.IsNullOrWhiteSpace(authority))
        {
            options.Authority = authority;
            options.RequireHttpsMetadata = builder.Configuration.GetValue("Auth:RequireHttpsMetadata", false);
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateAudience = true,
                ValidAudiences = new[] { audience, "account" },
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(10)
            };
        }
        else
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = signingKey,
                ValidateIssuer = false,
                ValidateAudience = true,
                ValidAudience = audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };
        }
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(OrgPolicies.CatalogRead, policy =>
        policy.Requirements.Add(new OrganizationRoleRequirement(
            "Catalog.Read",
            PlatformRole.Buyer, PlatformRole.Seller, PlatformRole.CatalogAdmin, PlatformRole.StoreOperator)));

    options.AddPolicy(OrgPolicies.CatalogWrite, policy =>
        policy.Requirements.Add(new OrganizationRoleRequirement(
            "Catalog.Write",
            PlatformRole.CatalogAdmin)));

    options.AddPolicy(OrgPolicies.CatalogPriceStock, policy =>
        policy.Requirements.Add(new OrganizationRoleRequirement(
            "Catalog.UpdateInventory",
            PlatformRole.CatalogAdmin, PlatformRole.Seller)));

    options.AddPolicy(OrgPolicies.OrdersRead, policy =>
        policy.Requirements.Add(new OrganizationRoleRequirement(
            "Orders.Read",
            PlatformRole.Buyer, PlatformRole.Seller, PlatformRole.CatalogAdmin, PlatformRole.StoreOperator)));

    options.AddPolicy(OrgPolicies.OrdersCreate, policy =>
        policy.Requirements.Add(new OrganizationRoleRequirement(
            "Orders.Create",
            PlatformRole.Buyer)));

    options.AddPolicy(OrgPolicies.OrdersOperate, policy =>
        policy.Requirements.Add(new OrganizationRoleRequirement(
            "Orders.UpdateStatus",
            PlatformRole.StoreOperator)));

    options.AddPolicy(OrgPolicies.AuditRead, policy =>
        policy.Requirements.Add(new OrganizationRoleRequirement(
            "Audit.Read",
            PlatformRole.CatalogAdmin, PlatformRole.StoreOperator)));
});

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();
    await SeedData.EnsureSeededAsync(db);
}

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "CommerceIdentity.Api" }));
app.MapControllers();

app.Run();

public partial class Program { }
