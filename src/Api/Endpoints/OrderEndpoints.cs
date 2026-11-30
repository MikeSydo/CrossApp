using System.Security.Cryptography;
using Api.Validation;
using Contracts;
using Core.Abstractions;
using Core.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Endpoints;

public static class OrderEndpoints
{
    public static void MapOrders(this WebApplication app)
    {
        var group = app.MapGroup("/api/orders").WithTags("Orders");

        group.MapGet("/", (IOrderStore store, int? page, int? pageSize, string? search, string? sortBy, bool? desc) =>
        {
            var p = page.GetValueOrDefault(1);
            var ps = pageSize.GetValueOrDefault(20);
            if (p < 1) p = 1;
            if (ps < 1) ps = 20;
            if (ps > 100) ps = 100;

            var all = store.List();
            IEnumerable<Order> query = all;

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(o =>
                    o.Id.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    o.CustomerId.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    o.Lines.Any(l => l.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                                     l.ProductId.Contains(search, StringComparison.OrdinalIgnoreCase)));
            }

            query = (sortBy?.ToLowerInvariant(), desc ?? false) switch
            {
                ("customer", false) => query.OrderBy(o => o.CustomerId),
                ("customer", true) => query.OrderByDescending(o => o.CustomerId),
                ("date", false) => query.OrderBy(o => o.CreatedAt),
                ("date", true) => query.OrderByDescending(o => o.CreatedAt),
                ("status", false) => query.OrderBy(o => o.Status),
                ("status", true) => query.OrderByDescending(o => o.Status),
                ("total", false) => query.OrderBy(o => o.Total),
                ("total", true) => query.OrderByDescending(o => o.Total),
                ("items", false) => query.OrderBy(o => o.Lines.Count),
                ("items", true) => query.OrderByDescending(o => o.Lines.Count),
                ("id", true) => query.OrderByDescending(o => o.Id),
                _ => query.OrderBy(o => o.Id)
            };

            var list = query.ToList();
            var total = list.Count;
            var items = list
                .Skip((p - 1) * ps)
                .Take(ps)
                .Select(o => o.ToApiDto())
                .ToList();

            return TypedResults.Ok(new PagedResult<OrderDto>(items, total));
        });

        group.MapGet("/{id}", Results<Ok<OrderDto>, NotFound>
            (string id, IOrderStore store) =>
            store.GetById(id) is { } found
                ? TypedResults.Ok(found.ToApiDto())
                : TypedResults.NotFound());

        group.MapGet("/{id}/total", Results<Ok<OrderTotalResponse>, NotFound>
            (string id, IOrderStore store) =>
            store.GetById(id) is { } found
                ? TypedResults.Ok(new OrderTotalResponse(found.Id, found.Total))
                : TypedResults.NotFound());

        group.MapPost("/", Results<Created<OrderDto>, ValidationProblem>
            (SaveOrderRequest request, IOrderStore store) =>
        {
            var id = $"O-{Convert.ToHexString(RandomNumberGenerator.GetBytes(3)).ToLowerInvariant()}";
            var created = Order.Create(id, request.EffectiveCustomer, request.CreatedAt);

            foreach (var line in request.Lines!)
            {
                created.AddLine(line.ProductId!, line.Name!, line.Price, line.Quantity);
            }

            store.Add(created);
            return TypedResults.Created($"/api/orders/{created.Id}", created.ToApiDto());
        }).AddEndpointFilter<ValidationFilter<SaveOrderRequest>>();

        group.MapPut("/{id}", Results<Ok<OrderDto>, NotFound, ValidationProblem>
            (string id, SaveOrderRequest request, IOrderStore store) =>
        {
            if (store.GetById(id) is null)
                return TypedResults.NotFound();

            var replacement = Order.Create(id, request.EffectiveCustomer, request.CreatedAt);
            foreach (var line in request.Lines!)
            {
                replacement.AddLine(line.ProductId!, line.Name!, line.Price, line.Quantity);
            }

            if (request.Status == OrderStatus.Confirmed)
            {
                replacement.Confirm();
            }
            else if (request.Status == OrderStatus.Cancelled)
            {
                replacement.Cancel();
            }

            store.Update(replacement);
            return TypedResults.Ok(replacement.ToApiDto());
        }).AddEndpointFilter<ValidationFilter<SaveOrderRequest>>();

        group.MapPost("/{id}/confirm", Results<Ok<OrderDto>, NotFound>
            (string id, IOrderStore store) =>
        {
            if (store.GetById(id) is not { } order)
                return TypedResults.NotFound();

            order.Confirm();
            store.Update(order);
            return TypedResults.Ok(order.ToApiDto());
        });

        group.MapPost("/{id}/cancel", Results<Ok<OrderDto>, NotFound>
            (string id, IOrderStore store) =>
        {
            if (store.GetById(id) is not { } order)
                return TypedResults.NotFound();

            order.Cancel();
            store.Update(order);
            return TypedResults.Ok(order.ToApiDto());
        });

        group.MapDelete("/{id}", Results<NoContent, NotFound>
            (string id, IOrderStore store) =>
            store.Remove(id)
                ? TypedResults.NoContent()
                : TypedResults.NotFound());
    }
}
