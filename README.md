# CompanyChat

社内向けの簡易チャットシステムです。

ASP.NET Core、SignalR、Entity Framework Core、SQLite、Reactを使用して構成されています。

## 1. システム概要

### サーバー

- ASP.NET Core
- .NET 8
- Entity Framework Core
- SQLite
- SignalR
- Windows Service

### フロントエンド

- React
- TypeScript
- Vite

### 本番環境

| 項目 | 設定 |
|---|---|
| サービス名 | `CompanyChat` |
| 実行ファイル | `C:\Apps\CompanyChat\publish\Server.exe` |
| ポート | `5098` |
| データベース | `C:\Apps\CompanyChat\Data\chat.db` |
| アクセスURL | `http://192.168.130.10:5098/` |

### ディレクトリ構成

```text
C:\Apps\CompanyChat
│
├─ Client/          Reactフロントエンド
├─ Server/          ASP.NET Coreサーバー
├─ Data/            本番SQLiteデータベース
│  └─ chat.db
├─ publish/         本番実行ファイル
├─ publish_staging/ 発行物の一時配置先
├─ publish_old/     更新前の実行ファイル
├─ backup/          更新前のバックアップ
├─ .gitignore
└─ README.md
```

`publish_old`、`publish_staging`、`backup` は運用上のディレクトリです。Git管理対象にはしません。

## 2. データベース

本番環境では以下のSQLiteデータベースを使用します。

```text
C:\Apps\CompanyChat\Data\chat.db
```

データベースの接続先は `appsettings.json` のConnectionStringsで管理しています。

本番環境では、次の点に注意してください。

- `publish` 内にデータベースを配置しない。
- Publishによって本番データベースを上書きしない。
- 開発環境のデータベースで本番DBを上書きしない。
- データベースのバックアップを取得してから更新作業を行う。

SQLite使用中は `chat.db-wal`、`chat.db-shm` が存在する場合があります。サービス停止後にバックアップしてください。

## 3. 日時の取り扱い

日時はAPIと画面表示で次のように取り扱います。

- サーバー側：日時をUTCとしてAPIへ返す。
- クライアント側：`Asia/Tokyo` を指定して日本時間で表示する。
- タイムゾーン情報のない日時文字列はUTCとして解釈する。

この処理は日時の表示方法を統一するものであり、データベースの既存データを一括変換するものではありません。

## 4. メンバー管理

メンバー一覧はSQLiteの `Users` テーブルで管理しています。

### 4-1. メンバー一覧の確認

```powershell
Invoke-RestMethod "http://127.0.0.1:5098/api/users" |
    Format-Table Id,Name
```

### 4-2. メンバーの追加

`POST /api/users` を使用します。

```powershell
$json = '{"name":"山田"}'
$body = [System.Text.Encoding]::UTF8.GetBytes($json)

Invoke-RestMethod `
    -Uri "http://127.0.0.1:5098/api/users" `
    -Method Post `
    -ContentType "application/json; charset=utf-8" `
    -Body $body
```

追加後、一覧を再取得して確認します。

```powershell
Invoke-RestMethod "http://127.0.0.1:5098/api/users" |
    Format-Table Id,Name
```

メンバー追加はサービス稼働中に実行できます。通常、サービス停止は不要です。

### 4-3. メンバー管理の実装場所

```text
Server/Controllers/UsersController.cs
```

現在の実装では同じ名前の登録を防止していません。

既存メンバーの名前変更や削除については、必要に応じてAPIを追加します。

通常のメンテナンスではSQLiteの `chat.db` を直接編集しないでください。

## 5. データベース初期化

初回起動時のデータベース初期化は以下で実装されています。

```text
Server/Data/DbInitializer.cs
```

初期メンバーの登録処理もこのファイルにあります。

本番稼働後のメンバー追加には、このファイルを変更する必要はありません。メンバー追加APIを使用してください。

## 6. ビルドとPublish

`Server/Server.csproj` にReactクライアントのビルド処理を組み込んでいます。

そのため、通常はサーバーのPublishを実行することで、以下の処理が行われます。

1. `Client` で `npm run build` を実行。
2. Reactの `dist` を `Server/wwwroot` にコピー。
3. ASP.NET CoreサーバーをRelease構成でPublish。

発行先は本番の `publish` ではなく、一時フォルダの `publish_staging` を使用します。

```powershell
dotnet publish .\Server\Server.csproj -c Release -o .\publish_staging
```

Publish後は以下を確認します。

```powershell
Test-Path .\publish_staging\Server.exe
Test-Path .\publish_staging\appsettings.json
Test-Path .\publish_staging\wwwroot\index.html
```

さらに、`publish_staging\appsettings.json` の以下の設定を確認してください。

- データベース接続先が本番の `Data\chat.db` であること。
- Kestrelのポートが `5098` であること。

