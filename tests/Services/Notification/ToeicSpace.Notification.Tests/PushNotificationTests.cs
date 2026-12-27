using System.Net;
using System.Text;
using System.Text.Json;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Http;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ToeicSpace.Notification.Application.DTOs;
using ToeicSpace.Notification.Application.Interfaces;
using ToeicSpace.Notification.Application.Models;
using ToeicSpace.Notification.Application.Services;
using ToeicSpace.Notification.Domain.Entities;
using ToeicSpace.Notification.Infrastructure.Consumers;
using ToeicSpace.Notification.Infrastructure.Services.Push;
using Xunit;

namespace ToeicSpace.Notification.Tests;

public sealed class PushNotificationTests
{
    [Fact]
    public async Task Sends_to_every_device_of_each_recipient_and_forgets_rejected_tokens()
    {
        var student = Guid.NewGuid();
        var teacher = Guid.NewGuid();
        var devices = new RecordingDevices((student, "phone"), (student, "tablet"), (teacher, "teacher-phone"),
            (Guid.NewGuid(), "stranger"));
        var sender = new RecordingSender("tablet");
        var forStudent = Notice(relatedEntityId: Guid.NewGuid(), path: "/my-classes/1");
        var forTeacher = Notice();

        await Delivery(devices, sender).DeliverAsync(
            new Dictionary<Guid, NotificationDto> { [student] = forStudent, [teacher] = forTeacher }, default);

        Assert.Equal(["phone", "tablet", "teacher-phone"], sender.Messages.Select(x => x.Token));
        var message = sender.Messages[0];
        Assert.Equal(forStudent.Id.ToString(), message.Data["notificationId"]);
        Assert.Equal(forStudent.RelatedEntityId.ToString(), message.Data["relatedEntityId"]);
        Assert.Equal("/my-classes/1", message.Data["navigationPath"]);
        Assert.Equal(forTeacher.Id.ToString(), sender.Messages[2].Data["notificationId"]);
        Assert.DoesNotContain("navigationPath", sender.Messages[2].Data.Keys);
        Assert.Equal(["phone", "teacher-phone", "stranger"], devices.Rows.Select(x => x.Token));
    }

