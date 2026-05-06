"use client";

import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useState } from "react";
import { getApplication } from "@/lib/api/applications";
import { ApplicationDetail } from "@/lib/api/types";

export default function ApplicationDetailPage() {
  const params = useParams<{ id: string }>();
  const [detail, setDetail] = useState<ApplicationDetail | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    async function load() {
      try {
        const res = await getApplication(params.id);
        if (!cancelled) setDetail(res);
      } catch (e) {
        if (!cancelled) setError((e as Error).message);
      }
    }
    load();
    return () => {
      cancelled = true;
    };
  }, [params.id]);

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
  if (!detail) {
    return <div className="px-6 text-sm text-gray-500">読み込み中...</div>;
  }

  return (
    <div className="px-6">
      <div className="mb-4">
        <Link href="/applications" className="text-sm text-blue-700 hover:underline">
          ← 一覧に戻る
        </Link>
      </div>

      <h2 className="text-xl font-semibold mb-1">
        {detail.applicationNumber || "(未採番)"}
      </h2>
      <p className="text-sm text-gray-600 mb-6">ステータス: {detail.status}</p>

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
