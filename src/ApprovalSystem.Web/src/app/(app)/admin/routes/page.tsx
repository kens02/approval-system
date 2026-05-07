"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { RouteListItem, deleteRoute, listRoutes } from "@/lib/api/approvalRoutes";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { useToast } from "@/components/Toast";

export default function RoutesListPage() {
  const toast = useToast();
  const [items, setItems] = useState<RouteListItem[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [target, setTarget] = useState<RouteListItem | null>(null);

  async function reload() {
    setLoading(true);
    setError(null);
    try {
      setItems(await listRoutes());
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    void reload();
  }, []);

  async function handleDelete() {
    if (!target) return;
    try {
      await deleteRoute(target.id);
      toast.show(`「${target.name}」を削除しました`, "success");
      setTarget(null);
      await reload();
    } catch (e) {
      toast.show((e as Error).message, "error");
      setTarget(null);
    }
  }

  return (
    <div>
      <div className="flex items-end justify-between mb-4">
        <h3 className="text-base font-semibold">決裁ルート一覧</h3>
        <Link
          href="/admin/routes/new"
          className="px-3 py-1 text-sm bg-gray-900 text-white rounded hover:bg-gray-800"
        >
          + 新規ルート
        </Link>
      </div>

      {error && <p className="text-sm text-red-600 mb-3">{error}</p>}

      <div className="bg-white border border-gray-200 rounded overflow-hidden">
        <table className="w-full text-sm">
          <thead className="bg-gray-50 text-left text-xs text-gray-600">
            <tr>
              <th className="px-4 py-2">ルート名</th>
              <th className="px-4 py-2">申請者</th>
              <th className="px-4 py-2">ステップ数</th>
              <th className="px-4 py-2">操作</th>
            </tr>
          </thead>
          <tbody>
            {loading && (
              <tr><td colSpan={4} className="px-4 py-6 text-center text-gray-500">読み込み中...</td></tr>
            )}
            {!loading && items.length === 0 && (
              <tr><td colSpan={4} className="px-4 py-6 text-center text-gray-500">ルートがありません</td></tr>
            )}
            {!loading && items.map((r) => (
              <tr key={r.id} className="border-t border-gray-100 hover:bg-gray-50">
                <td className="px-4 py-2">
                  <Link href={`/admin/routes/${r.id}`} className="text-blue-700 hover:underline">
                    {r.name}
                  </Link>
                </td>
                <td className="px-4 py-2">{r.applicantDisplayName}</td>
                <td className="px-4 py-2">{r.stepCount}</td>
                <td className="px-4 py-2">
                  <button
                    onClick={() => setTarget(r)}
                    className="text-red-700 text-xs hover:underline"
                  >
                    削除
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <ConfirmDialog
        open={target !== null}
        title="ルート削除"
        message={`「${target?.name ?? ""}」を削除します。よろしいですか？`}
        confirmLabel="削除"
        destructive
        onCancel={() => setTarget(null)}
        onConfirm={handleDelete}
      />
    </div>
  );
}
