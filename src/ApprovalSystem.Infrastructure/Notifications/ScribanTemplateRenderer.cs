using Scriban;

namespace ApprovalSystem.Infrastructure.Notifications;

public class ScribanTemplateRenderer
{
    public string Render(string template, IReadOnlyDictionary<string, object?> variables)
    {
        if (string.IsNullOrEmpty(template)) return string.Empty;
        try
        {
            var parsed = Template.Parse(template);
            if (parsed.HasErrors)
            {
                return template;  // 構文エラー時はテンプレートをそのまま返す（ログは呼び出し側）
            }
            return parsed.Render(variables);
        }
        catch
        {
            return template;
        }
    }
}
