using ApprovalSystem.Infrastructure.Notifications;

namespace ApprovalSystem.UnitTests.Notifications;

public class ScribanTemplateRendererTests
{
    private readonly ScribanTemplateRenderer _r = new();

    [Fact]
    public void RendersSimpleVariable()
    {
        var output = _r.Render(
            "Hello {{ name }}",
            new Dictionary<string, object?> { ["name"] = "山田" });
        Assert.Equal("Hello 山田", output);
    }

    [Fact]
    public void RendersMissingVariableAsEmpty()
    {
        var output = _r.Render(
            "[{{ missing }}]",
            new Dictionary<string, object?>());
        Assert.Equal("[]", output);
    }

    [Fact]
    public void RendersConditional()
    {
        var output = _r.Render(
            "{{ if comment }}{{ comment }}{{ else }}(none){{ end }}",
            new Dictionary<string, object?> { ["comment"] = "理由不明" });
        Assert.Equal("理由不明", output);
    }

    [Fact]
    public void InvalidTemplate_ReturnsTemplateAsIs()
    {
        // 構文エラー時はテンプレートをそのまま返す
        var template = "{{ if }} {{end}";
        var output = _r.Render(template, new Dictionary<string, object?>());
        Assert.Equal(template, output);
    }

    [Fact]
    public void EmptyTemplate_ReturnsEmpty()
    {
        Assert.Equal("", _r.Render("", new Dictionary<string, object?>()));
    }
}
