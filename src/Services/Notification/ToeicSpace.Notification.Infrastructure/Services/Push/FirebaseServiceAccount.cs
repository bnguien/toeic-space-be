using System.Text;
using Google.Apis.Auth.OAuth2;

namespace ToeicSpace.Notification.Infrastructure.Services.Push;

/// <summary>Reads the service account from configuration (env: <c>Firebase__ServiceAccountBase64</c>).</summary>
public static class FirebaseServiceAccount
{
    public const string ConfigurationKey = "Firebase:ServiceAccountBase64";

    public static GoogleCredential Parse(string base64)
    {
        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
            return CredentialFactory.FromJson<ServiceAccountCredential>(json).ToGoogleCredential();
        }
        catch (Exception)
        {
            // The original exception is dropped on purpose: it may quote parts of the key.
            throw new InvalidOperationException(
                $"{ConfigurationKey} must be a Firebase service account JSON file encoded as Base64.");
        }
    }
}
