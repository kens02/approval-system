"use client";

import { FormEvent, useEffect, useState } from "react";

interface Props {
  open: boolean;
  title: string;
  commentRequired?: boolean;
  submitLabel?: string;
  onCancel: () => void;
  onSubmit: (comment: string) => Promise<void> | void;
}

export function CommentDialog({
  open,
  title,
  commentRequired = false,
  submitLabel = "実行",
  onCancel,
  onSubmit,
}: Props) {
  const [comment, setComment] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!open) {
      setComment("");
      setError(null);
      setSubmitting(false);
    }
  }, [open]);

  if (!open) return null;

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (commentRequired && comment.trim().length === 0) {
      setError("コメントは必須です");
      return;
    }
    setSubmitting(true);
    setError(null);
    try {
      await onSubmit(comment);
    } catch (e) {
      setError((e as Error).message);
      setSubmitting(false);
    }
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
      <div className="bg-white rounded-lg w-full max-w-md p-6 shadow-lg">
        <h3 className="text-lg font-semibold mb-4">{title}</h3>
        <form onSubmit={handleSubmit} className="space-y-3">
          <textarea
            value={comment}
            onChange={(e) => setComment(e.target.value)}
            rows={4}
            placeholder={commentRequired ? "コメント（必須）" : "コメント（任意）"}
            className="w-full border border-gray-300 rounded px-3 py-2 text-sm"
            autoFocus
          />
          {error && <p className="text-sm text-red-600">{error}</p>}
          <div className="flex justify-end gap-2 pt-2">
            <button
              type="button"
              onClick={onCancel}
              disabled={submitting}
              className="px-4 py-2 text-sm border border-gray-300 rounded hover:bg-gray-100 disabled:opacity-50"
            >
              キャンセル
            </button>
            <button
              type="submit"
              disabled={submitting}
              className="px-4 py-2 text-sm bg-gray-900 text-white rounded hover:bg-gray-800 disabled:opacity-50"
            >
              {submitting ? "処理中..." : submitLabel}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
