"use client";

import { useParams, useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import {
  EmailTemplatePayload,
  getTemplate,
  updateTemplate,
} from "@/lib/api/emailTemplates";
import { RouteListItem, listRoutes } from "@/lib/api/approvalRoutes";
import {
  EmailTemplateForm,
  EmailTemplateFormValue,
  newEmailTemplateFormValue,
} from "@/components/EmailTemplateForm";
import { useToast } from "@/components/Toast";

export default function EditEmailTemplatePage() {
  const params = useParams<{ id: string }>();
  const router = useRouter();
  const toast = useToast();
  const [initial, setInitial] = useState<EmailTemplateFormValue | null>(null);
  const [routes, setRoutes] = useState<RouteListItem[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    async function load() {
      try {
        const [t, r] = await Promise.all([getTemplate(params.id), listRoutes()]);
        if (cancelled) return;
        setRoutes(r);
        setInitial({
          ...newEmailTemplateFormValue(),
          routeId: t.routeId,
          eventType: t.eventType,
          subjectTemplate: t.subjectTemplate,
          bodyTemplate: t.bodyTemplate,
          isHtml: t.isHtml,
        });
      } catch (e) {
        if (!cancelled) setError((e as Error).message);
      }
    }
    void load();
    return () => {
      cancelled = true;
    };
  }, [params.id]);

  async function handleUpdate(payload: EmailTemplatePayload) {
    setBusy(true);
    try {
      await updateTemplate(params.id, payload);
      toast.show("テンプレートを更新しました", "success");
      router.push("/admin/email-templates");
    } finally {
      setBusy(false);
    }
  }

  if (error) {
    return (
      <div>
        <p className="text-sm text-red-600">{error}</p>
        <button
          onClick={() => router.push("/admin/email-templates")}
          className="text-sm text-blue-700 hover:underline"
        >
          ← 一覧に戻る
        </button>
      </div>
    );
  }
  if (!initial) {
    return <div className="text-sm text-gray-500">読み込み中...</div>;
  }

  return (
    <div>
      <h3 className="text-base font-semibold mb-4">テンプレート編集</h3>
      <EmailTemplateForm
        initial={initial}
        routes={routes}
        busy={busy}
        onSubmit={handleUpdate}
        onCancel={() => router.push("/admin/email-templates")}
      />
    </div>
  );
}
