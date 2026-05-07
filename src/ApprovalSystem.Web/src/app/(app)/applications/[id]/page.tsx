"use client";

import Link from "next/link";
import { useParams, useRouter } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import {
  approveApplication,
  cancelApplication,
  closeApplication,
  decideApplication,
  getApplication,
  rejectApplication,
  submitApplication,
} from "@/lib/api/applications";
import { ApplicationDetail } from "@/lib/api/types";
import { useAuth } from "@/lib/auth/AuthContext";
import { CommentDialog } from "@/components/CommentDialog";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { useToast } from "@/components/Toast";

type DialogState =
  | { kind: "none" }
  | { kind: "approve" }
  | { kind: "reject" }
  | { kind: "decide" }
  | { kind: "cancel" }
  | { kind: "close" };

export default function ApplicationDetailPage() {
  const params = useParams<{ id: string }>();
  const router = useRouter();
  const toast = useToast();
  const { user } = useAuth();
  const [detail, setDetail] = useState<ApplicationDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [dialog, setDialog] = useState<DialogState>({ kind: "none" });

  const reload = useCallback(async () => {
    try {
      const res = await getApplication(params.id);
      setDetail(res);
    } catch (e) {
      setError((e as Error).message);
    }
  }, [params.id]);

  useEffect(() => {
    reload();
  }, [reload]);

  if (error) {
    return (
      <div className="px-6">
        <p className="text-sm text-red-600">読み込みエラー: {error}</p>
        <Link href="/applications" className="text-sm text-blue-700 hover:underline">
          ← 一覧に戻る
        </Link>
      </div>
    );
  }
  if (!detail || !user) {
    return <div className="px-6 text-sm text-gray-500">読み込み中...</div>;
  }

  const isApplicant = user.id === detail.applicant.id;
  const currentStep = detail.route.find((s) => s.stepOrder === detail.currentStepOrder);
  const isCurrentAssignee = currentStep?.assignee.id === user.id;
  const hasRole = (r: string) => user.roles.includes(r) || user.isSystemAdmin;
  const canActOnStep = isCurrentAssignee || hasRole("TimeManager");

  const handlers = {
    approve: async (comment: string) => {
      await approveApplication(params.id, comment);
      toast.show("承認しました", "success");
      setDialog({ kind: "none" });
      await reload();
    },
    reject: async (comment: string) => {
      const result = await rejectApplication(params.id, comment);
      toast.show("差し戻しました（新申請を作成）", "success");
      setDialog({ kind: "none" });
      router.push(`/applications/${result.newApplicationId}`);
    },
    decide: async (comment: string) => {
      await decideApplication(params.id, comment);
      toast.show("決裁しました", "success");
      setDialog({ kind: "none" });
      await reload();
    },
    submit: async () => {
      try {
        const result = await submitApplication(params.id);
        toast.show(`提出しました（${result.applicationNumber}）`, "success");
        await reload();
      } catch (e) {
        toast.show((e as Error).message, "error");
      }
    },
    cancelApp: async () => {
      try {
        await cancelApplication(params.id);
        toast.show("取消しました", "success");
        setDialog({ kind: "none" });
        router.push("/applications");
      } catch (e) {
        toast.show((e as Error).message, "error");
        setDialog({ kind: "none" });
      }
    },
    close: async () => {
      try {
        await closeApplication(params.id);
        toast.show("クローズしました", "success");
        setDialog({ kind: "none" });
        await reload();
      } catch (e) {
        toast.show((e as Error).message, "error");
        setDialog({ kind: "none" });
      }
    },
  };

  return (
    <div className="px-6">
      <div className="mb-4">
        <Link href="/applications" className="text-sm text-blue-700 hover:underline">
          ← 一覧に戻る
        </Link>
      </div>

      <div className="flex items-center justify-between mb-2">
        <h2 className="text-xl font-semibold">{detail.applicationNumber || "(未採番)"}</h2>
        <div className="flex items-center gap-3">
          <button
            onClick={async () => {
              try {
                const { downloadFormPdf } = await import("@/lib/api/print");
                await downloadFormPdf(params.id);
              } catch (e) {
                toast.show((e as Error).message, "error");
              }
            }}
            className="px-3 py-1 text-sm border border-gray-300 rounded hover:bg-gray-100"
          >
            印刷 (PDF)
          </button>
          <StatusBadge status={detail.status} />
        </div>
      </div>
      <p className="text-sm text-gray-600 mb-4">現在ステップ: {detail.currentStepOrder || "-"}</p>

      <ActionBar
        detail={detail}
        isApplicant={isApplicant}
        canActOnStep={canActOnStep}
        currentStepType={currentStep?.stepType}
        canClose={hasRole("TimeManager")}
        onSubmit={handlers.submit}
        onEdit={() => router.push(`/applications/${params.id}/edit`)}
        onCancel={() => setDialog({ kind: "cancel" })}
        onApprove={() => setDialog({ kind: "approve" })}
        onReject={() => setDialog({ kind: "reject" })}
        onDecide={() => setDialog({ kind: "decide" })}
        onClose={() => setDialog({ kind: "close" })}
      />

      <Section title="申請者">
        <Field label="氏名" value={detail.applicant.displayName} />
        <Field label="メール" value={detail.applicant.email} />
        <Field label="所属" value={detail.applicant.department ?? "-"} />
      </Section>

      <Section title="休暇内容">
        {detail.leave ? (
          <>
            <Field label="種別" value={detail.leave.leaveType} />
            <Field label="単位" value={detail.leave.takeUnit} />
            <Field
              label="期間"
              value={
                detail.leave.dateFrom === detail.leave.dateTo
                  ? detail.leave.dateFrom
                  : `${detail.leave.dateFrom} ～ ${detail.leave.dateTo}`
              }
            />
            {detail.leave.takeUnit === "Hour" && (
              <Field
                label="時刻"
                value={`${detail.leave.timeFrom ?? ""} ～ ${detail.leave.timeTo ?? ""}`}
              />
            )}
            <Field
              label="合計"
              value={`${detail.leave.totalMinutes} 分 (${detail.leave.totalDays} 日換算)`}
            />
          </>
        ) : (
          <p className="text-sm text-gray-500">休暇情報なし</p>
        )}
      </Section>

      <Section title="決裁ルート">
        {detail.route.length === 0 ? (
          <p className="text-sm text-gray-500">ルート未登録</p>
        ) : (
          <ol className="space-y-2">
            {detail.route.map((s) => (
              <li
                key={s.stepOrder}
                className="border border-gray-200 rounded p-3 bg-white text-sm"
              >
                <div className="flex items-center justify-between">
                  <div>
                    <span className="font-medium">Step {s.stepOrder}</span>{" "}
                    <span className="text-gray-600">({s.stepType})</span>
                    <span className="ml-2 text-gray-700">{s.assignee.displayName}</span>
                  </div>
                  <span className="text-xs text-gray-500">{s.status}</span>
                </div>
                {s.comment && <p className="mt-1 text-xs text-gray-600">{s.comment}</p>}
                {s.actionAt && (
                  <p className="mt-1 text-xs text-gray-500">
                    {new Date(s.actionAt).toLocaleString("ja-JP")}
                  </p>
                )}
              </li>
            ))}
          </ol>
        )}
      </Section>

      <Section title="操作履歴">
        {detail.logs.length === 0 ? (
          <p className="text-sm text-gray-500">履歴なし</p>
        ) : (
          <ul className="space-y-1 text-sm">
            {detail.logs.map((l, i) => (
              <li key={i} className="border-l-2 border-gray-300 pl-3">
                <span className="text-gray-700 font-medium">{l.action}</span>{" "}
                <span className="text-gray-500 text-xs">
                  by {l.assigneeDisplayName}
                  {l.isProxy && " (代行)"}
                </span>
                <span className="ml-2 text-xs text-gray-500">
                  {new Date(l.actionAt).toLocaleString("ja-JP")}
                </span>
                {l.comment && <p className="text-xs text-gray-600">{l.comment}</p>}
              </li>
            ))}
          </ul>
        )}
      </Section>

      <CommentDialog
        open={dialog.kind === "approve"}
        title="承認"
        submitLabel="承認する"
        onCancel={() => setDialog({ kind: "none" })}
        onSubmit={handlers.approve}
      />
      <CommentDialog
        open={dialog.kind === "reject"}
        title="差し戻し"
        submitLabel="差し戻す"
        commentRequired
        onCancel={() => setDialog({ kind: "none" })}
        onSubmit={handlers.reject}
      />
      <CommentDialog
        open={dialog.kind === "decide"}
        title="決裁"
        submitLabel="決裁する"
        onCancel={() => setDialog({ kind: "none" })}
        onSubmit={handlers.decide}
      />
      <ConfirmDialog
        open={dialog.kind === "cancel"}
        title="申請の取消"
        message="この申請を取消します。よろしいですか？"
        confirmLabel="取消する"
        destructive
        onCancel={() => setDialog({ kind: "none" })}
        onConfirm={handlers.cancelApp}
      />
      <ConfirmDialog
        open={dialog.kind === "close"}
        title="クローズ"
        message="この申請をクローズします。よろしいですか？"
        confirmLabel="クローズ"
        onCancel={() => setDialog({ kind: "none" })}
        onConfirm={handlers.close}
      />
    </div>
  );
}

