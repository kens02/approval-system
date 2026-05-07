"use client";

import { useEffect, useState } from "react";
import {
  EmailLogListItem,
  EmailSendStatus,
  listEmailLogs,
  resendEmailLog,
} from "@/lib/api/emailLogs";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { useToast } from "@/components/Toast";

const PAGE_SIZE = 50;

export default function EmailLogsListPage() {
  const toast = useToast();
  const [statusFilter, setStatusFilter] = useState<"all" | EmailSendStatus>("all");
  const [dateFrom, setDateFrom] = useState("");
  const [dateTo, setDateTo] = useState("");
  const [page, setPage] = useState(1);
  const [items, setItems] = useState<EmailLogListItem[]>([]);
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [target, setTarget] = useState<EmailLogListItem | null>(null);
  const [resending, setResending] = useState(false);
  const [expanded, setExpanded] = useState<string | null>(null);

  async function reload() {
    setLoading(true);
    setError(null);
    try {
      const res = await listEmailLogs({
        status: statusFilter === "all" ? undefined : statusFilter,
        dateFrom: dateFrom || undefined,
        dateTo: dateTo || undefined,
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
  }, [page, statusFilter]);

  async function handleResend() {
    if (!target) return;
    setResending(true);
    try {
      await resendEmailLog(target.id);
      toast.show("再送をキューに登録しました", "success");
      setTarget(null);
      // 少し待ってから再読込
      setTimeout(() => void reload(), 500);
    } catch (e) {
      toast.show((e as Error).message, "error");
      setTarget(null);
    } finally {
      setResending(false);
    }
  }

  const totalPages = Math.max(1, Math.ceil(total / PAGE_SIZE));

  return (
    <div>
      <h3 className="text-base font-semibold mb-4">メール送信ログ</h3>

      <div className="flex flex-wrap gap-3 items-end mb-4 text-sm">
        <div>
          <label className="block text-xs text-gray-500 mb-1">ステータス</label>
          <select
            value={statusFilter}
            onChange={(e) => {
              setStatusFilter(e.target.value as typeof statusFilter);
              setPage(1);
            }}
            className="border border-gray-300 rounded px-2 py-1"
          >
            <option value="all">すべて</option>
            <option value="Success">Success</option>
            <option value="Failed">Failed</option>
          </select>
        </div>
        <div>
          <label className="block text-xs text-gray-500 mb-1">送信日 from</label>
          <input
            type="date"
            value={dateFrom}
            onChange={(e) => setDateFrom(e.target.value)}
            className="border border-gray-300 rounded px-2 py-1"
          />
        </div>
        <div>
          <label className="block text-xs text-gray-500 mb-1">送信日 to</label>
          <input
            type="date"
            value={dateTo}
            onChange={(e) => setDateTo(e.target.value)}
            className="border border-gray-300 rounded px-2 py-1"
          />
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
              <th className="px-4 py-2">送信日時</th>
              <th className="px-4 py-2">申請番号</th>
              <th className="px-4 py-2">イベント</th>
              <th className="px-4 py-2">宛先</th>
              <th className="px-4 py-2">件名</th>
              <th className="px-4 py-2">状態</th>
              <th className="px-4 py-2">操作</th>
            </tr>
          </thead>
          <tbody>
            {loading && (
              <tr><td colSpan={7} className="px-4 py-6 text-center text-gray-500">読み込み中...</td></tr>
            )}
            {!loading && items.length === 0 && (
              <tr><td colSpan={7} className="px-4 py-6 text-center text-gray-500">ログがありません</td></tr>
            )}
            {!loading && items.map((l) => (
              <>
                <tr key={l.id} className="border-t border-gray-100 hover:bg-gray-50">
                  <td className="px-4 py-2 text-xs">
                    {new Date(l.sentAt).toLocaleString("ja-JP")}
                  </td>
                  <td className="px-4 py-2 text-xs">
                    {l.applicationNumber ? (
                      <a
                        href={`/applications/${l.applicationId}`}
                        className="text-blue-700 hover:underline"
                      >
                        {l.applicationNumber}
                      </a>
                    ) : "-"}
                  </td>
                  <td className="px-4 py-2 text-xs">{l.eventType}</td>
                  <td className="px-4 py-2 text-xs">{l.toEmail}</td>
                  <td className="px-4 py-2 text-xs">
                    <button
                      onClick={() => setExpanded(expanded === l.id ? null : l.id)}
                      className="text-left hover:underline"
                    >
                      {l.subject}
                    </button>
                  </td>
                  <td className="px-4 py-2 text-xs">
                    {l.status === "Success" ? (
                      <span className="text-green-700">Success</span>
                    ) : (
                      <span className="text-red-700">Failed</span>
                    )}
                  </td>
                  <td className="px-4 py-2 text-xs">
                    {l.status === "Failed" && (
                      <button
                        onClick={() => setTarget(l)}
                        className="text-blue-700 hover:underline"
                      >
                        再送
                      </button>
                    )}
                  </td>
                </tr>
                {expanded === l.id && (
                  <ExpandedRow id={l.id} />
                )}
              </>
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
          >前へ</button>
          <span className="px-2 py-1">{page} / {totalPages}</span>
          <button
            onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
            disabled={page >= totalPages}
            className="px-3 py-1 border border-gray-300 rounded disabled:opacity-50"
          >次へ</button>
        </div>
      </div>

      <ConfirmDialog
        open={target !== null}
        title="メール再送"
        message={`「${target?.subject ?? ""}」を ${target?.toEmail ?? ""} に再送します。よろしいですか？`}
        confirmLabel={resending ? "送信中..." : "再送"}
        onCancel={() => setTarget(null)}
        onConfirm={handleResend}
      />
    </div>
  );
}

function ExpandedRow({ id }: { id: string }) {
  const [detail, setDetail] = useState<{ errorMessage: string | null } | null>(null);

  useEffect(() => {
    let cancelled = false;
    async function load() {
      try {
        const { getEmailLog } = await import("@/lib/api/emailLogs");
        const d = await getEmailLog(id);
        if (!cancelled) setDetail({ errorMessage: d.errorMessage });
      } catch {
        // ignore
      }
    }
    void load();
    return () => { cancelled = true; };
  }, [id]);

  return (
    <tr className="bg-gray-50">
      <td colSpan={7} className="px-4 py-3 text-xs text-gray-700">
        {!detail ? "読み込み中..." : detail.errorMessage ? (
          <div>
            <span className="text-gray-500 mr-2">エラー:</span>
            <code className="text-red-700">{detail.errorMessage}</code>
          </div>
        ) : (
          <span className="text-gray-500">エラーメッセージなし</span>
        )}
      </td>
    </tr>
  );
}