## 7. 本番環境の更新手順

### 7-1. 開発PCでの作業

```text
ソースコード修正
    ↓
ビルド・動作確認
    ↓
git add
    ↓
git commit
    ↓
git push origin main
```

### 7-2. 本番サーバーでの作業

GitHubから最新ソースを取得します。

```powershell
git pull origin main
```

Publishを実行します。

```powershell
dotnet publish .\Server\Server.csproj -c Release -o .\publish_staging
```

Publishが成功したら、ステージング内のファイルと設定を確認します。

### 7-3. サービス停止とバックアップ

本番サービスを停止します。

```powershell
Stop-Service CompanyChat
Get-Service CompanyChat
```

`Stopped` になったことを確認してください。

本番データベースをバックアップします。

```powershell
Copy-Item .\Data\chat.db .\backup\chat.db
```

存在する場合は、WALとSHMもバックアップします。

```powershell
if (Test-Path .\Data\chat.db-wal) {
    Copy-Item .\Data\chat.db-wal .\backup\chat.db-wal
}

if (Test-Path .\Data\chat.db-shm) {
    Copy-Item .\Data\chat.db-shm .\backup\chat.db-shm
}
```

現在のPublishフォルダもバックアップします。

```powershell
Copy-Item .\publish .\backup\publish -Recurse
```

### 7-4. Publishの切り替え

旧Publishを退避し、新しいPublishを配置します。

```powershell
Rename-Item .\publish publish_old
Rename-Item .\publish_staging publish
```

切り替え後、必要なファイルが存在することを確認します。

```powershell
Test-Path .\publish\Server.exe
Test-Path .\publish\appsettings.json
```

### 7-5. サービス起動

```powershell
Start-Service CompanyChat
Get-Service CompanyChat
```

`Running` になったことを確認します。

Webサーバーの応答も確認します。

```powershell
Invoke-WebRequest http://127.0.0.1:5098/ -UseBasicParsing
```

`StatusCode : 200` なら正常に応答しています。

最後にブラウザからアクセスし、画面とメッセージ送受信を確認します。

### 7-6. 更新時の注意

- `Data\chat.db` はPublishフォルダと分離して保持する。
- サービス停止前にSQLiteのファイルをコピーしない。
- Publishの前後で `appsettings.json` を確認する。
- 更新前の `publish_old` と `backup` は動作確認が終わるまで削除しない。
- 本番サーバー上で直接ソースコードを変更した場合は、開発PC側にも変更内容を反映してGit管理する。

## 8. 障害時のロールバック

新しいPublishに問題が発生した場合は、旧Publishに戻します。

まずサービスを停止します。

```powershell
Stop-Service CompanyChat
```

現在のPublishを退避します。

```powershell
Rename-Item .\publish publish_failed
```

旧Publishを戻します。

```powershell
Rename-Item .\publish_old publish
```

サービスを起動します。

```powershell
Start-Service CompanyChat
Get-Service CompanyChat
```

ロールバックでは、通常 `Data\chat.db` を変更する必要はありません。

データベースの復元が必要な場合は、別途バックアップ状態とデータ整合性を確認してから作業してください。

## 9. CompanyChatサービスの操作

### サービス停止

```powershell
Stop-Service CompanyChat
```

### サービス開始

```powershell
Start-Service CompanyChat
```

### 状態確認

```powershell
Get-Service CompanyChat
```

## 10. 障害時の基本確認

### サービスの状態

```powershell
Get-Service CompanyChat
```

### プロセスの確認

```powershell
Get-Process Server
```

### 5098番ポートの確認

```powershell
Get-NetTCPConnection -State Listen |
    Where-Object {$_.LocalPort -eq 5098} |
    Format-Table LocalAddress,LocalPort,State,OwningProcess
```

### サーバー自身からのアクセス確認

```powershell
Invoke-WebRequest http://127.0.0.1:5098/ -UseBasicParsing
```

### LANアドレスからのアクセス確認

```powershell
Invoke-WebRequest http://192.168.130.10:5098/ -UseBasicParsing
```

サーバー自身から正常にアクセスできるにもかかわらず、他の端末から接続できない場合は、Windowsファイアウォールやネットワーク設定を確認してください。

## 11. 重要な運用上の原則

- 本番DBは `Data\chat.db` に保持する。
- 本番DBを開発環境のDBで上書きしない。
- 通常のメンバー追加でサービスを停止しない。
- メンバー追加には `/api/users` のPOST APIを使用する。
- ソースコードの変更は原則として開発PCで行う。
- GitHubをソースコードの管理元とする。
- 本番環境ではPublish済みファイルを実行する。
- 本番更新ではステージング発行とバックアップを行う。
- 更新前のPublishとDBバックアップは動作確認が終わるまで保持する。
- 日時表示は日本時間に統一する。
