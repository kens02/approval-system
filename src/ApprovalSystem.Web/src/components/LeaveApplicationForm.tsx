"use client";

import { FormEvent, useEffect, useMemo, useState } from "react";
import { LeaveApplicationPayload } from "@/lib/api/applications";

const QUARTER_HOURS: string[] = (() => {
  const out: string[] = [];
  for (let h = 0; h < 24; h++) {
    for (const m of [0, 15, 30, 45]) {
      out.push(`${String(h).padStart(2, "0")}:${String(m).padStart(2, "0")}`);
    }
  }
  return out;
})();

const WORK_MINUTES_PER_DAY = 465;

export interface LeaveApplicationFormValue {
  takeUnit: "Hour" | "Day";
  dateFrom: string;
  dateTo: string;
  timeFrom: string;
  timeTo: string;
  reason: string;
  remarks: string;
}

const today = (): string => {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
};

export const initialLeaveValue: LeaveApplicationFormValue = {
  takeUnit: "Hour",
  dateFrom: today(),
  dateTo: today(),
  timeFrom: "09:00",
  timeTo: "10:00",
  reason: "",
  remarks: "",
};

interface Props {
  initial?: LeaveApplicationFormValue;
  busy?: boolean;
  primaryLabel?: string;
  secondaryLabel?: string | null;     // null で非表示
  onPrimary: (payload: LeaveApplicationPayload) => Promise<void>;
  onSecondary?: (payload: LeaveApplicationPayload) => Promise<void>;
  onCancel: () => void;
}

