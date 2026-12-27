namespace ToeicSpace.Notification.Application.Models;

/// <summary>One push for one device. <c>Data</c> tells the app which screen to open.</summary>
public sealed record PushMessage(string Token, string Title, string Body, IReadOnlyDictionary<string, string> Data);
