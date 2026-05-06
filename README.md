# 承認決裁システム

[![CI](https://github.com/kens02/approval-system/actions/workflows/ci.yml/badge.svg)](https://github.com/kens02/approval-system/actions/workflows/ci.yml)

承認決裁ワークフロー（休暇申請ほか）のマルチテナント Web システム。

- バックエンド: C# ASP.NET Core 7
- フロントエンド: Next.js 14 (App Router / TypeScript / Tailwind CSS)
- DB: MySQL 8.0（開発時は EF Core InMemory に切替可）
- 暫定ツール: Excel VBA (.xlsm) — `src/excel_vba/` 参照

## ドキュメント

- [要件定義書](要件定義書.md)
- [docs/architecture.md](docs/architecture.md) — 設計方針
- [docs/basic-design.md](docs/basic-design.md) — 基本設計
- [docs/detail-design.md](docs/detail-design.md) — 詳細設計
- [docs/data-model.md](docs/data-model.md) — データモデル
- [docs/api-spec.md](docs/api-spec.md) — API 仕様
- [docs/test-spec.md](docs/test-spec.md) — テスト仕様
- [docs/excel_vba/](docs/excel_vba/) — Excel VBA 暫定ツール設計書
- [CLAUDE.md](CLAUDE.md) — 開発ルール

## ディレクトリ構成

```
ApprovalSystem.sln
├ src/
│  ├ ApprovalSystem.Api             ASP.NET Core 7 Web API
│  ├ ApprovalSystem.Application     ユースケース / DTO
│  ├ ApprovalSystem.Domain          エンティティ / ドメインサービス
│  ├ ApprovalSystem.Infrastructure  EF Core / SMTP / Auth
│  ├ ApprovalSystem.Web             Next.js 14 アプリ
│  └ excel_vba/                     Excel VBA 暫定ツール
├ tests/
│  ├ ApprovalSystem.UnitTests
│  └ ApprovalSystem.IntegrationTests
├ docs/
└ docker-compose.yml                MySQL + Adminer
```

## 開発環境セットアップ

### 必要なもの

- .NET 7 SDK（`global.json` で 7.0.314 固定）
- Node.js 18+
- Docker / Docker Compose

### 初回セットアップ

```sh
# .NET 依存関係の復元
dotnet restore

# Web 依存関係の復元
cd src/ApprovalSystem.Web && npm install && cd ../..
```

### サーバ起動

```sh
# DB（MySQL を使う場合のみ）
docker compose up -d mysql

# API
dotnet run --project src/ApprovalSystem.Api
# → http://localhost:5000 / http://localhost:5001 (HTTPS)
# → /health で OK が返れば成功

# Web（別ターミナル）
cd src/ApprovalSystem.Web && npm run dev
# → http://localhost:3000
```

開発中は `appsettings.Development.json` の `DatabaseProvider` が `InMemory` になっており、MySQL 起動なしでも動作します。MySQL に切り替える場合は `appsettings.json` の `DatabaseProvider` を `MySql` にします。

### テスト

```sh
dotnet test
```

### ビルド

```sh
dotnet build
cd src/ApprovalSystem.Web && npm run build
```

## ライセンス

社内利用想定の非公開プロジェクト。
