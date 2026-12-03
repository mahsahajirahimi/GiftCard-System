using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Application.Ordering.UseCases;
using GiftCard.Checkout.Infrastructure.Catalog;
using GiftCard.Checkout.Infrastructure.Ordering;
using GiftCard.Storefront.Application.Catalog.Abstractions;
using GiftCard.Storefront.Application.Catalog.Contracts;
using GiftCard.Storefront.Application.Catalog.UseCases;
using GiftCard.Storefront.Infrastructure.Catalog;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddSingleton<
    IGiftCardProductRepository,
    InMemoryGiftCardProductRepository>();

builder.Services.AddScoped<
    ICatalogProductQueries,
    InMemoryCatalogProductQueries>();

builder.Services.AddScoped<CatalogProductManagementUseCase>();
builder.Services.AddScoped<GetCatalogProductsUseCase>();

builder.Services.AddScoped<
    ICatalogProductReader,
    InProcessCatalogProductReader>();

builder.Services.AddSingleton<
    IOrderRepository,
    InMemoryOrderRepository>();

builder.Services.AddScoped<PlaceOrderUseCase>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();

    var catalogManager = scope.ServiceProvider
        .GetRequiredService<CatalogProductManagementUseCase>();

    scope.ServiceProvider
        .GetRequiredService<GetCatalogProductsUseCase>();

    scope.ServiceProvider
        .GetRequiredService<PlaceOrderUseCase>();

    var demo = await catalogManager.CreateAsync(
        "Digital Gift Card",
        25m,
        25m);

    app.Logger.LogInformation(
        "Development catalog product ID: {ProductId}",
        demo.ProductId);
}

app.UseHttpsRedirection();

app.MapControllers();

app.MapGet("/health", () =>
    Results.Ok(new { Status = "Healthy" }));

app.Run();

public partial class Program { }