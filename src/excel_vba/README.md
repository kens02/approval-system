# Excel VBA 暫定ツール 実装ソース

設計書: [`docs/excel_vba/`](../../docs/excel_vba/)

---

## 1. ディレクトリ構成

```
src/excel_vba/
├ modules/                標準モジュール (.bas)
│  ├ M_Util.bas           汎用ユーティリティ
│  ├ M_Settings.bas       環境設定アクセス
│  ├ M_Auth.bas           3層パスワード認証
│  ├ M_Sheet.bas          シート保護ヘルパ
│  ├ M_Lock.bas           ロックファイル制御
│  ├ M_Logger.bas         操作ログ・メールログ
│  ├ M_Application.bas    申請CRUD・参照解決
│  ├ M_Workflow.bas       状態遷移
│  ├ M_Notification.bas   メール通知
│  ├ M_LeaveBalance.bas   残日数計算・付与/繰越バッチ
│  ├ M_Debug.bas          デバッグモード
│  ├ M_Export.bas         CSV エクスポート
│  ├ M_Print.bas          印刷
│  └ M_Main.bas           ボタンハンドラ
├ classes/                クラスモジュール (.cls)
│  ├ ThisWorkbook.cls     Workbook イベント
│  ├ C_Application.cls    申請ドメインオブジェクト
│  ├ C_LeaveDetail.cls    休暇詳細
│  └ C_RouteStep.cls      ルートステップ
├ forms/                  UserForm (.frm)
│  ├ F_PasswordPrompt.frm
│  ├ F_DecisionDialog.frm
│  ├ F_ApplicationCard.frm
│  ├ F_AdminMenu.frm
│  └ F_DebugMailPreview.frm
└ tools/
   └ ImportAllModules.bas 一括取り込み補助マクロ
```

---

## 2. 取り込み手順

### 2.1 事前準備

1. Excel オプション → `セキュリティ センター` → `セキュリティ センターの設定`  
2. `マクロの設定` → `VBA プロジェクト オブジェクト モデルへのアクセスを信頼する` をオン
3. 新規 `.xlsm` ブックを作成し、設計書 `data-model.md` 通りのシートを用意
   - 必須: `定型用紙` / `申請リスト` / `休暇詳細` / `決裁ルート` / `決裁ルートステップ` / `ユーザーマスタ` / `メールテンプレート` / `休暇残管理` / `環境設定`
   - 自動生成: `操作ログ` / `メール送信ログ`（M_Logger が起動時に作成）

### 2.2 VBE での取り込み

**手動取り込み**:
- VBE → `ファイル` → `ファイルのインポート` から、`modules/`, `classes/`, `forms/` 配下の各ファイルを順次インポート

**一括取り込み（推奨）**:
1. 一時的に標準モジュールを追加し、`tools/ImportAllModules.bas` の中身を貼り付ける
2. `ImportAll` を実行し、`src/excel_vba/` の絶対パスを入力
3. 完了後、貼り付けた一時モジュールは削除

### 2.3 ThisWorkbook について

`classes/ThisWorkbook.cls` の内容は VBE 内既存の `ThisWorkbook` モジュールに **手動でコピー** すること（インポートでは `ThisWorkbook` を上書きできない）。

### 2.4 UserForm の留意点

`.frm` ファイルはコントロールのレイアウト情報（`.frx`）を伴うのが本来の形式だが、本リポジトリでは **コードと最小限のヘッダのみ** を提供する。インポート後、各フォームに必要なコントロールを VBE 上で配置すること。

| フォーム | 必要コントロール |
|---|---|
| `F_PasswordPrompt` | Label `lblCaption` / TextBox `txtPassword` / CommandButton `btnOk`(Default), `btnCancel`(Cancel) |
| `F_DecisionDialog` | Label `lblTitle`/`lblAppNumber`/`lblApplicant`/`lblContent` / TextBox `txtComment`(Multiline) / CheckBox `chkProxy` / CommandButton `btnExecute`(Default), `btnCancel`(Cancel) |
| `F_ApplicationCard` | ComboBox `cboApplicant`(2列・列幅`120;0`)/`cboTimeFrom`/`cboTimeTo` / Label `lblDept`/`lblTotalTime`/`lblRemaining` / OptionButton `optLeaveAnnual`/`optTakeHour`/`optTakeDay` / TextBox `txtDateFrom`/`txtDateTo`/`txtReason`(Multiline)/`txtRemarks`(Multiline) / CommandButton `btnDraft`/`btnSubmit`/`btnCancel`(Cancel) |
| `F_AdminMenu` | CommandButton `btnUsers`/`btnRoutes`/`btnTemplates`/`btnBalances`/`btnGrantBatch`/`btnCarryOverBatch`/`btnChangeDecisionPwd`/`btnChangeAdminPwd`/`btnExportCsv`/`btnVerifyLog`/`btnForceUnlock`/`btnToggleDebug`/`btnClose` / Label `lblDebugStatus` |
| `F_DebugMailPreview` | TextBox `txtTo`/`txtSubject`/`txtBody`(Multiline,Vertical scroll) / Label `lblFormat` / CommandButton `btnCopy`/`btnClose` |

