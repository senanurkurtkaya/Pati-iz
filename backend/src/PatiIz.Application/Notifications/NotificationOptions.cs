namespace PatiIz.Application.Notifications;

public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    /// <summary>İlk ihbar hemen gider; bu süre içindeki sonrakiler tek özet e-postada toplanır.</summary>
    public int DigestWindowMinutes { get; set; } = 15;

    public TimeSpan DigestWindow => TimeSpan.FromMinutes(DigestWindowMinutes);
}

/// <summary>E-postalardaki bağlantılar için uygulamanın herkese açık adresi.</summary>
public sealed class AppLinkOptions
{
    public const string SectionName = "App";

    public string PublicBaseUrl { get; set; } = "http://localhost:3000";

    public string Link(string path) => PublicBaseUrl.TrimEnd('/') + path;
}
