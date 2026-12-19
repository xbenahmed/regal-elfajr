using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RegalElfajr.Api.Features.Push;

/// <summary>Builds the ngsw-format push payload. It never sets silent, sound, vibrate or requireInteraction.</summary>
public static class PushPayload
{
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Build(ReminderCopy.Text copy, string tag, string url = "/today")
    {
        var payload = new JsonObject
        {
            ["notification"] = new JsonObject
            {
                ["title"] = copy.Title,
                ["body"] = copy.Body,
                ["icon"] = "/icons/icon-192.png",
                ["badge"] = "/icons/badge-96.png",
                ["lang"] = "ar",
                ["dir"] = "rtl",
                ["tag"] = tag,
                ["renotify"] = true,
                ["actions"] = new JsonArray(new JsonObject { ["action"] = "ok", ["title"] = "تمام" }),
                ["data"] = new JsonObject
                {
                    ["onActionClick"] = new JsonObject
                    {
                        ["default"] = new JsonObject { ["operation"] = "navigateLastFocusedOrOpen", ["url"] = url },
                    },
                },
            },
        };
        return payload.ToJsonString(Options);
    }
}
