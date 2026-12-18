using System.Text.Json;
using System.Text.RegularExpressions;

namespace RegalElfajr.Tests.Security;

// The CSP forbids inline script and inline event handlers (Decision 2). These checks keep the
// static HTML and the production build settings that make that true.
public class CspCompatibilityTests
{
    private static readonly Regex InlineScriptTag = new(@"<script\b(?![^>]*\bsrc\s*=)[^>]*>", RegexOptions.IgnoreCase);
    private static readonly Regex InlineEventHandler = new(@"\son[a-z]+=", RegexOptions.IgnoreCase);

    [Fact]
    public void SourceIndexHtml_HasNoInlineScriptOrEventHandlers()
    {
        var html = File.ReadAllText(Path.Combine(RepoRoot(), "src", "RegalElfajr.Web", "src", "index.html"));

        AssertNoInlineScriptOrHandlers(html, "src/index.html");
    }

    [Fact]
    public void WwwrootIndexHtml_HasNoInlineScriptOrEventHandlers_WhenBuilt()
    {
        var path = Path.Combine(RepoRoot(), "src", "RegalElfajr.Api", "wwwroot", "index.html");
        if (!File.Exists(path))
        {
            return; // not built yet; nothing to check
        }

        AssertNoInlineScriptOrHandlers(File.ReadAllText(path), "wwwroot/index.html");
    }

    [Fact]
    public void ProductionBuild_DisablesInlineCriticalCss()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "src", "RegalElfajr.Web", "angular.json")));

        var inlineCritical = doc.RootElement
            .GetProperty("projects")
            .GetProperty("regal-elfajr-web")
            .GetProperty("architect")
            .GetProperty("build")
            .GetProperty("configurations")
            .GetProperty("production")
            .GetProperty("optimization")
            .GetProperty("styles")
            .GetProperty("inlineCritical");

        Assert.Equal(JsonValueKind.False, inlineCritical.ValueKind);
    }

    private static void AssertNoInlineScriptOrHandlers(string html, string name)
    {
        Assert.False(InlineScriptTag.IsMatch(html), $"{name} has an inline <script> (no src).");
        Assert.False(InlineEventHandler.IsMatch(html), $"{name} has an inline on* event handler attribute.");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "RegalElfajr.Web", "angular.json")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Repo root (containing src/RegalElfajr.Web/angular.json) not found.");
    }
}
