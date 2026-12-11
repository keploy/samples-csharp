using System.Collections.Concurrent;
using Microsoft.AspNetCore.Mvc;

namespace Keploy.Samples.Orders;

[ApiController]
[Route("orders")]
public sealed class OrderController : ControllerBase
{
    private static readonly Dictionary<string, decimal> PricesUsd = new(StringComparer.Ordinal)
    {
        ["keyboard"] = 49.00m,
        ["monitor"] = 189.00m,
        ["headset"] = 79.50m,
    };

    private static readonly ConcurrentDictionary<long, Order> Orders = new();
    private static long _lastId;

    private readonly ExchangeRates _rates;

    public OrderController(ExchangeRates rates)
    {
        _rates = rates;
    }

    [HttpPost]
    public async Task<ActionResult<Order>> Place([FromBody] NewOrder order, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(order.Item) || !PricesUsd.TryGetValue(order.Item, out var unitPrice))
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, detail: $"We do not sell {order.Item}");
        }
        if (order.Quantity < 1)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, detail: "quantity must be at least 1");
        }
        if (string.IsNullOrEmpty(order.Currency))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, detail: "We do not know the currency ");
        }

        var rate = await _rates.FromUsdAsync(order.Currency, ct);
        if (rate is null)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, detail: $"We do not know the currency {order.Currency}");
        }

        var totalUsd = unitPrice * order.Quantity;
        var total = Math.Round(totalUsd * rate.Value, 2, MidpointRounding.AwayFromZero);
        var id = Interlocked.Increment(ref _lastId);
        var placed = new Order(id, order.Item, order.Quantity, totalUsd, order.Currency, rate.Value, total);
        Orders[id] = placed;
        return StatusCode(StatusCodes.Status201Created, placed);
    }

    [HttpGet("{id:long}")]
    public ActionResult<Order> Find(long id)
    {
        if (!Orders.TryGetValue(id, out var order))
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, detail: $"There is no order {id}");
        }
        return Ok(order);
    }
}

public sealed record NewOrder(string? Item, int Quantity, string? Currency);

public sealed record Order(
    long Id,
    string Item,
    int Quantity,
    decimal TotalUsd,
    string Currency,
    decimal Rate,
    decimal Total);
