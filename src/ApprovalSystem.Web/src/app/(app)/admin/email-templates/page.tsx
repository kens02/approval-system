"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import {
  EmailTemplateListItem,
  deleteTemplate,
  listTemplates,
} from "@/lib/api/emailTemplates";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { useToast } from "@/components/Toast";

export default function EmailTemplatesListPage() {
  const toast = useToast();
  const [items, setItems] = useState<EmailTemplateListItem[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [target, setTarget] = useState<EmailTemplateListItem | null>(null);

  async function reload() {
    setLoading(true);
    setError(null);
    try {
      setItems(await listTemplates());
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
      await deleteTemplate(target.id);
      toast.show("テンプレートを削除しました", "success");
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
        <h3 className="text-base font-semibold">メールテンプレート一覧</h3>
        <Link
          href="/admin/email-templates/new"
          className="px-3 py-1 text-sm bg-gray-900 text-white rounded hover:bg-gray-800"
        >
          + 新規テンプレート
        </Link>
      </div>

      {error && <p className="text-sm text-red-600 mb-3">{error}</p>}

      <div className="bg-white border border-gray-200 rounded overflow-hidden">
        <table className="w-full text-sm">
          <thead className="bg-gray-50 text-left text-xs text-gray-600">
            <tr>
              <th className="px-4 py-2">範囲</th>
              <th className="px-4 py-2">イベント</th>
              <th className="px-4 py-2">件名</th>
              <th className="px-4 py-2">形式</th>
              <th className="px-4 py-2">操作</th>
            </tr>
          </thead>
          <tbody>
            {loading && (
              <tr><td colSpan={5} className="px-4 py-6 text-center text-gray-500">読み込み中...</td></tr>
            )}
            {!loading && items.length === 0 && (
              <tr><td colSpan={5} className="px-4 py-6 text-center text-gray-500">テンプレートがありません</td></tr>
            )}
            {!loading && items.map((t) => (
              <tr key={t.id} className="border-t border-gray-100 hover:bg-gray-50">
                <td className="px-4 py-2">
                  {t.routeId ? (
                    <span className="text-xs">{t.routeName}</span>
                  ) : (
                    <span className="text-xs text-gray-500">テナント共通</span>
                  )}
                </td>
                <td className="px-4 py-2">{t.eventType}</td>
                <td className="px-4 py-2 text-xs">
                  <Link href={`/admin/email-templates/${t.id}`} className="text-blue-700 hover:underline">
                    {t.subjectTemplate}
                  </Link>
                </td>
                <td className="px-4 py-2 text-xs">{t.isHtml ? "HTML" : "Plain"}</td>
                <td className="px-4 py-2">
                  <button
                    onClick={() => setTarget(t)}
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
        title="テンプレート削除"
        message="選択したテンプレートを削除します。よろしいですか？"
        confirmLabel="削除"
        destructive
        onCancel={() => setTarget(null)}
        onConfirm={handleDelete}
      />
    </div>
  );
}