function StatusBadge({ status }: { status: string }) {
  const cls =
    status === "Closed"
      ? "bg-gray-200 text-gray-700"
      : status === "Decided"
      ? "bg-green-100 text-green-700"
      : status === "InProgress"
      ? "bg-blue-100 text-blue-700"
      : status === "Rejected"
      ? "bg-red-100 text-red-700"
      : status === "Cancelled"
      ? "bg-gray-200 text-gray-500 line-through"
      : "bg-yellow-100 text-yellow-800";
  return <span className={`px-2 py-1 rounded text-xs ${cls}`}>{status}</span>;
}

interface ActionBarProps {
  detail: ApplicationDetail;
  isApplicant: boolean;
  canActOnStep: boolean;
  currentStepType?: string;
  canClose: boolean;
  onSubmit: () => void | Promise<void>;
  onEdit: () => void;
  onCancel: () => void;
  onApprove: () => void;
  onReject: () => void;
  onDecide: () => void;
  onClose: () => void;
}

function ActionBar({
  detail,
  isApplicant,
  canActOnStep,
  currentStepType,
  canClose,
  onSubmit,
  onEdit,
  onCancel,
  onApprove,
  onReject,
  onDecide,
  onClose,
}: ActionBarProps) {
  const buttons: { label: string; onClick: () => void; primary?: boolean; destructive?: boolean }[] = [];

  if (detail.status === "Draft" && isApplicant) {
    buttons.push({ label: "編集", onClick: onEdit });
    buttons.push({ label: "提出", onClick: onSubmit, primary: true });
    buttons.push({ label: "取消", onClick: onCancel, destructive: true });
  } else if (detail.status === "Rejected" && isApplicant) {
    buttons.push({ label: "編集して再提出", onClick: onEdit });
  } else if (detail.status === "InProgress" && canActOnStep) {
    if (currentStepType === "Decision") {
      buttons.push({ label: "決裁", onClick: onDecide, primary: true });
    } else {
      buttons.push({ label: "承認", onClick: onApprove, primary: true });
    }
    buttons.push({ label: "差し戻し", onClick: onReject, destructive: true });
  } else if (detail.status === "InProgress" && isApplicant) {
    buttons.push({ label: "取消", onClick: onCancel, destructive: true });
  }

  if (detail.status === "Decided" && canClose) {
    buttons.push({ label: "クローズ", onClick: onClose, primary: true });
  }

  if (buttons.length === 0) return null;

  return (
    <div className="flex gap-2 mb-6">
      {buttons.map((b) => (
        <button
          key={b.label}
          onClick={() => void b.onClick()}
          className={`px-4 py-2 text-sm rounded ${
            b.primary
              ? "bg-gray-900 text-white hover:bg-gray-800"
              : b.destructive
              ? "border border-red-300 text-red-700 hover:bg-red-50"
              : "border border-gray-300 hover:bg-gray-100"
          }`}
        >
          {b.label}
        </button>
      ))}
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

function Field({ label, value }: { label: string; value: string }) {
  return (
    <div className="grid grid-cols-3 gap-2 text-sm py-1">
      <span className="text-gray-500">{label}</span>
      <span className="col-span-2">{value}</span>
    </div>
  );
}
