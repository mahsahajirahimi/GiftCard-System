using System.Text;
using System.Threading.RateLimiting;

using GiftCard.Api.BackgroundJobs;
using GiftCard.Api.Security;
using GiftCard.Api.Workflows;

using GiftCard.Checkout.Application.Cart.Abstractions;
using GiftCard.Checkout.Application.Cart.UseCases;
using GiftCard.Checkout.Application.GiftCards.Abstractions;
using GiftCard.Checkout.Application.GiftCards.UseCases;
using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Application.Ordering.UseCases;
using GiftCard.Checkout.Application.Payments.Abstractions;
using GiftCard.Checkout.Application.Payments.UseCases;
using GiftCard.Checkout.Infrastructure.Cart;
using GiftCard.Checkout.Infrastructure.Catalog;
using GiftCard.Checkout.Infrastructure.GiftCards;
using GiftCard.Checkout.Infrastructure.Ordering;
using GiftCard.Checkout.Infrastructure.Payments;
using GiftCard.Checkout.Infrastructure.Persistence;

using GiftCard.Rewards.Application.Loyalty.Abstractions;
using GiftCard.Rewards.Infrastructure.Loyalty;
using GiftCard.Rewards.Infrastructure.Persistence;

using GiftCard.Storefront.Application.Catalog.Abstractions;
using GiftCard.Storefront.Application.Catalog.Contracts;
using GiftCard.Storefront.Application.Catalog.UseCases;
using GiftCard.Storefront.Application.Identity.Abstractions;
using GiftCard.Storefront.Application.Identity.UseCases;
using GiftCard.Storefront.Domain.Identity.Aggregates;
using GiftCard.Storefront.Domain.Identity.Enums;
using GiftCard.Storefront.Infrastructure.Catalog;
using GiftCard.Storefront.Infrastructure.Identity;
using GiftCard.Storefront.Infrastructure.Persistence;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "GiftCard System API",
        Version = "v1",
        Description = "Gift card catalog, orders, payments, and loyalty API."
    });

    options.CustomSchemaIds(type =>
        type.FullName?.Replace("+", ".") ?? type.Name);

    options.AddSecurityDefinition("bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Enter your JWT access token."
    });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("bearer", document)] = []
        });
});

var databaseConnection =
    builder.Configuration.GetConnectionString("GiftCard");

builder.Services.AddDbContext<StorefrontDbContext>(options =>
{
    if (string.IsNullOrWhiteSpace(databaseConnection))
    {
        throw new InvalidOperationException(
            "ConnectionStrings:GiftCard is not configured.");
    }

    options.UseNpgsql(
        databaseConnection,
        npgsql => npgsql.MigrationsHistoryTable(
            "__EFMigrationsHistory",
            StorefrontDbContext.Schema));
});

builder.Services.AddDbContext<CheckoutDbContext>(options =>
{
    if (string.IsNullOrWhiteSpace(databaseConnection))
    {
        throw new InvalidOperationException(
            "ConnectionStrings:GiftCard is not configured.");
    }

    options.UseNpgsql(
        databaseConnection,
        npgsql => npgsql.MigrationsHistoryTable(
            "__EFMigrationsHistory",
            CheckoutDbContext.Schema));
});

builder.Services.AddDbContext<RewardsDbContext>(options =>
{
    if (string.IsNullOrWhiteSpace(databaseConnection))
    {
        throw new InvalidOperationException(
            "ConnectionStrings:GiftCard is not configured.");
    }

    options.UseNpgsql(
        databaseConnection,
        npgsql => npgsql.MigrationsHistoryTable(
            "__EFMigrationsHistory",
            RewardsDbContext.Schema));
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services
    .AddOptions<JwtBearerOptions>(
        JwtBearerDefaults.AuthenticationScheme)
    .Configure<IConfiguration>((options, configuration) =>
    {
        var jwtSecret = configuration["Jwt:SigningKey"];

        if (string.IsNullOrWhiteSpace(jwtSecret) ||
            Encoding.UTF8.GetByteCount(jwtSecret) < 32)
        {
            throw new InvalidOperationException(
                "Configure Jwt:SigningKey with at least 32 bytes.");
        }

        var signingKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtSecret));

        var issuer = configuration["Jwt:Issuer"]
            ?? "GiftCardSystem";

        var audience = configuration["Jwt:Audience"]
            ?? "GiftCardApi";

        options.MapInboundClaims = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = issuer,

                ValidateAudience = true,
                ValidAudience = audience,

                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),

                ValidateIssuerSigningKey = true,
                IssuerSigningKey = signingKey,

                RoleClaimType = "role"
            };
    });

builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;

    options.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                context.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

if (builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddSingleton<
        IGiftCardProductRepository,
        InMemoryGiftCardProductRepository>();

    builder.Services.AddSingleton<
        IUserAccountRepository,
        InMemoryUserAccountRepository>();

    builder.Services.AddSingleton<
        IOrderRepository,
        InMemoryOrderRepository>();

    builder.Services.AddSingleton<
        IShoppingCartRepository,
        InMemoryShoppingCartRepository>();

    builder.Services.AddScoped<
        ICartCheckoutSession,
        InMemoryCartCheckoutSession>();
}
else
{
    builder.Services.AddScoped<
        IGiftCardProductRepository,
        EfGiftCardProductRepository>();

    builder.Services.AddScoped<
        IUserAccountRepository,
        EfUserAccountRepository>();

    builder.Services.AddScoped<
        IOrderRepository,
        EfOrderRepository>();

    builder.Services.AddScoped<
        ICancelOrderStore,
        EfCancelOrderStore>();

    builder.Services.AddScoped<
        IShoppingCartRepository,
        EfShoppingCartRepository>();

    builder.Services.AddScoped<
        ICartCheckoutSession,
        EfCartCheckoutSession>();

    builder.Services.AddScoped<
        ILoyaltyCheckoutReservation,
        EfCheckoutLoyaltyReservation>();

    builder.Services.AddScoped<
        IPaymentRepository,
        EfPaymentRepository>();
}

builder.Services.AddScoped<
    ICatalogProductQueries,
    InMemoryCatalogProductQueries>();

builder.Services.AddScoped<CatalogProductManagementUseCase>();
builder.Services.AddScoped<GetCatalogProductsUseCase>();

builder.Services.AddSingleton<
    IPasswordHashService,
    IdentityPasswordHashService>();

builder.Services.AddSingleton<
    IAccessTokenIssuer,
    JwtTokenIssuer>();

builder.Services.AddScoped<AuthenticationUseCase>();

builder.Services.AddScoped<
    ICatalogProductReader,
    InProcessCatalogProductReader>();

builder.Services.AddScoped<PlaceOrderUseCase>();
builder.Services.AddScoped<GetCustomerOrderUseCase>();

builder.Services.AddScoped<ShoppingCartManagementUseCase>();
builder.Services.AddScoped<CheckoutCartUseCase>();

builder.Services.AddScoped<
    IGiftCardIssuanceRepository,
    EfGiftCardIssuanceRepository>();

builder.Services.AddScoped<IssueGiftCardsUseCase>();

builder.Services.AddScoped<
    ICustomerGiftCardStore,
    EfCustomerGiftCardStore>();

builder.Services.AddScoped<CustomerGiftCardsUseCase>();

builder.Services.AddSingleton<SimulatedPaymentGateway>();

builder.Services.AddSingleton<IPaymentGateway>(
    sp => sp.GetRequiredService<SimulatedPaymentGateway>());

builder.Services.AddSingleton<IPaymentGatewayResultReader>(
    sp => sp.GetRequiredService<SimulatedPaymentGateway>());

builder.Services.AddScoped<
    IPaymentAttemptStore,
    EfPaymentAttemptStore>();

builder.Services.AddScoped<ProcessIdempotentPaymentUseCase>();
builder.Services.AddScoped<ReconcilePendingPaymentUseCase>();

