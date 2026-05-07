"use client";

import { FormEvent, useEffect, useState } from "react";
import {
  SystemSettings,
  getSystemSettings,
  updateSystemSettings,
} from "@/lib/api/systemSettings";
import { useToast } from "@/components/Toast";

export default function SystemSettingsPage() {
  const toast = useToast();
  const [v, setV] = useState<SystemSettings | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let cancelled = false;
    async function load() {
      try {
        const s = await getSystemSettings();
        if (!cancelled) setV(s);
      } catch (e) {
        if (!cancelled) setError((e as Error).message);
      }
    }
    void load();
    return () => {
      cancelled = true;
    };
  }, []);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (!v) return;
    setBusy(true);
    try {
      await updateSystemSettings(v);
      toast.show("システム設定を更新しました", "success");
    } catch (err) {
      toast.show((err as Error).message, "error");
    } finally {
      setBusy(false);
    }
  }

  if (error) return <p className="text-sm text-red-600">{error}</p>;
  if (!v) return <p className="text-sm text-gray-500">読み込み中...</p>;

  return (
    <div>
      <h3 className="text-base font-semibold mb-4">システム設定</h3>
      <form
        onSubmit={handleSubmit}
        className="bg-white border border-gray-200 rounded p-6 max-w-2xl"
      >
        <div className="grid grid-cols-2 gap-4 text-sm">
          <Field label="月次付与日数 (日)">
            <input
              type="number"
              step={0.01}
              min={0}
              value={v.monthlyGrantDays}
              onChange={(e) => setV({ ...v, monthlyGrantDays: Number(e.target.value) })}
              className="w-full border border-gray-300 rounded px-2 py-1"
            />
          </Field>
          <Field label="繰越上限 (日)">
            <input
              type="number"
              step={0.01}
              min={0}
              value={v.maxCarryoverDays}
              onChange={(e) => setV({ ...v, maxCarryoverDays: Number(e.target.value) })}
              className="w-full border border-gray-300 rounded px-2 py-1"
            />
          </Field>
          <Field label="1日労働時間 (分)">
            <input
              type="number"
              min={1}
              max={1440}
              value={v.workMinutesPerDay}
              onChange={(e) => setV({ ...v, workMinutesPerDay: Number(e.target.value) })}
              className="w-full border border-gray-300 rounded px-2 py-1"
            />
          </Field>
          <Field label="会計年度開始月">
            <input
              type="number"
              min={1}
              max={12}
              value={v.fiscalYearStartMonth}
              onChange={(e) => setV({ ...v, fiscalYearStartMonth: Number(e.target.value) })}
              className="w-full border border-gray-300 rounded px-2 py-1"
            />
          </Field>
        </div>

        <div className="mt-6">
          <button
            type="submit"
            disabled={busy}
            className="px-4 py-2 text-sm bg-gray-900 text-white rounded hover:bg-gray-800 disabled:opacity-50"
          >
            {busy ? "保存中..." : "保存"}
          </button>
        </div>
      </form>
    </div>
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
