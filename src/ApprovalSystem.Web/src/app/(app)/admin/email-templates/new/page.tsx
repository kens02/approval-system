"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { createTemplate, EmailTemplatePayload } from "@/lib/api/emailTemplates";
import { RouteListItem, listRoutes } from "@/lib/api/approvalRoutes";
import { EmailTemplateForm, newEmailTemplateFormValue } from "@/components/EmailTemplateForm";
import { useToast } from "@/components/Toast";

export default function NewEmailTemplatePage() {
  const router = useRouter();
  const toast = useToast();
  const [routes, setRoutes] = useState<RouteListItem[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    async function load() {
      try {
        const r = await listRoutes();
        if (!cancelled) setRoutes(r);
      } catch (e) {
        if (!cancelled) setError((e as Error).message);
      }
    }
    void load();
    return () => {
      cancelled = true;
    };
  }, []);

  async function handleCreate(payload: EmailTemplatePayload) {
    setBusy(true);
    try {
      await createTemplate(payload);
      toast.show("テンプレートを作成しました", "success");
      router.push("/admin/email-templates");
    } finally {
      setBusy(false);
    }
  }

  if (error) return <p className="text-sm text-red-600">{error}</p>;

  return (
    <div>
      <h3 className="text-base font-semibold mb-4">新規テンプレート</h3>
      <EmailTemplateForm
        initial={newEmailTemplateFormValue()}
        routes={routes}
        busy={busy}
        onSubmit={handleCreate}
        onCancel={() => router.push("/admin/email-templates")}
      />
    </div>
  );
}
