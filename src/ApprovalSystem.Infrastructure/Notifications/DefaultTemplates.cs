using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Infrastructure.Notifications;

// 組み込みデフォルトテンプレート。DB に当該イベントのテンプレートが無い場合のフォールバック。
internal static class DefaultTemplates
{
    public record Template(string Subject, string Body);

    public static Template For(EventType ev) => ev switch
    {
        EventType.Submitted => new(
            "【承認依頼】{{ application_type }} - {{ applicant_name }}",
            """
            {{ applicant_name }} さんから申請が提出されました。

            申請番号: {{ application_number }}
            区分: {{ application_type }}
            期間: {{ date_from }}{{ if date_from != date_to }} ～ {{ date_to }}{{ end }}{{ if time_from }}  {{ time_from }}-{{ time_to }}{{ end }}

            承認をお願いいたします。
            """),
        EventType.StepApproved => new(
            "【承認依頼】{{ application_type }} - {{ applicant_name }}（次ステップ）",
            """
            前ステップの承認が完了しました。次のご担当者様、ご対応をお願いいたします。

            申請番号: {{ application_number }}
            申請者: {{ applicant_name }}
            現在ステップ: {{ current_step_order }}
            """),
        EventType.Rejected => new(
            "【差し戻し】{{ application_type }} - {{ application_number }}",
            """
            申請が差し戻されました。内容を確認のうえ、修正・再提出をお願いします。

            申請番号: {{ application_number }}
            コメント:
            {{ comment }}
            """),
        EventType.Decided => new(
            "【決裁完了】{{ application_type }} - {{ application_number }}",
            """
            申請が決裁されました。クローズ処理をお願いいたします。

            申請番号: {{ application_number }}
            申請者: {{ applicant_name }}
            """),
        EventType.Closed => new(
            "【完了通知】{{ application_type }} - {{ application_number }}",
            """
            申請のクローズ処理が完了しました。

            申請番号: {{ application_number }}
            """),
        EventType.Cancelled => new(
            "【取り消し】{{ application_type }} - {{ application_number }}",
            """
            申請が取り消されました。

            申請番号: {{ application_number }}
            申請者: {{ applicant_name }}
            """),
        _ => new("【通知】{{ application_number }}", "申請に動きがありました。"),
    };
}
