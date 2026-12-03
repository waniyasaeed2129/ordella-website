using System.Text.Json;

namespace Ordella_deliverable2.Services;

/// <summary>Deliverable 4 — store/read complex objects in ISession as JSON.</summary>
public static class SessionExtensions
{
    public static void SetObject<T>(this ISession session, string key, T value) =>
        session.SetString(key, JsonSerializer.Serialize(value));

    public static T? GetObject<T>(this ISession session, string key)
    {
        var json = session.GetString(key);
        return json is null ? default : JsonSerializer.Deserialize<T>(json);
    }
}
