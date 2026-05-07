"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { listApplications } from "@/lib/api/applications";
import { getLeaveBalance, LeaveBalanceSummary } from "@/lib/api/leaveBalance";
import { ApplicationStatus } from "@/lib/api/types";
import { useAuth } from "@/lib/auth/AuthContext";

const statuses: ApplicationStatus[] = ["Draft", "InProgress", "Decided", "Closed"];

export default function DashboardPage() {
  const { user } = useAuth();
  const [counts, setCounts] = useState<Record<ApplicationStatus, number> | null>(null);
  const [balance, setBalance] = useState<LeaveBalanceSummary | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!user) return;
    let cancelled = false;
    async function load() {
      try {
        const entries = await Promise.all(
          statuses.map(async (s) => {
            const res = await listApplications({ status: s, page: 1, pageSize: 1 });
            return [s, res.pagination.totalCount] as const;
          }),
        );
        if (!cancelled) {
          setCounts(Object.fromEntries(entries) as Record<ApplicationStatus, number>);
        }
        try {
          const b = await getLeaveBalance(user!.id);
          if (!cancelled) setBalance(b);
        } catch {
          // 残日数取得失敗（権限/設定未完）は致命的でないため無視
        }
      } catch (e) {
        if (!cancelled) setError((e as Error).message);
      }
    }
    load();
    return () => {
      cancelled = true;
    };
  }, [user]);

  return (
    <div className="px-6">
      <h2 className="text-xl font-semibold mb-2">ダッシュボード</h2>
      <p className="text-sm text-gray-700 mb-6">
        {user?.displayName} さん、こんにちは。ロール: {user?.roles.join(", ") || "なし"}
      </p>
      {error && <p className="text-sm text-red-600 mb-4">読み込みエラー: {error}</p>}

      {balance && (
        <section className="mb-6">
          <h3 className="text-sm font-semibold text-gray-700 mb-2">自分の残日数</h3>
          <div className="bg-white border border-gray-900 rounded p-4 inline-flex items-end gap-6">
            <div>
              <div className="text-xs text-gray-500">残日数</div>
              <div className="text-3xl font-bold">{balance.remainingDays} 日</div>
            </div>
            <div className="text-xs text-gray-600">
              <div>FY {balance.fiscalYear}</div>
              <div>繰越 {balance.carriedOverDays} / 付与 {balance.grantedDaysYTD} / 使用 {balance.usedDaysYTD}</div>
              <Link href="/balance" className="text-blue-700 hover:underline">
                詳細 →
              </Link>
            </div>
          </div>
        </section>
      )}

      <h3 className="text-sm font-semibold text-gray-700 mb-2">申請ステータス</h3>
      <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
        {statuses.map((s) => (
          <div key={s} className="bg-white border border-gray-200 rounded p-4">
            <div className="text-xs text-gray-500">{s}</div>
            <div className="text-2xl font-semibold mt-1">
              {counts ? counts[s] : "-"}
            </div>
          </div>
        ))}
      </div>
      <div className="mt-6 flex gap-3">
        <Link
          href="/applications/new"
          className="px-4 py-2 text-sm bg-gray-900 text-white rounded hover:bg-gray-800"
        >
          + 新規申請
        </Link>
        <Link
          href="/applications"
          className="px-4 py-2 text-sm border border-gray-300 rounded hover:bg-gray-100"
        >
          申請一覧を開く
        </Link>
      </div>
    </div>
  );
}
