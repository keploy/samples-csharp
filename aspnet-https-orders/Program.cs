using Keploy.Samples.Orders;

var builder = WebApplication.CreateBuilder(args);

var ratesUrl = builder.Configuration["Orders:ExchangeRatesUrl"] ?? "https://open.er-api.com";
builder.Services.AddHttpClient<ExchangeRates>(client =>
{
    client.BaseAddress = new Uri(ratesUrl);
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddControllers();
builder.Services.AddProblemDetails();

var app = builder.Build();
app.MapControllers();
app.Run();
