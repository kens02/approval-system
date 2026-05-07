"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { UserListItem, deactivateUser, listUsers } from "@/lib/api/users";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { useToast } from "@/components/Toast";

const PAGE_SIZE = 20;

export default function UsersListPage() {
  const toast = useToast();
  const [search, setSearch] = useState("");
  const [activeFilter, setActiveFilter] = useState<"all" | "active" | "inactive">("all");
  const [page, setPage] = useState(1);
  const [items, setItems] = useState<UserListItem[]>([]);
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [target, setTarget] = useState<UserListItem | null>(null);

  async function reload() {
    setLoading(true);
    setError(null);
    try {
      const res = await listUsers({
        q: search.trim() || undefined,
        isActive: activeFilter === "all" ? undefined : activeFilter === "active",
        page,
        pageSize: PAGE_SIZE,
      });
      setItems(res.data);
      setTotal(res.pagination.totalCount);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    void reload();
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [page, activeFilter]);

  async function handleDeactivate() {
    if (!target) return;
    try {
      await deactivateUser(target.id);
      toast.show(`${target.displayName} を無効化しました`, "success");
      setTarget(null);
      await reload();
    } catch (e) {
      toast.show((e as Error).message, "error");
      setTarget(null);
    }
  }

  const totalPages = Math.max(1, Math.ceil(total / PAGE_SIZE));

  return (
    <div>
      <div className="flex items-end justify-between mb-4">
        <h3 className="text-base font-semibold">ユーザー一覧</h3>
        <Link
          href="/admin/users/new"
          className="px-3 py-1 text-sm bg-gray-900 text-white rounded hover:bg-gray-800"
        >
          + 新規ユーザー
        </Link>
      </div>

      <div className="flex flex-wrap gap-3 items-end mb-4 text-sm">
        <div>
          <label className="block text-xs text-gray-500 mb-1">検索（名前・メール）</label>
          <input
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === "Enter") {
                setPage(1);
                void reload();
              }
            }}
            className="border border-gray-300 rounded px-2 py-1 w-64"
          />
        </div>
        <div>
          <label className="block text-xs text-gray-500 mb-1">状態</label>
          <select
            value={activeFilter}
            onChange={(e) => {
              setActiveFilter(e.target.value as typeof activeFilter);
              setPage(1);
            }}
            className="border border-gray-300 rounded px-2 py-1"
          >
            <option value="all">すべて</option>
            <option value="active">有効</option>
            <option value="inactive">無効</option>
          </select>
        </div>
        <button
          onClick={() => {
            setPage(1);
            void reload();
          }}
          className="px-3 py-1 border border-gray-300 rounded hover:bg-gray-100"
        >
          検索
        </button>
      </div>

      {error && <p className="text-sm text-red-600 mb-3">{error}</p>}

      <div className="bg-white border border-gray-200 rounded overflow-hidden">
        <table className="w-full text-sm">
          <thead className="bg-gray-50 text-left text-xs text-gray-600">
            <tr>
              <th className="px-4 py-2">表示名</th>
              <th className="px-4 py-2">メール</th>
              <th className="px-4 py-2">所属</th>
              <th className="px-4 py-2">ロール</th>
              <th className="px-4 py-2">状態</th>
              <th className="px-4 py-2">操作</th>
            </tr>
          </thead>
          <tbody>
            {loading && (
              <tr><td colSpan={6} className="px-4 py-6 text-center text-gray-500">読み込み中...</td></tr>
            )}
            {!loading && items.length === 0 && (
              <tr><td colSpan={6} className="px-4 py-6 text-center text-gray-500">ユーザーがいません</td></tr>
            )}
            {!loading && items.map((u) => (
              <tr key={u.id} className="border-t border-gray-100 hover:bg-gray-50">
                <td className="px-4 py-2">
                  <Link href={`/admin/users/${u.id}`} className="text-blue-700 hover:underline">
                    {u.displayName}
                  </Link>
                </td>
                <td className="px-4 py-2">{u.email}</td>
                <td className="px-4 py-2">{u.department ?? "-"}</td>
                <td className="px-4 py-2 text-xs">{u.roles.join(", ")}</td>
                <td className="px-4 py-2">
                  {u.isActive ? (
                    <span className="text-green-700 text-xs">有効</span>
                  ) : (
                    <span className="text-gray-400 text-xs">無効</span>
                  )}
                </td>
                <td className="px-4 py-2">
                  {u.isActive && (
                    <button
                      onClick={() => setTarget(u)}
                      className="text-red-700 text-xs hover:underline"
                    >
                      無効化
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="mt-4 flex items-center justify-between text-sm">
        <span className="text-gray-600">
          {total} 件中 {(page - 1) * PAGE_SIZE + 1} - {Math.min(page * PAGE_SIZE, total)} を表示
        </span>
        <div className="flex gap-2">
          <button
            onClick={() => setPage((p) => Math.max(1, p - 1))}
            disabled={page <= 1}
            className="px-3 py-1 border border-gray-300 rounded disabled:opacity-50"
          >
            前へ
          </button>
          <span className="px-2 py-1">{page} / {totalPages}</span>
          <button
            onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
            disabled={page >= totalPages}
            className="px-3 py-1 border border-gray-300 rounded disabled:opacity-50"
          >
            次へ
          </button>
        </div>
      </div>

      <ConfirmDialog
        open={target !== null}
        title="ユーザーを無効化"
        message={`${target?.displayName ?? ""} を無効化します。よろしいですか？`}
        confirmLabel="無効化"
        destructive
        onCancel={() => setTarget(null)}
        onConfirm={handleDeactivate}
      />
    </div>
  );
}
