"use client";

import { FormEvent, useEffect, useState } from "react";
import { RoutePayload, StepType } from "@/lib/api/approvalRoutes";
import { UserListItem } from "@/lib/api/users";

const STEP_TYPES: StepType[] = ["Consulted", "Approval", "Decision"];

export interface RouteFormValue {
  name: string;
  applicantUserId: string;
  steps: { stepOrder: number; stepType: StepType; assigneeUserId: string }[];
}

export const newRouteFormValue = (): RouteFormValue => ({
  name: "",
  applicantUserId: "",
  steps: [{ stepOrder: 1, stepType: "Decision", assigneeUserId: "" }],
});

interface Props {
  initial: RouteFormValue;
  users: UserListItem[];
  busy?: boolean;
  onSubmit: (payload: RoutePayload) => Promise<void>;
  onCancel: () => void;
}

export function RouteForm({ initial, users, busy, onSubmit, onCancel }: Props) {
  const [v, setV] = useState<RouteFormValue>(initial);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => setV(initial), [initial]);

  function addStep() {
    setV((prev) => ({
      ...prev,
      steps: [
        ...prev.steps,
        { stepOrder: prev.steps.length + 1, stepType: "Approval", assigneeUserId: "" },
      ],
    }));
  }

  function removeStep(idx: number) {
    setV((prev) => ({
      ...prev,
      steps: prev.steps
        .filter((_, i) => i !== idx)
        .map((s, i) => ({ ...s, stepOrder: i + 1 })),
    }));
  }

  function moveStep(idx: number, direction: -1 | 1) {
    const newIdx = idx + direction;
    if (newIdx < 0 || newIdx >= v.steps.length) return;
    const next = [...v.steps];
    [next[idx], next[newIdx]] = [next[newIdx], next[idx]];
    next.forEach((s, i) => (s.stepOrder = i + 1));
    setV({ ...v, steps: next });
  }

  function updateStep(idx: number, patch: Partial<RouteFormValue["steps"][number]>) {
    setV((prev) => ({
      ...prev,
      steps: prev.steps.map((s, i) => (i === idx ? { ...s, ...patch } : s)),
    }));
  }

  function localValidate(): string | null {
    if (!v.name.trim()) return "ルート名は必須です";
    if (!v.applicantUserId) return "申請者を選択してください";
    if (v.steps.length === 0) return "ステップを最低1件追加してください";
    if (!v.steps.some((s) => s.stepType === "Decision")) return "Decision ステップが最低1件必要です";
    if (v.steps.some((s) => !s.assigneeUserId)) return "全ステップに担当者を指定してください";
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
        name: v.name,
        applicantUserId: v.applicantUserId,
        steps: v.steps.map((s) => ({
          stepOrder: s.stepOrder,
          stepType: s.stepType,
          assigneeUserId: s.assigneeUserId,
        })),
      });
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <form onSubmit={handleSubmit} className="bg-white border border-gray-200 rounded p-6 max-w-3xl">
      <div className="grid grid-cols-2 gap-4 text-sm mb-6">
        <Field label="ルート名 *">
          <input
            value={v.name}
            onChange={(e) => setV({ ...v, name: e.target.value })}
            className="w-full border border-gray-300 rounded px-2 py-1"
          />
        </Field>
        <Field label="申請者 *">
          <select
            value={v.applicantUserId}
            onChange={(e) => setV({ ...v, applicantUserId: e.target.value })}
            className="w-full border border-gray-300 rounded px-2 py-1"
          >
            <option value="">選択してください</option>
            {users.map((u) => (
              <option key={u.id} value={u.id}>
                {u.displayName} ({u.email})
              </option>
            ))}
          </select>
        </Field>
      </div>

      <h4 className="text-sm font-semibold mb-2">ステップ</h4>
      <div className="space-y-2 mb-4">
        {v.steps.map((s, idx) => (
          <div key={idx} className="flex items-center gap-2 text-sm border border-gray-200 rounded p-2">
            <span className="text-gray-500 w-8">#{s.stepOrder}</span>
            <select
              value={s.stepType}
              onChange={(e) => updateStep(idx, { stepType: e.target.value as StepType })}
              className="border border-gray-300 rounded px-2 py-1"
            >
              {STEP_TYPES.map((t) => (
                <option key={t}>{t}</option>
              ))}
            </select>
            <select
              value={s.assigneeUserId}
              onChange={(e) => updateStep(idx, { assigneeUserId: e.target.value })}
              className="flex-1 border border-gray-300 rounded px-2 py-1"
            >
              <option value="">担当者を選択</option>
              {users.map((u) => (
                <option key={u.id} value={u.id}>
                  {u.displayName}
                </option>
              ))}
            </select>
            <button
              type="button"
              onClick={() => moveStep(idx, -1)}
              disabled={idx === 0}
              className="px-2 py-1 border border-gray-300 rounded text-xs disabled:opacity-30"
            >
              ↑
            </button>
            <button
              type="button"
              onClick={() => moveStep(idx, 1)}
              disabled={idx === v.steps.length - 1}
              className="px-2 py-1 border border-gray-300 rounded text-xs disabled:opacity-30"
            >
              ↓
            </button>
            <button
              type="button"
              onClick={() => removeStep(idx)}
              disabled={v.steps.length <= 1}
              className="px-2 py-1 text-red-700 border border-red-300 rounded text-xs hover:bg-red-50 disabled:opacity-30"
            >
              削除
            </button>
          </div>
        ))}
      </div>
      <button
        type="button"
        onClick={addStep}
        className="px-3 py-1 text-sm border border-gray-300 rounded hover:bg-gray-100"
      >
        + ステップ追加
      </button>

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
