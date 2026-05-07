"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { listApplications } from "@/lib/api/applications";
import { downloadListPdf } from "@/lib/api/print";
import { ApplicationListItem, ApplicationStatus } from "@/lib/api/types";
import { useToast } from "@/components/Toast";

const statusOptions: { value: ApplicationStatus | "all"; label: string }[] = [
  { value: "all", label: "すべて" },
  { value: "Draft", label: "下書き" },
  { value: "InProgress", label: "承認中" },
  { value: "Decided", label: "決裁済み" },
  { value: "Closed", label: "クローズ" },
  { value: "Rejected", label: "差し戻し" },
  { value: "Cancelled", label: "取消" },
];

const PAGE_SIZE = 20;

export default function ApplicationsListPage() {
  const toast = useToast();
  const [statusFilter, setStatusFilter] = useState<ApplicationStatus | "all">("all");
  const [page, setPage] = useState(1);
  const [items, setItems] = useState<ApplicationListItem[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [printing, setPrinting] = useState(false);

  async function handlePrintList() {
    setPrinting(true);
    try {
      await downloadListPdf({
        period: "fiscal",
        status: statusFilter === "all" ? undefined : statusFilter,
      });
    } catch (e) {
      toast.show((e as Error).message, "error");
    } finally {
      setPrinting(false);
    }
  }

  useEffect(() => {
    let cancelled = false;
    async function load() {
      setLoading(true);
      setError(null);
      try {
        const res = await listApplications({
          status: statusFilter === "all" ? undefined : statusFilter,
          page,
          pageSize: PAGE_SIZE,
        });
        if (!cancelled) {
          setItems(res.data);
          setTotalCount(res.pagination.totalCount);
        }
      } catch (e) {
        if (!cancelled) setError((e as Error).message);
      } finally {
        if (!cancelled) setLoading(false);
      }
    }
    load();
    return () => {
      cancelled = true;
    };
  }, [statusFilter, page]);

  const totalPages = Math.max(1, Math.ceil(totalCount / PAGE_SIZE));

  return (
    <div className="px-6">
      <div className="flex items-end justify-between mb-4">
        <h2 className="text-xl font-semibold">申請一覧</h2>
        <div className="flex items-center gap-3 text-sm">
          <Link
            href="/applications/new"
            className="px-3 py-1 bg-gray-900 text-white rounded hover:bg-gray-800"
          >
            + 新規申請
          </Link>
          <button
            onClick={() => void handlePrintList()}
            disabled={printing}
            className="px-3 py-1 border border-gray-300 rounded hover:bg-gray-100 disabled:opacity-50"
          >
            {printing ? "出力中..." : "印刷 (PDF)"}
          </button>
          <label className="text-gray-700">ステータス:</label>
          <select
            value={statusFilter}
            onChange={(e) => {
              setStatusFilter(e.target.value as ApplicationStatus | "all");
              setPage(1);
            }}
            className="border border-gray-300 rounded px-2 py-1"
          >
            {statusOptions.map((o) => (
              <option key={o.value} value={o.value}>
                {o.label}
              </option>
            ))}
          </select>
        </div>
      </div>

      {error && <p className="text-sm text-red-600 mb-4">読み込みエラー: {error}</p>}

      <div className="bg-white border border-gray-200 rounded overflow-hidden">
        <table className="w-full text-sm">
          <thead className="bg-gray-50 text-left text-xs text-gray-600">
            <tr>
              <th className="px-4 py-2">申請番号</th>
              <th className="px-4 py-2">申請者</th>
              <th className="px-4 py-2">ステータス</th>
              <th className="px-4 py-2">取得日</th>
              <th className="px-4 py-2">提出日時</th>
            </tr>
          </thead>
          <tbody>
            {loading && (
              <tr>
                <td colSpan={5} className="px-4 py-6 text-center text-gray-500">
                  読み込み中...
                </td>
              </tr>
            )}
            {!loading && items.length === 0 && (
              <tr>
                <td colSpan={5} className="px-4 py-6 text-center text-gray-500">
                  該当する申請はありません
                </td>
              </tr>
            )}
            {!loading &&
              items.map((it) => (
                <tr key={it.id} className="border-t border-gray-100 hover:bg-gray-50">
                  <td className="px-4 py-2">
                    <Link href={`/applications/${it.id}`} className="text-blue-700 hover:underline">
                      {it.applicationNumber || "(未採番)"}
                    </Link>
                  </td>
                  <td className="px-4 py-2">{it.applicantDisplayName}</td>
                  <td className="px-4 py-2">{it.status}</td>
                  <td className="px-4 py-2">
                    {it.leave ? `${it.leave.dateFrom} ～ ${it.leave.dateTo}` : "-"}
                  </td>
                  <td className="px-4 py-2 text-gray-600">
                    {it.submittedAt ? new Date(it.submittedAt).toLocaleString("ja-JP") : "-"}
                  </td>
                </tr>
              ))}
          </tbody>
        </table>
      </div>

      <div className="mt-4 flex items-center justify-between text-sm">
        <span className="text-gray-600">
          {totalCount} 件中 {(page - 1) * PAGE_SIZE + 1} -{" "}
          {Math.min(page * PAGE_SIZE, totalCount)} を表示
        </span>
        <div className="flex gap-2">
          <button
            onClick={() => setPage((p) => Math.max(1, p - 1))}
            disabled={page <= 1}
            className="px-3 py-1 border border-gray-300 rounded disabled:opacity-50"
          >
            前へ
          </button>
          <span className="px-2 py-1">
            {page} / {totalPages}
          </span>
          <button
            onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
            disabled={page >= totalPages}
            className="px-3 py-1 border border-gray-300 rounded disabled:opacity-50"
          >
            次へ
          </button>
        </div>
      </div>
    </div>
  );
}