    [Fact]
    public async Task Queued_notifications_reach_the_devices_through_the_push_consumer()
    {
        var user = Guid.NewGuid();
        var notice = Notice(relatedEntityId: Guid.NewGuid(), path: "/my-classes/1");
        var sender = new RecordingSender();
        await using var provider = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IPushSender>(sender)
            .AddSingleton<IDeviceTokenRepository>(new RecordingDevices((user, "phone")))
            .AddScoped<PushNotificationDelivery>()
            .AddScoped<IPushQueue, MassTransitPushQueue>()
            .AddMassTransitTestHarness(bus =>
                bus.AddConsumer<PushNotificationsRequestedConsumer>(typeof(PushNotificationsRequestedConsumerDefinition)))
            .BuildServiceProvider(true);
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        await using (var scope = provider.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IPushQueue>()
                .EnqueueAsync(new Dictionary<Guid, NotificationDto> { [user] = notice });

        Assert.True(await harness.Consumed.Any<PushNotificationsRequested>());
        var message = Assert.Single(sender.Messages);
        Assert.Equal(("phone", "Tiêu đề"), (message.Token, message.Title));
        Assert.Equal(notice.Id.ToString(), message.Data["notificationId"]);
        Assert.Equal("/my-classes/1", message.Data["navigationPath"]);
    }

    [Fact]
    public async Task Does_not_read_devices_when_push_is_not_configured()
    {
        var delivery = Delivery(new RecordingDevices { Fails = true }, new DisabledPushSender());
        await delivery.DeliverAsync(new Dictionary<Guid, NotificationDto> { [Guid.NewGuid()] = Notice() }, default);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task A_failure_never_reaches_the_caller(bool databaseFails, bool providerFails)
    {
        var user = Guid.NewGuid();
        var devices = new RecordingDevices((user, "phone")) { Fails = databaseFails };
        var delivery = Delivery(devices, new RecordingSender { Fails = providerFails });
        await delivery.DeliverAsync(new Dictionary<Guid, NotificationDto> { [user] = Notice() }, default);
    }

    [Fact]
    public async Task Shortens_a_long_body_without_splitting_an_emoji()
    {
        var user = Guid.NewGuid();
        var sender = new RecordingSender();
        var body = new string('ệ', 238) + "🎉" + new string('ệ', 100);
        await Delivery(new RecordingDevices((user, "phone")), sender)
            .DeliverAsync(new Dictionary<Guid, NotificationDto> { [user] = Notice(body: body) }, default);
        Assert.Equal(new string('ệ', 238) + "…", Assert.Single(sender.Messages).Body);
    }

    [Fact]
    public async Task Fcm_reports_only_the_tokens_that_can_never_work_again()
    {
        var handler = new FakeFcm(token => token switch
        {
            "uninstalled" => (HttpStatusCode.NotFound, "NOT_FOUND", "UNREGISTERED"),
            "other-project" => (HttpStatusCode.Forbidden, "PERMISSION_DENIED", "SENDER_ID_MISMATCH"),
            "malformed" => (HttpStatusCode.BadRequest, "INVALID_ARGUMENT", "INVALID_ARGUMENT"),
            _ => (HttpStatusCode.OK, null, null)
        });
        using var sender = Sender(handler);

        var rejected = await sender.SendAsync(
            [Push("phone"), Push("uninstalled"), Push("malformed"), Push("other-project")], default);

        // A sender mismatch may be our own wrong key, so the token is kept.
        Assert.Equal(["uninstalled"], rejected);
        using var request = JsonDocument.Parse(handler.Bodies["phone"]);
        var message = request.RootElement.GetProperty("message");
        Assert.Equal("Tiêu đề", message.GetProperty("notification").GetProperty("title").GetString());
        Assert.Equal("Created", message.GetProperty("data").GetProperty("type").GetString());
        Assert.Equal("high", message.GetProperty("android").GetProperty("priority").GetString());
        Assert.Equal("86400s", message.GetProperty("android").GetProperty("ttl").GetString());
    }

    [Fact]
    public async Task Fcm_splits_more_messages_than_one_batch_allows()
    {
        var handler = new FakeFcm(_ => (HttpStatusCode.OK, null, null));
        using var sender = Sender(handler);
        Assert.Empty(await sender.SendAsync(Enumerable.Range(0, 501).Select(i => Push($"device-{i}")).ToArray(), default));
        Assert.Equal(501, handler.Bodies.Count);
    }

    [Theory]
    [InlineData("not base64!")]
    [InlineData("eyJwcml2YXRlX2tleSI6InNlY3JldCJ9")] // {"private_key":"secret"}
    public void A_malformed_service_account_is_reported_without_quoting_it(string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => FirebaseServiceAccount.Parse(value));
        Assert.Contains(FirebaseServiceAccount.ConfigurationKey, error.Message);
        Assert.DoesNotContain("secret", error.ToString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_service_account_must_name_its_project(bool hasProject)
    {
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        var account = new Dictionary<string, string>
        {
            ["type"] = "service_account",
            ["client_email"] = "push@test-project.iam.gserviceaccount.com",
            ["private_key"] = rsa.ExportPkcs8PrivateKeyPem()
        };
        if (hasProject)
            account["project_id"] = "test-project";
        var value = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(account));

        if (hasProject)
            Assert.NotNull(FirebaseServiceAccount.Parse(value));
        else
            Assert.Contains("project_id", Assert.Throws<InvalidOperationException>(
                () => FirebaseServiceAccount.Parse(value)).Message);
    }

    private static NotificationDto Notice(string body = "Nội dung", Guid? relatedEntityId = null, string? path = null) =>
        new(Guid.NewGuid(), "Tiêu đề", body, "Created", "Tests", relatedEntityId, path, DateTime.UtcNow, null);

    private static PushMessage Push(string token) =>
        new(token, "Tiêu đề", "Nội dung", new Dictionary<string, string> { ["type"] = "Created" });

    private static PushNotificationDelivery Delivery(IDeviceTokenRepository devices, IPushSender sender) =>
        new(devices, sender, NullLogger<PushNotificationDelivery>.Instance);

    private static FcmPushSender Sender(FakeFcm handler) => new(new AppOptions
    {
        Credential = GoogleCredential.FromAccessToken("test"),
        ProjectId = "test-project",
        HttpClientFactory = new FakeHttpClientFactory(handler)
    }, NullLogger<FcmPushSender>.Instance);

    private sealed class RecordingSender(params string[] rejected) : IPushSender
    {
        public bool Fails { get; init; }
        public bool IsEnabled => true;
        public List<PushMessage> Messages { get; } = [];

        public Task<IReadOnlyCollection<string>> SendAsync(IReadOnlyCollection<PushMessage> messages, CancellationToken ct)
        {
            if (Fails)
                throw new HttpRequestException("Provider unavailable.");
            Messages.AddRange(messages);
            return Task.FromResult<IReadOnlyCollection<string>>(rejected);
        }
    }

    private sealed class RecordingDevices(params (Guid UserId, string Token)[] devices) : IDeviceTokenRepository
    {
        public bool Fails { get; init; }
        public List<DeviceToken> Rows { get; } =
            devices.Select(x => new DeviceToken(x.UserId, x.Token, DateTime.UtcNow)).ToList();

        public Task<IReadOnlyList<DeviceToken>> ListAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct) =>
            Fails
                ? throw new InvalidOperationException("Database unavailable.")
                : Task.FromResult<IReadOnlyList<DeviceToken>>(Rows.Where(x => userIds.Contains(x.UserId)).ToArray());

        public Task RemoveAsync(IReadOnlyCollection<string> tokens, CancellationToken ct)
        {
            Rows.RemoveAll(x => tokens.Contains(x.Token));
            return Task.CompletedTask;
        }

        public Task RemoveForUserAsync(Guid userId, DateTime registeredUntil, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task RegisterAsync(Guid userId, string token, DateTime updatedAt, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task UnregisterAsync(Guid userId, string token, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : HttpClientFactory
    {
        protected override HttpMessageHandler CreateHandler(CreateHttpClientArgs args) => handler;
    }

    private sealed class FakeFcm(Func<string, (HttpStatusCode Status, string? Error, string? Code)> respond)
        : HttpMessageHandler
    {
        public System.Collections.Concurrent.ConcurrentDictionary<string, string> Bodies { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            // The SDK compresses request bodies.
            await using var content = await request.Content!.ReadAsStreamAsync(ct);
            await using var plain = request.Content.Headers.ContentEncoding.Contains("gzip")
                ? new System.IO.Compression.GZipStream(content, System.IO.Compression.CompressionMode.Decompress)
                : content;
            using var reader = new StreamReader(plain);
            var body = await reader.ReadToEndAsync(ct);
            using var json = JsonDocument.Parse(body);
            var token = json.RootElement.GetProperty("message").GetProperty("token").GetString()!;
            Bodies[token] = body;

            var (status, error, code) = respond(token);
            var response = error is null
                ? """{"name":"projects/test-project/messages/1"}"""
                : $$$"""
                  {"error":{"status":"{{{error}}}","message":"Rejected","details":[
                    {"@type":"type.googleapis.com/google.firebase.fcm.v1.FcmError","errorCode":"{{{code}}}"}]}}
                  """;
            return new(status) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }
    }
}