export function LeaveApplicationForm({
  initial = initialLeaveValue,
  busy = false,
  primaryLabel = "提出",
  secondaryLabel = "下書き保存",
  onPrimary,
  onSecondary,
  onCancel,
}: Props) {
  const [v, setV] = useState<LeaveApplicationFormValue>(initial);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => setV(initial), [initial]);

  const totalLabel = useMemo(() => {
    if (v.takeUnit === "Hour") {
      const minutes = parseTimeMinutes(v.timeTo) - parseTimeMinutes(v.timeFrom);
      if (minutes <= 0) return "-";
      return `${Math.floor(minutes / 60)}時間${String(minutes % 60).padStart(2, "0")}分`;
    }
    const days = daysBetween(v.dateFrom, v.dateTo);
    if (days <= 0) return "-";
    return `${days}日 (${days * WORK_MINUTES_PER_DAY}分)`;
  }, [v]);

  function localValidate(): string | null {
    if (!v.dateFrom || !v.dateTo) return "取得日を入力してください";
    if (v.dateFrom > v.dateTo) return "取得開始日は終了日以前にしてください";
    if (v.takeUnit === "Hour") {
      if (v.dateFrom !== v.dateTo) return "時間取得は同日のみ可能です";
      if (!v.timeFrom || !v.timeTo) return "取得時刻を入力してください";
      if (v.timeFrom >= v.timeTo) return "開始時刻は終了時刻より前にしてください";
    }
    return null;
  }

  function buildPayload(): LeaveApplicationPayload {
    return {
      leaveType: "AnnualPaidLeave",
      takeUnit: v.takeUnit,
      dateFrom: v.dateFrom,
      dateTo: v.dateTo,
      timeFrom: v.takeUnit === "Hour" ? `${v.timeFrom}:00` : undefined,
      timeTo: v.takeUnit === "Hour" ? `${v.timeTo}:00` : undefined,
      reason: v.reason || undefined,
      remarks: v.remarks || undefined,
    };
  }

  async function handle(action: "primary" | "secondary", e: FormEvent) {
    e.preventDefault();
    const err = localValidate();
    if (err) {
      setError(err);
      return;
    }
    setError(null);
    try {
      const payload = buildPayload();
      if (action === "primary") {
        await onPrimary(payload);
      } else if (onSecondary) {
        await onSecondary(payload);
      }
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <form className="bg-white border border-gray-200 rounded p-6 max-w-2xl">
      <h3 className="text-base font-semibold mb-4">休暇申請カード</h3>

      <Field label="休暇区分">
        <span className="text-sm">年次有給休暇</span>
      </Field>

      <Field label="取得単位">
        <div className="flex gap-4 text-sm">
          <label className="flex items-center gap-1">
            <input
              type="radio"
              checked={v.takeUnit === "Hour"}
              onChange={() => setV({ ...v, takeUnit: "Hour", dateTo: v.dateFrom })}
            />
            時間取得
          </label>
          <label className="flex items-center gap-1">
            <input
              type="radio"
              checked={v.takeUnit === "Day"}
              onChange={() => setV({ ...v, takeUnit: "Day" })}
            />
            日取得
          </label>
        </div>
      </Field>

      <Field label="取得日">
        <div className="flex items-center gap-2 text-sm">
          <input
            type="date"
            value={v.dateFrom}
            onChange={(e) =>
              setV({
                ...v,
                dateFrom: e.target.value,
                dateTo: v.takeUnit === "Hour" ? e.target.value : v.dateTo,
              })
            }
            className="border border-gray-300 rounded px-2 py-1"
          />
          <span>～</span>
          <input
            type="date"
            value={v.dateTo}
            disabled={v.takeUnit === "Hour"}
            onChange={(e) => setV({ ...v, dateTo: e.target.value })}
            className="border border-gray-300 rounded px-2 py-1 disabled:bg-gray-100"
          />
        </div>
      </Field>

      <Field label="取得時刻">
        <div className="flex items-center gap-2 text-sm">
          <select
            value={v.timeFrom}
            disabled={v.takeUnit !== "Hour"}
            onChange={(e) => setV({ ...v, timeFrom: e.target.value })}
            className="border border-gray-300 rounded px-2 py-1 disabled:bg-gray-100"
          >
            {QUARTER_HOURS.map((t) => (
              <option key={t}>{t}</option>
            ))}
          </select>
          <span>～</span>
          <select
            value={v.timeTo}
            disabled={v.takeUnit !== "Hour"}
            onChange={(e) => setV({ ...v, timeTo: e.target.value })}
            className="border border-gray-300 rounded px-2 py-1 disabled:bg-gray-100"
          >
            {QUARTER_HOURS.map((t) => (
              <option key={t}>{t}</option>
            ))}
          </select>
        </div>
      </Field>

      <Field label="取得時間">
        <span className="text-sm text-gray-700">{totalLabel}</span>
      </Field>

      <Field label="理由">
        <textarea
          value={v.reason}
          onChange={(e) => setV({ ...v, reason: e.target.value })}
          rows={2}
          className="w-full border border-gray-300 rounded px-2 py-1 text-sm"
        />
      </Field>

      <Field label="備考">
        <textarea
          value={v.remarks}
          onChange={(e) => setV({ ...v, remarks: e.target.value })}
          rows={2}
          className="w-full border border-gray-300 rounded px-2 py-1 text-sm"
        />
      </Field>

      {error && <p className="text-sm text-red-600 mb-3">{error}</p>}

      <div className="flex gap-2 mt-4">
        <button
          type="button"
          disabled={busy}
          onClick={(e) => void handle("primary", e)}
          className="px-4 py-2 text-sm bg-gray-900 text-white rounded hover:bg-gray-800 disabled:opacity-50"
        >
          {busy ? "送信中..." : primaryLabel}
        </button>
        {onSecondary && secondaryLabel !== null && (
          <button
            type="button"
            disabled={busy}
            onClick={(e) => void handle("secondary", e)}
            className="px-4 py-2 text-sm border border-gray-300 rounded hover:bg-gray-100 disabled:opacity-50"
          >
            {secondaryLabel}
          </button>
        )}
        <button
          type="button"
          disabled={busy}
          onClick={onCancel}
          className="px-4 py-2 text-sm border border-gray-300 rounded hover:bg-gray-100 ml-auto disabled:opacity-50"
        >
          キャンセル
        </button>
      </div>
    </form>
  );
}

function Field({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="grid grid-cols-3 gap-3 items-start mb-4">
      <span className="text-sm text-gray-600 pt-1">{label}</span>
      <div className="col-span-2">{children}</div>
    </div>
  );
}

function parseTimeMinutes(t: string): number {
  if (!t) return 0;
  const [h, m] = t.split(":").map((s) => parseInt(s, 10));
  return h * 60 + (m || 0);
}

function daysBetween(from: string, to: string): number {
  if (!from || !to) return 0;
  const a = new Date(from);
  const b = new Date(to);
  const diff = (b.getTime() - a.getTime()) / 86400000;
  return Math.floor(diff) + 1;
}
