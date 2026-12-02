
using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Application.Ordering.UseCases;
using GiftCard.Checkout.Infrastructure.Catalog;
using GiftCard.Checkout.Infrastructure.Ordering;
using GiftCard.Storefront.Application.Catalog.Contracts;
using GiftCard.Storefront.Infrastructure.Catalog;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddSingleton<
    ICatalogProductQueries,
    InMemoryCatalogProductQueries>();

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

    scope.ServiceProvider
        .GetRequiredService<PlaceOrderUseCase>();
}

app.UseHttpsRedirection();

app.MapControllers();

app.MapGet("/health", () =>
    Results.Ok(new { Status = "Healthy" }));

app.Run();

public partial class Program { }
