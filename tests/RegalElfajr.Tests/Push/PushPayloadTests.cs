using System.Text.Json;
using RegalElfajr.Api.Features.Push;

namespace RegalElfajr.Tests.Push;

public class PushPayloadTests
{
    [Fact]
    public void Payload_has_the_ngsw_shape()
    {
        var json = PushPayload.Build(new ReminderCopy.Text("العنوان", "المحتوى"), "fajr-20261215");
        using var doc = JsonDocument.Parse(json);
        var n = doc.RootElement.GetProperty("notification");
        Assert.Equal("العنوان", n.GetProperty("title").GetString());
        Assert.Equal("المحتوى", n.GetProperty("body").GetString());
        Assert.Equal("/icons/icon-192.png", n.GetProperty("icon").GetString());
        Assert.Equal("/icons/badge-96.png", n.GetProperty("badge").GetString());
        Assert.Equal("ar", n.GetProperty("lang").GetString());
        Assert.Equal("rtl", n.GetProperty("dir").GetString());
        Assert.Equal("fajr-20261215", n.GetProperty("tag").GetString());

        var action = Assert.Single(n.GetProperty("actions").EnumerateArray());
        Assert.Equal("ok", action.GetProperty("action").GetString());
        Assert.Equal("تمام", action.GetProperty("title").GetString());

        var click = n.GetProperty("data").GetProperty("onActionClick").GetProperty("default");
        Assert.Equal("navigateLastFocusedOrOpen", click.GetProperty("operation").GetString());
        Assert.Equal("/today", click.GetProperty("url").GetString());
    }

    [Fact]
    public void Payload_never_sets_silent_sound_vibrate_or_requireInteraction()
    {
        var json = PushPayload.Build(new ReminderCopy.Text("a", "b"), "t");
        using var doc = JsonDocument.Parse(json);
        var n = doc.RootElement.GetProperty("notification");
        foreach (var banned in new[] { "silent", "sound", "vibrate", "requireInteraction" })
            Assert.False(n.TryGetProperty(banned, out _), banned);
        Assert.True(n.GetProperty("renotify").GetBoolean());
        Assert.DoesNotContain("silent", json);
        Assert.DoesNotContain("vibrate", json);
    }
}
