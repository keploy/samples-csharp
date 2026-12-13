using System.Net;
using System.Text.Json.Serialization;

namespace Keploy.Samples.Orders;

/// <summary>
/// Today's exchange rates, from a public HTTPS API. .NET's HttpClient makes
/// the calls over HTTPS (Windows SChannel on Windows).
/// </summary>
public sealed class ExchangeRates
{
    private readonly HttpClient _http;

    public ExchangeRates(HttpClient http)
    {
        _http = http;
    }

    /// <summary>
    /// What one US dollar buys in this currency, or null for a currency the
    /// API does not know.
    /// </summary>
    public async Task<decimal?> FromUsdAsync(string currency, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/v6/latest/USD")
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
        };
        using var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        var latest = await resp.Content.ReadFromJsonAsync<LatestRates>(cancellationToken: ct);
        if (latest?.Rates is null)
        {
            return null;
        }
        return latest.Rates.TryGetValue(currency, out var rate) ? rate : null;
    }

    private sealed record LatestRates(
        [property: JsonPropertyName("rates")] Dictionary<string, decimal>? Rates);
}
