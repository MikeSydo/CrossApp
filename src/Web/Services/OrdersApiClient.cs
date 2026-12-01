using System.Net;
using global::Contracts;
using Web.Contracts;

namespace Web.Services;

public sealed class OrdersApiClient(HttpClient http)
{
    public async Task<PagedResult<OrderDto>> ListAsync(
        string? search = null,
        string? sortBy = null,
        bool desc = false,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        var query = new List<string>
        {
            $"page={page}",
            $"pageSize={pageSize}"
        };

        if (!string.IsNullOrWhiteSpace(search))
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");

        if (!string.IsNullOrWhiteSpace(sortBy))
            query.Add($"sortBy={Uri.EscapeDataString(sortBy.Trim())}");

        if (desc)
            query.Add("desc=true");

        var url = $"api/orders?{string.Join("&", query)}";
        var result = await http.GetFromJsonAsync<PagedResult<OrderDto>>(url, ct);
        return result ?? new PagedResult<OrderDto>([], 0);
    }

    public async Task<OrderDto?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/orders/{id}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<OrderDto>(ct);
    }

    public Task<ApiResult> CreateAsync(OrderModel m, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/orders", m, ct);

    public Task<ApiResult> UpdateAsync(OrderModel m, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, $"api/orders/{m.Id}", m, ct);

    public async Task<ApiResult> ConfirmAsync(string id, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.PostAsync($"api/orders/{id}/confirm", null, ct);
            if (response.IsSuccessStatusCode) return new ApiResult(true);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                var notFound = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(ct);
                return new ApiResult(false, notFound?.Detail ?? notFound?.Title ?? "Замовлення не знайдено.");
            }
            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                var conflict = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(ct);
                return new ApiResult(false, conflict?.Detail ?? conflict?.Title ?? "Неможливо підтвердити замовлення.");
            }

            return new ApiResult(false, $"Сервер повернув {(int)response.StatusCode}.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return new ApiResult(false, "Api недоступний. Перевірте, чи запущено src/Api.");
        }
    }

    public async Task<ApiResult> CancelAsync(string id, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.PostAsync($"api/orders/{id}/cancel", null, ct);
            if (response.IsSuccessStatusCode) return new ApiResult(true);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                var notFound = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(ct);
                return new ApiResult(false, notFound?.Detail ?? notFound?.Title ?? "Замовлення не знайдено.");
            }
            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                var conflict = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(ct);
                return new ApiResult(false, conflict?.Detail ?? conflict?.Title ?? "Неможливо скасувати замовлення.");
            }

            return new ApiResult(false, $"Сервер повернув {(int)response.StatusCode}.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return new ApiResult(false, "Api недоступний. Перевірте, чи запущено src/Api.");
        }
    }

    public async Task<ApiResult> DeleteAsync(string id, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.DeleteAsync($"api/orders/{id}", ct);
            if (response.IsSuccessStatusCode) return new ApiResult(true);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                var notFound = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(ct);
                return new ApiResult(false, notFound?.Detail ?? notFound?.Title ?? "Замовлення не знайдено - можливо, його вже видалили.");
            }

            return new ApiResult(false, $"Сервер повернув {(int)response.StatusCode}.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return new ApiResult(false, "Api недоступний. Перевірте, чи запущено src/Api.");
        }
    }

    private async Task<ApiResult> SendAsync(
        HttpMethod method,
        string url,
        OrderModel model,
        CancellationToken ct)
    {
        try
        {
            var payload = new
            {
                customer = model.Customer,
                createdAt = model.CreatedAt,
                status = model.Status,
                lines = model.Lines.Select(l => new
                {
                    productId = l.ProductId,
                    name = l.Name,
                    price = l.Price,
                    quantity = l.Quantity
                }).ToList()
            };

            using var request = new HttpRequestMessage(method, url)
            {
                Content = JsonContent.Create(payload)
            };

            using var response = await http.SendAsync(request, ct);

            if (response.IsSuccessStatusCode)
                return new ApiResult(true);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                var notFound = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(ct);
                return new ApiResult(false, notFound?.Detail ?? notFound?.Title ?? "Запис не знайдено - можливо, його вже видалили.");
            }

            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                var conflict = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(ct);
                return new ApiResult(false, conflict?.Detail ?? conflict?.Title ?? "Доменний конфлікт при збереженні замовлення.");
            }

            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var problem = await response.Content.ReadFromJsonAsync<ValidationProblemResponse>(ct);
                return new ApiResult(false, problem?.Title ?? "Дані не пройшли перевірку.", problem?.Errors);
            }

            return new ApiResult(false, $"Сервер повернув {(int)response.StatusCode}.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return new ApiResult(false, "Api недоступний. Перевірте, чи запущено src/Api.");
        }
    }
}