> コントロール名はソースコードで参照しているため、命名は**正確に合わせる**こと。

---

## 3. 初期セットアップ

### 3.1 環境設定シートの初期値

`環境設定` シートに以下のキーを設定する（A=key, B=value, C=説明, D=is_secret）:

| キー | 値の例 |
|---|---|
| `password.salt` | （空のままで OK。初回 SetInitialPasswords 実行時に自動生成） |
| `password.decision` | （ハッシュ。手動セットアップマクロ参照） |
| `password.admin` | （同上） |
| `file.shared_path` | `\\fileserver\share\承認決裁\approval.xlsm` |
| `mail.method` | `outlook` |
| `mail.from_address` | `noreply@example.com` |
| `leave.monthly_grant_days` | `2` |
| `leave.max_carryover_days` | `30` |
| `leave.work_minutes_per_day` | `465` |
| `leave.fiscal_year_start_month` | `4` |
| `tenant.name` | `（自組織名）` |
| `tenant.code` | `（小文字英数）` |
| `lock.enabled` | `TRUE` |

### 3.2 初期パスワード設定

VBE のイミディエイトウィンドウから以下を実行:

```vb
M_Auth.SetInitialPasswords "決裁PW初期値", "管理PW初期値"
```

`password.decision` / `password.admin` / `password.salt` が自動生成されてシートに保存される。

### 3.3 ユーザーマスタ・決裁ルートの登録

`F_AdminMenu` から各シートを開いて手動登録するか、シートに直接入力する。

---

## 4. シート列構成（要約）

詳細は `docs/excel_vba/data-model.md` 参照。

### 申請リスト（A〜O列）
id / application_number / applicant_user_id / applicant_display_name / application_type / status / current_step_order / parent_application_id / is_deleted / submitted_at / decided_at / closed_at / closed_by_user_id / created_at / updated_at

### 休暇詳細（A〜L列）
id / application_id / leave_type / take_unit / date_from / date_to / time_from / time_to / total_minutes / total_days / reason / remarks

### ユーザーマスタ（A〜J列）
id / name_last / name_first / display_name / email / department / role_viewer / role_actor / role_admin / is_active

### 決裁ルート（A〜F列）
id / name / applicant_user_id / is_active / created_at / updated_at

### 決裁ルートステップ（A〜G列）
id / route_id / step_order / step_type / assignee_user_id / assignee_display_name / assignee_email

### メールテンプレート（A〜E列）
id / event_type / subject_template / body_template / is_html

### 休暇残管理（A〜G列）
id / user_id / balance_year / balance_month / carry_over_days / granted_days / used_minutes

### 環境設定（A〜D列）
setting_key / setting_value / description / is_secret

### 操作ログ（A〜L列）（自動生成）
log_id / application_id / step_order / step_type / assignee_user_id / assignee_display_name / action / is_proxy / action_at / comment / hash / is_debug

### メール送信ログ（A〜I列）（自動生成）
log_id / application_id / event_type / to_email / subject / body_excerpt / sent_at / status / error_message

---

## 5. ボタン配置の例

| シート | ボタン | 呼び出し先 |
|---|---|---|
| 定型用紙 | 一時保存 | `M_Main.SaveDraft` |
| 定型用紙 | 提出する | `M_Main.SubmitFromForm` |
| 申請リスト | 承認 | `M_Main.ApproveSelected` |
| 申請リスト | 差し戻し | `M_Main.RejectSelected` |
| 申請リスト | 決裁 | `M_Main.DecideSelected` |
| 申請リスト | 取り消し | `M_Main.CancelSelected` |
| 申請リスト | クローズ | `M_Main.CloseSelected` |
| 申請リスト | 印刷 | `M_Main.PrintSelected` |
| 定型用紙 | カード入力で新規作成 | `M_Main.OpenApplicationCardNew` |
| 申請リスト | 編集（下書き/差戻） | `M_Main.OpenApplicationCardEdit` |
| ダッシュボード | 環境設定メニュー | `M_Main.OpenAdminMenu` |

---

## 6. デバッグモード

開発・動作確認時は `F_AdminMenu` →「デバッグモード切替」を実行（環境設定パスワード必要）。

| デバッグモード時の挙動 |
|---|
| パスワード認証スキップ |
| 全シート保護解除（再保護しない） |
| 隠しシート全表示 |
| メール送信はダイアログ表示のみ |
| 操作ログに `is_debug=TRUE` で記録 |

> **配布前に必ず OFF にすること。** ON 状態で閉じると次回起動時もデバッグモード継続。

---

## 7. 既知の制約・残課題

- UserForm のレイアウトは VBE 上で手動構築する必要あり（`.frx` 非提供）
- ダッシュボードシートの集計は別途数式設定が必要
- メール送信は Outlook 自動化を前提（環境により CDO に切替）
- 同時編集はロックファイルでのみ抑止（強制ではない）

設計書: [docs/excel_vba/](../../docs/excel_vba/) の各ファイル参照。
