using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace NtfyMe;

/// <summary>
/// Sends a notification through ntfy (https://ntfy.sh): the ntfy app on the tablet, subscribed to the same topic,
/// shows it. JSON publishing, so titles with accents need no header encoding. Sending never blocks the game; errors
/// wait in <see cref="Errors"/> for the next frame to log them.
/// </summary>
public static class Ntfy
{
    static readonly HttpClient s_http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static readonly ConcurrentQueue<string> Errors = new();

    public static void Send(Settings settings, string title, string message, string tags = "gift")
    {
        if (string.IsNullOrWhiteSpace(settings.Topic)) { Errors.Enqueue("No ntfy topic set: nothing was sent."); return; }
        var body = new
        {
            topic = settings.Topic.Trim(),
            title,
            message,
            tags = tags.Split(','),
            priority = Math.Clamp(settings.Priority, 1, 5),
        };
        string server = (string.IsNullOrWhiteSpace(settings.Server) ? Settings.DefaultServer : settings.Server.Trim()).TrimEnd('/');
        Task.Run(async () =>
        {
            try
            {
                using HttpResponseMessage response = await s_http.PostAsJsonAsync(server + "/", body);
                if (!response.IsSuccessStatusCode)
                    Errors.Enqueue($"ntfy answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            }
            catch (Exception e) { Errors.Enqueue("ntfy could not be reached: " + e.Message); }
        });
    }
}
