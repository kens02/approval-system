"use client";

import { FormEvent, useEffect, useState } from "react";
import { EmailTemplatePayload, EventType } from "@/lib/api/emailTemplates";
import { RouteListItem } from "@/lib/api/approvalRoutes";

const EVENT_TYPES: EventType[] = [
  "Submitted",
  "StepApproved",
  "Rejected",
  "Decided",
  "Closed",
  "Cancelled",
];

export interface EmailTemplateFormValue {
  routeId: string | null;
  eventType: EventType;
  subjectTemplate: string;
  bodyTemplate: string;
  isHtml: boolean;
}

export const newEmailTemplateFormValue = (): EmailTemplateFormValue => ({
  routeId: null,
  eventType: "Submitted",
  subjectTemplate: "",
  bodyTemplate: "",
  isHtml: false,
});

interface Props {
  initial: EmailTemplateFormValue;
  routes: RouteListItem[];
  busy?: boolean;
  onSubmit: (payload: EmailTemplatePayload) => Promise<void>;
  onCancel: () => void;
}

export function EmailTemplateForm({ initial, routes, busy, onSubmit, onCancel }: Props) {
  const [v, setV] = useState<EmailTemplateFormValue>(initial);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => setV(initial), [initial]);

  function localValidate(): string | null {
    if (!v.subjectTemplate.trim() || v.subjectTemplate.length > 200) return "件名は1〜200文字で入力してください";
    if (!v.bodyTemplate.trim()) return "本文は必須です";
    return null;
  }

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    const err = localValidate();
    if (err) {
      setError(err);
      return;
    }
    setError(null);
    try {
      await onSubmit({
        routeId: v.routeId,
        eventType: v.eventType,
        subjectTemplate: v.subjectTemplate,
        bodyTemplate: v.bodyTemplate,
        isHtml: v.isHtml,
      });
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <form onSubmit={handleSubmit} className="bg-white border border-gray-200 rounded p-6 max-w-3xl">
      <div className="grid grid-cols-2 gap-4 text-sm mb-4">
        <Field label="ルート（空: テナント共通）">
          <select
            value={v.routeId ?? ""}
            onChange={(e) => setV({ ...v, routeId: e.target.value || null })}
            className="w-full border border-gray-300 rounded px-2 py-1"
          >
            <option value="">テナント共通</option>
            {routes.map((r) => (
              <option key={r.id} value={r.id}>
                {r.name} ({r.applicantDisplayName})
              </option>
            ))}
          </select>
        </Field>
        <Field label="イベント種別">
          <select
            value={v.eventType}
            onChange={(e) => setV({ ...v, eventType: e.target.value as EventType })}
            className="w-full border border-gray-300 rounded px-2 py-1"
          >
            {EVENT_TYPES.map((t) => (
              <option key={t}>{t}</option>
            ))}
          </select>
        </Field>
      </div>

      <Field label="件名テンプレート (Scriban) *">
        <input
          value={v.subjectTemplate}
          onChange={(e) => setV({ ...v, subjectTemplate: e.target.value })}
          className="w-full border border-gray-300 rounded px-2 py-1 font-mono text-xs"
          placeholder="【承認依頼】{{ application_type }} - {{ applicant_name }}"
        />
      </Field>

      <div className="mt-3">
        <label className="block text-xs text-gray-500 mb-1">本文テンプレート (Scriban) *</label>
        <textarea
          value={v.bodyTemplate}
          onChange={(e) => setV({ ...v, bodyTemplate: e.target.value })}
          rows={12}
          className="w-full border border-gray-300 rounded px-2 py-1 font-mono text-xs"
          placeholder="{{ applicant_name }} さんから申請がありました..."
        />
      </div>

      <div className="mt-3 text-sm">
        <label className="flex items-center gap-2">
          <input
            type="checkbox"
            checked={v.isHtml}
            onChange={() => setV({ ...v, isHtml: !v.isHtml })}
          />
          HTML 形式
        </label>
      </div>

      {error && <p className="text-sm text-red-600 mt-3">{error}</p>}

      <div className="flex gap-2 mt-6">
        <button
          type="submit"
          disabled={busy}
          className="px-4 py-2 text-sm bg-gray-900 text-white rounded hover:bg-gray-800 disabled:opacity-50"
        >
          {busy ? "保存中..." : "保存"}
        </button>
        <button
          type="button"
          disabled={busy}
          onClick={onCancel}
          className="px-4 py-2 text-sm border border-gray-300 rounded hover:bg-gray-100 disabled:opacity-50"
        >
          キャンセル
        </button>
      </div>
    </form>
  );
}

function Field({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <label className="block">
      <span className="block text-xs text-gray-500 mb-1">{label}</span>
      {children}
    </label>
  );
}
