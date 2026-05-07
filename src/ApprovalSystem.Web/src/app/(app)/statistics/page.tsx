"use client";

import { useCallback, useEffect, useState } from "react";
import {
  LeaveStatistics,
  StatisticsPeriodKind,
  getLeaveStatistics,
} from "@/lib/api/statistics";
import { useAuth } from "@/lib/auth/AuthContext";

export default function StatisticsPage() {
  const { user } = useAuth();
  const isManager =
    !!user && (user.roles.includes("TimeManager") || user.isSystemAdmin);

  const [period, setPeriod] = useState<StatisticsPeriodKind>("fiscal");
  const [year, setYear] = useState<number>(new Date().getFullYear());
  const [department, setDepartment] = useState<string>("");
  const [stats, setStats] = useState<LeaveStatistics | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const res = await getLeaveStatistics({
        period,
        year,
        department: department.trim() || undefined,
      });
      setStats(res);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setLoading(false);
    }
  }, [period, year, department]);

  useEffect(() => {
    void load();
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [period, year]);

  const maxMonthValue = stats
    ? Math.max(1, ...stats.byMonth.map((m) => m.totalDays))
    : 1;

  return (
    <div className="px-6">
      <h2 className="text-xl font-semibold mb-4">統計</h2>

      <div className="bg-white border border-gray-200 rounded p-4 mb-4">
        <div className="flex flex-wrap items-end gap-3 text-sm">
          <div>
            <label className="block text-xs text-gray-500 mb-1">期間</label>
            <select
              value={period}
              onChange={(e) => setPeriod(e.target.value as StatisticsPeriodKind)}
              className="border border-gray-300 rounded px-2 py-1"
            >
              <option value="fiscal">会計年度</option>
              <option value="calendar">暦年</option>
            </select>
          </div>
          <div>
            <label className="block text-xs text-gray-500 mb-1">年</label>
            <input
              type="number"
              min={2000}
              max={2100}
              value={year}
              onChange={(e) => setYear(Number(e.target.value))}
              className="border border-gray-300 rounded px-2 py-1 w-24"
            />
          </div>
          {isManager && (
            <div>
              <label className="block text-xs text-gray-500 mb-1">部署</label>
              <input
                type="text"
                value={department}
                onChange={(e) => setDepartment(e.target.value)}
                placeholder="（全部署）"
                className="border border-gray-300 rounded px-2 py-1 w-40"
              />
            </div>
          )}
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

      {stats && (
        <>
          <p className="text-sm text-gray-600 mb-4">
            期間: {stats.period.from} 〜 {stats.period.to}
          </p>

          {/* サマリカード */}
          <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 mb-6">
            <Card label="使用日数 合計"
                  value={`${stats.byUser.reduce((s, u) => s + u.usedDays, 0).toFixed(2)} 日`} />
            <Card label="残日数 合計（在籍中）"
                  value={`${stats.byUser.reduce((s, u) => s + u.remainingDays, 0).toFixed(2)} 日`} />
            <Card label="承認待ち" value={`${stats.pendingApprovalCount} 件`} />
            <Card label="クローズ待ち" value={`${stats.pendingCloseCount} 件`} />
          </div>

          {/* 月別 */}
          <Section title="月別 使用日数">
            {stats.byMonth.length === 0 ? (
              <p className="text-sm text-gray-500">該当期間にデータがありません</p>
            ) : (
              <div className="space-y-1">
                {stats.byMonth.map((m) => (
                  <div key={m.month} className="flex items-center gap-2 text-sm">
                    <span className="w-20 text-gray-700 text-xs font-mono">{m.month}</span>
                    <div className="flex-1 bg-gray-100 rounded h-4 overflow-hidden">
                      <div
                        className="bg-gray-700 h-full"
                        style={{ width: `${(m.totalDays / maxMonthValue) * 100}%` }}
                      />
                    </div>
                    <span className="w-20 text-right text-xs">{m.totalDays} 日</span>
                  </div>
                ))}
              </div>
            )}
          </Section>

          {/* ユーザー別 */}
          {isManager && (
            <Section title="ユーザー別">
              <table className="w-full text-sm">
                <thead className="text-xs text-gray-600 text-left">
                  <tr>
                    <th className="px-2 py-1">表示名</th>
                    <th className="px-2 py-1 text-right">使用</th>
                    <th className="px-2 py-1 text-right">残</th>
                  </tr>
                </thead>
                <tbody>
                  {stats.byUser.map((u) => (
                    <tr key={u.userId} className="border-t border-gray-100">
                      <td className="px-2 py-1">{u.displayName}</td>
                      <td className="px-2 py-1 text-right">{u.usedDays} 日</td>
                      <td className="px-2 py-1 text-right">{u.remainingDays} 日</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </Section>
          )}

          {/* 種別別 */}
          <Section title="種別別">
            {stats.byLeaveType.length === 0 ? (
              <p className="text-sm text-gray-500">該当期間にデータがありません</p>
            ) : (
              <ul className="text-sm space-y-1">
                {stats.byLeaveType.map((t) => (
                  <li key={t.leaveType}>
                    {t.leaveType}: <span className="font-semibold">{t.totalDays} 日</span>
                  </li>
                ))}
              </ul>
            )}
          </Section>
        </>
      )}
    </div>
  );
}

function Card({ label, value }: { label: string; value: string }) {
  return (
    <div className="bg-white border border-gray-200 rounded p-4">
      <div className="text-xs text-gray-500">{label}</div>
      <div className="text-2xl font-semibold mt-1">{value}</div>
    </div>
  );
}

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="mb-6">
      <h3 className="text-sm font-semibold text-gray-700 mb-2">{title}</h3>
      <div className="bg-white border border-gray-200 rounded p-4">{children}</div>
    </section>
  );
}
