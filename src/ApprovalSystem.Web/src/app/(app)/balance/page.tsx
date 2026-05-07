"use client";

import { FormEvent, useCallback, useEffect, useState } from "react";
import {
  LeaveBalanceSummary,
  getLeaveBalance,
  updateLeaveBalance,
} from "@/lib/api/leaveBalance";
import { useAuth } from "@/lib/auth/AuthContext";
import { useToast } from "@/components/Toast";

const todayStr = (): string => {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
};

export default function BalancePage() {
  const { user } = useAuth();
  const toast = useToast();

  const isManager =
    !!user && (user.roles.includes("TimeManager") || user.isSystemAdmin);

  const [targetUserId, setTargetUserId] = useState<string>(user?.id ?? "");
  const [asOf, setAsOf] = useState<string>(todayStr());
  const [summary, setSummary] = useState<LeaveBalanceSummary | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // 編集フォーム
  const [editYear, setEditYear] = useState<number>(new Date().getFullYear());
  const [editMonth, setEditMonth] = useState<number>(4);
  const [editCarryOver, setEditCarryOver] = useState<number>(0);
  const [editGranted, setEditGranted] = useState<number>(0);
  const [editing, setEditing] = useState(false);

  const load = useCallback(async () => {
    if (!targetUserId) return;
    setLoading(true);
    setError(null);
    try {
      const res = await getLeaveBalance(targetUserId, asOf);
      setSummary(res);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setLoading(false);
    }
  }, [targetUserId, asOf]);

  useEffect(() => {
    setTargetUserId(user?.id ?? "");
  }, [user?.id]);

  useEffect(() => {
    void load();
  }, [load]);

  async function handleUpdate(e: FormEvent) {
    e.preventDefault();
    if (!targetUserId) return;
    setEditing(true);
    try {
      await updateLeaveBalance(targetUserId, {
        balanceYear: editYear,
        balanceMonth: editMonth,
        carryOverDays: Number(editCarryOver),
        grantedDays: Number(editGranted),
      });
      toast.show("残日数を更新しました", "success");
      await load();
    } catch (err) {
      toast.show((err as Error).message, "error");
    } finally {
      setEditing(false);
    }
  }

  return (
    <div className="px-6">
      <h2 className="text-xl font-semibold mb-4">残日数</h2>

      <div className="bg-white border border-gray-200 rounded p-4 mb-4">
        <div className="flex flex-wrap items-end gap-3 text-sm">
          {isManager && (
            <div>
              <label className="block text-xs text-gray-500 mb-1">対象ユーザーID</label>
              <input
                type="text"
                value={targetUserId}
                onChange={(e) => setTargetUserId(e.target.value)}
                className="border border-gray-300 rounded px-2 py-1 w-80 font-mono"
              />
            </div>
          )}
          <div>
            <label className="block text-xs text-gray-500 mb-1">基準日</label>
            <input
              type="date"
              value={asOf}
              onChange={(e) => setAsOf(e.target.value)}
              className="border border-gray-300 rounded px-2 py-1"
            />
          </div>
          <button
            onClick={() => void load()}
            disabled={loading}
            className="px-3 py-1 border border-gray-300 rounded hover:bg-gray-100 disabled:opacity-50"
          >
            {loading ? "読み込み中..." : "再読込"}
          </button>
        </div>
      </div>

      {error && <p className="text-sm text-red-600 mb-4">{error}</p>}

      {summary && (
        <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 mb-6">
          <Card label="会計年度" value={`FY ${summary.fiscalYear}`} />
          <Card label="繰越" value={`${summary.carriedOverDays} 日`} />
          <Card label="付与 (YTD)" value={`${summary.grantedDaysYTD} 日`} />
          <Card label="使用 (YTD)" value={`${summary.usedDaysYTD} 日`} />
          <Card label="残日数" value={`${summary.remainingDays} 日`} highlight />
          <Card label="残分数" value={`${summary.remainingMinutes} 分`} />
        </div>
      )}

      {isManager && (
        <section className="bg-white border border-gray-200 rounded p-4">
          <h3 className="text-sm font-semibold mb-3">月次バランス登録（時間管理者）</h3>
          <form onSubmit={handleUpdate} className="grid grid-cols-2 sm:grid-cols-4 gap-3 text-sm">
            <FormField label="年">
              <input
                type="number"
                value={editYear}
                onChange={(e) => setEditYear(Number(e.target.value))}
                className="w-full border border-gray-300 rounded px-2 py-1"
                min={2000}
                max={2100}
              />
            </FormField>
            <FormField label="月">
              <input
                type="number"
                value={editMonth}
                onChange={(e) => setEditMonth(Number(e.target.value))}
                className="w-full border border-gray-300 rounded px-2 py-1"
                min={1}
                max={12}
              />
            </FormField>
            <FormField label="繰越（日）">
              <input
                type="number"
                step={0.01}
                value={editCarryOver}
                onChange={(e) => setEditCarryOver(Number(e.target.value))}
                className="w-full border border-gray-300 rounded px-2 py-1"
                min={0}
              />
            </FormField>
            <FormField label="付与（日）">
              <input
                type="number"
                step={0.01}
                value={editGranted}
                onChange={(e) => setEditGranted(Number(e.target.value))}
                className="w-full border border-gray-300 rounded px-2 py-1"
                min={0}
              />
            </FormField>
            <div className="col-span-2 sm:col-span-4">
              <button
                type="submit"
                disabled={editing}
                className="px-4 py-2 bg-gray-900 text-white rounded hover:bg-gray-800 disabled:opacity-50"
              >
                {editing ? "保存中..." : "保存"}
              </button>
            </div>
          </form>
        </section>
      )}
    </div>
  );
}

function Card({ label, value, highlight = false }: { label: string; value: string; highlight?: boolean }) {
  return (
    <div
      className={`border rounded p-4 ${
        highlight ? "border-gray-900 bg-gray-50" : "border-gray-200 bg-white"
      }`}
    >
      <div className="text-xs text-gray-500">{label}</div>
      <div className={`mt-1 ${highlight ? "text-2xl font-bold" : "text-xl"}`}>{value}</div>
    </div>
  );
}

function FormField({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <label className="block">
      <span className="block text-xs text-gray-500 mb-1">{label}</span>
      {children}
    </label>
  );
}
