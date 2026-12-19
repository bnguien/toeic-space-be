using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using ToeicSpace.Content.Application.Interfaces.Services;
using ToeicSpace.Content.Domain.Exceptions;

namespace ToeicSpace.Content.Infrastructure.Services;

public sealed class TeacherDirectory(HttpClient client, IHttpContextAccessor accessor) : ITeacherDirectory
{
    public async Task<bool> CanAssignAsync(Guid? teacherId, CancellationToken ct)
    {
        var http = accessor.HttpContext;
        if (client.BaseAddress == null || http == null ||
            !AuthenticationHeaderValue.TryParse(http.Request.Headers.Authorization.ToString(), out var header)
            || !header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase))
            throw Unavailable();

        var path = "/api/v1/admin/teachers/eligibility";
        if (teacherId is Guid id) path += $"?teacherId={id:D}";
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = header;
        try
        {
            using var response = await client.SendAsync(request, ct);
            if (response.StatusCode == System.Net.HttpStatusCode.Forbidden)
                throw new ContentRuleException("admin_required", "An active administrator is required.", 403);
            if (!response.IsSuccessStatusCode) throw Unavailable();
            return await response.Content.ReadFromJsonAsync<bool>(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            throw Unavailable();
        }
    }

    private static ContentRuleException Unavailable() =>
        new("teacher_directory_unavailable", "Teacher verification is unavailable.", 503);
}
