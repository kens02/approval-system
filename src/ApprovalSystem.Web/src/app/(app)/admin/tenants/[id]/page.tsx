"use client";

import { FormEvent, useEffect, useState } from "react";
import { useParams, useRouter } from "next/navigation";
import {
  TenantDetail,
  TenantStats,
  getTenant,
  getTenantStats,
  updateTenant,
} from "@/lib/api/tenants";
import { SystemAdminGuard } from "@/components/SystemAdminGuard";
import { useToast } from "@/components/Toast";

export default function EditTenantPage() {
  return (
    <SystemAdminGuard>
      <Inner />
    </SystemAdminGuard>
  );
}

function Inner() {
  const params = useParams<{ id: string }>();
  const router = useRouter();
  const toast = useToast();

  const [detail, setDetail] = useState<TenantDetail | null>(null);
  const [stats, setStats] = useState<TenantStats | null>(null);
  const [name, setName] = useState("");
  const [isActive, setIsActive] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    async function load() {
      try {
        const [d, s] = await Promise.all([
          getTenant(params.id),
          getTenantStats(params.id),
        ]);
        if (cancelled) return;
        setDetail(d);
        setName(d.name);
        setIsActive(d.isActive);
        setStats(s);
      } catch (e) {
        if (!cancelled) setError((e as Error).message);
      }
    }
    void load();
    return () => {
      cancelled = true;
    };
  }, [params.id]);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    try {
      await updateTenant(params.id, { name, isActive });
      toast.show("テナントを更新しました", "success");
      router.push("/admin/tenants");
    } catch (e) {
      toast.show((e as Error).message, "error");
    } finally {
      setBusy(false);
    }
  }

  if (error) {
    return (
      <div>
        <p className="text-sm text-red-600">{error}</p>
        <button
          onClick={() => router.push("/admin/tenants")}
          className="text-sm text-blue-700 hover:underline"
        >
          ← 一覧に戻る
        </button>
      </div>
    );
  }
  if (!detail) {
    return <p className="text-sm text-gray-500">読み込み中...</p>;
  }

  return (
    <div>
      <h3 className="text-base font-semibold mb-4">テナント編集</h3>
      <p className="text-xs text-gray-600 mb-4">
        コード: <code className="font-mono">{detail.code}</code>（変更不可）
      </p>

      <form onSubmit={handleSubmit} className="bg-white border border-gray-200 rounded p-6 max-w-2xl mb-6">
        <div className="text-sm space-y-3">
          <div>
            <label className="block text-xs text-gray-500 mb-1">名称</label>
            <input
              type="text"
              value={name}
              onChange={(e) => setName(e.target.value)}
              className="w-full border border-gray-300 rounded px-2 py-1"
            />
          </div>
          <label className="flex items-center gap-2">
            <input
              type="checkbox"
              checked={isActive}
              onChange={() => setIsActive(!isActive)}
            />
            有効
          </label>
        </div>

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
            onClick={() => router.push("/admin/tenants")}
            className="px-4 py-2 text-sm border border-gray-300 rounded hover:bg-gray-100 disabled:opacity-50"
          >
            キャンセル
          </button>
        </div>
      </form>

      {stats && (
        <section className="bg-white border border-gray-200 rounded p-6 max-w-2xl">
          <h4 className="text-sm font-semibold mb-3">利用統計</h4>
          <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 text-sm">
            <Stat label="ユーザー数" value={stats.userCount} />
            <Stat label="申請 合計" value={stats.applicationCount.total} />
            <Stat label="承認中" value={stats.applicationCount.inProgress} />
            <Stat label="決裁済み" value={stats.applicationCount.decided} />
            <Stat label="クローズ" value={stats.applicationCount.closed} />
            <Stat label="差戻" value={stats.applicationCount.rejected} />
            <Stat label="取消" value={stats.applicationCount.cancelled} />
            <Stat label="下書き" value={stats.applicationCount.draft} />
          </div>
          <p className="text-xs text-gray-600 mt-3">
            最終アクティビティ: {stats.lastActivityAt
              ? new Date(stats.lastActivityAt).toLocaleString("ja-JP")
              : "-"}
          </p>
        </section>
      )}
    </div>
  );
}

function Stat({ label, value }: { label: string; value: number }) {
  return (
    <div className="border border-gray-200 rounded px-3 py-2">
      <div className="text-xs text-gray-500">{label}</div>
      <div className="text-lg font-semibold">{value}</div>
    </div>
  );
}