builder.Services.AddScoped<
    ILoyaltyAccountRepository,
    EfLoyaltyAccountRepository>();

builder.Services.AddScoped<
    ILoyaltyRedemptionService,
    EfLoyaltyRedemptionService>();

builder.Services.AddScoped<
    ILoyaltyReadService,
    EfLoyaltyReadService>();

builder.Services.AddScoped(sp =>
    new LoyaltyOrderCreationService(
        sp.GetRequiredService<IConfiguration>()
            .GetConnectionString("GiftCard")
        ?? throw new InvalidOperationException(
            "ConnectionStrings:GiftCard is not configured.")));

builder.Services.AddScoped<RewardEarningOutboxProcessor>();

builder.Services.AddScoped<
    RewardRedemptionReleaseOutboxProcessor>();

if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHostedService<RewardEarningOutboxWorker>();

    builder.Services.AddHostedService<RewardRedemptionReleaseOutboxWorker>();
}

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();

    var auth = scope.ServiceProvider
        .GetRequiredService<AuthenticationUseCase>();

    var users = scope.ServiceProvider
        .GetRequiredService<IUserAccountRepository>();

    var catalog = scope.ServiceProvider
        .GetRequiredService<CatalogProductManagementUseCase>();

    var adminEmail =
        app.Configuration["BootstrapAdmin:Email"];

    var adminPassword =
        app.Configuration["BootstrapAdmin:Password"];

    if (!string.IsNullOrEmpty(adminEmail) ||
        !string.IsNullOrEmpty(adminPassword))
    {
        if (string.IsNullOrWhiteSpace(adminEmail) ||
            string.IsNullOrWhiteSpace(adminPassword))
        {
            throw new InvalidOperationException(
                "Both BootstrapAdmin credentials are required.");
        }

        var normalizedEmail =
            UserAccount.NormalizeEmail(adminEmail);

        var existingAdmin =
            await users.GetByEmailAsync(normalizedEmail);

        if (existingAdmin is null)
        {
            await auth.ProvisionAdminAsync(
                adminEmail,
                adminPassword);

            app.Logger.LogInformation(
                "Development admin account created.");
        }
        else if (existingAdmin.Role != UserRole.Admin)
        {
            throw new InvalidOperationException(
                "Bootstrap admin email belongs to a non-admin user.");
        }
    }

    var products = scope.ServiceProvider
        .GetRequiredService<IGiftCardProductRepository>();

    var existingProducts = await products.GetAllAsync();

    if (existingProducts.Count == 0)
    {
        var demo = await catalog.CreateAsync(
            "Digital Gift Card",
            25m,
            25m);

        app.Logger.LogInformation(
            "Development catalog product ID: {ProductId}",
            demo.ProductId);
    }

    var puffiCatalog = new (string Name, decimal AmountUsd)[]
    {
        ("Moonlight Gaming", 50m),
        ("The Little Treat", 25m),
        ("Cloud Nine Studio", 75m),
        ("Cozy Coffee", 20m),
        ("Play More Pass", 35m),
        ("Sweet Shopping", 100m),
        ("Lavender Dream", 25m),
        ("Peachy Love", 50m),
        ("Minty Wish", 75m),
        ("Golden Glow", 100m),
        ("Cherry Pop", 15m),
        ("Bunny Bloom", 40m)
    };

    var existingNames = new HashSet<string>(
        (await products.GetAllAsync()).Select(p => p.Name),
        StringComparer.OrdinalIgnoreCase);

    foreach (var (name, amountUsd) in puffiCatalog)
    {
        if (!existingNames.Add(name))
        {
            continue;
        }

        await catalog.CreateAsync(name, amountUsd, amountUsd);

        app.Logger.LogInformation(
            "Puffi sample product created: {ProductName}",
            name);
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/swagger/v1/swagger.json",
            "GiftCard System API v1");

        options.DocumentTitle = "GiftCard API";
    });
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseHttpsRedirection();

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/health", () =>
    Results.Ok(new { Status = "Healthy" }));

app.Run();

public partial class Program { } 