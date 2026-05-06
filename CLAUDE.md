# CLAUDE.md — 承認決裁システム 開発ルール

## リポジトリ

https://github.com/kens02/approval-system

## 開発フロー

1. **Issue 作成** → GitHub に Issue を起票してから着手する
2. **ブランチ作成** → Issue に対応するブランチを切る（命名は下記参照）
3. **実装・コミット** → 変更を commit する
4. **PR 作成** → GitHub に Pull Request を作成する
5. **手動レビュー・マージ** → PR のマージは必ずユーザーが手動で行う（Claude は push まで）

## ブランチ命名規則

| 種別 | プレフィックス | 例 |
|---|---|---|
| 機能追加 | `feat/` | `feat/leave-balance-api` |
| バグ修正 | `fix/` | `fix/clipboard-msforms-dataobject` |
| ドキュメント | `docs/` | `docs/working-log` |
| リファクタリング | `refactor/` | `refactor/auth-layer` |
| 雑務・設定 | `chore/` | `chore/gitignore` |

## 作業記録

- 作業終了時または節目に `./docs/working-log/YYYY-MM-DD.md` を作成・更新する
- フォーマットは既存の作業記録ファイルに従う（サマリ → タイムライン → 成果物 → PR一覧 → 次回予定）

## プロジェクト構成

```
承認決裁システム/
├ 要件定義書.md              要件定義書 v1.2（マルチテナント対応）
├ docs/
│  ├ architecture.md         設計方針（レイヤ・認証・マルチテナント）
│  ├ basic-design.md         基本設計（機能・画面・フロー）
│  ├ detail-design.md        詳細設計（C#実装・DB・Docker）
│  ├ data-model.md           データ設計（ER図・テーブル定義）
│  ├ api-spec.md             API仕様（全エンドポイント）
│  ├ test-spec.md            テスト仕様
│  ├ excel_vba/              Excel VBA 暫定ツール設計書
│  └ working-log/            作業記録（YYYY-MM-DD.md）
└ src/
   └ excel_vba/              Excel VBA 暫定ツール実装
      ├ modules/             標準モジュール (.bas)
      ├ classes/             クラスモジュール (.cls)
      ├ forms/               UserForm (.frm)
      └ tools/               補助マクロ
```

## 技術スタック

| レイヤ | 技術 |
|---|---|
| バックエンド（本番） | C# ASP.NET Core 7 |
| フロントエンド（本番） | Next.js 14 |
| DB（本番） | MySQL 8.0 |
| DB（開発） | EF Core InMemory |
| 暫定ツール | Excel VBA (.xlsm) |
| 認証 | 独自 JWT（HS256 / 60分）、将来 AD/LDAP 対応 |

## 主要な設計決定

- **マルチテナント**: シングルDB + `tenant_id` カラム + EF Global Query Filter
- **差し戻し**: 元申請をソフトデリート + 内容複製で新申請生成（`parent_application_id` で連結）
- **申請番号**: `yyyy-mm-NNNN`（テナント内月次連番）
- **メール送信**: MailKit + `Channel<EmailJob>` + Hosted Service（非同期キュー）
- **Excel VBA**: 3層パスワード認証・ロックファイル排他制御・ハッシュチェーン監査ログ
