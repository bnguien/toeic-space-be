using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ToeicSpace.Identity.API.Assistant.Actions;

public sealed class AdminActionOptions
{
    public const string SectionName = "AssistantActions";

    /// <summary>The API gateway as this service reaches it. Empty turns the assistant's actions off.</summary>
    public string? GatewayBaseUrl { get; init; }

    /// <summary>Public origin of the admin site, e.g. <c>https://toeicspace.example</c>. Empty: the assistant gives no links.</summary>
    public string? SiteUrl { get; init; }
}

/// <summary>
/// Calls the TOEIC Space services through the gateway with the caller's own token, so each service keeps deciding what
/// that caller may read or change and records the admin in its audit log.
/// </summary>
public sealed class AdminActionApi(HttpClient http)
{
    private const int MaxMessageLength = 300;

    public bool Enabled => http.BaseAddress is not null;

    public Task<JsonNode?> GetAsync(string path, string bearer, CancellationToken ct)
        => SendAsync(new AdminApiRequest(HttpMethod.Get, path), bearer, ct);

    public async Task<JsonNode?> SendAsync(AdminApiRequest call, string bearer, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(call.Method, call.Path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        if (call.Body is not null)
        {
            request.Content = new StringContent(call.Body.ToJsonString(), Encoding.UTF8, "application/json");
        }

        string body;
        int status;
        try
        {
            using var response = await http.SendAsync(request, ct);
            status = (int)response.StatusCode;
            body = await response.Content.ReadAsStringAsync(ct);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new AdminActionException(StatusCodes.Status503ServiceUnavailable, "service_unavailable",
                "Dịch vụ đang không phản hồi, thử lại sau ít phút.");
        }

        if (status is >= 200 and < 300)
        {
            return string.IsNullOrWhiteSpace(body) ? null : JsonNode.Parse(body);
        }

        throw Refusal(status, body);
    }

    /// <summary>Keeps the service's own reason: the admin needs it to know what to fix.</summary>
    private static AdminActionException Refusal(int status, string body)
    {
        string? detail = null;
        var code = "service_refused";
        try
        {
            if (JsonNode.Parse(body) is JsonObject problem)
            {
                detail = Text(problem, "detail") ?? Text(problem, "message") ?? Text(problem, "title");
                code = Text(problem, "code") ?? Text(problem, "errorCode") ?? code;
            }
        }
        catch (JsonException)
        {
            // Not a problem document: fall back to the status.
        }

        var message = status switch
        {
            StatusCodes.Status404NotFound => "Không tìm thấy dữ liệu này nữa.",
            StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden => "Tài khoản không có quyền làm việc này.",
            StatusCodes.Status429TooManyRequests => "Hệ thống đang nhận quá nhiều yêu cầu, thử lại sau một phút.",
            >= 500 => "Dịch vụ gặp lỗi khi xử lý.",
            _ when detail is not null => $"Hệ thống từ chối: {(detail.Length > MaxMessageLength ? detail[..MaxMessageLength] : detail)}",
            _ => "Hệ thống từ chối thao tác này."
        };

        return new AdminActionException(status >= 500 ? StatusCodes.Status502BadGateway : status, code, message);
    }

    private static string? Text(JsonObject source, string name)
        => source[name] is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text : null;
}
