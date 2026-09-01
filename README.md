# CompanyChat

社内向けの簡易チャットシステムです。

ASP.NET Core + SignalR + Entity Framework Core + SQLite を使用して構成されています。

## 1. システム概要

### サーバー

* ASP.NET Core
* .NET 8
* Entity Framework Core
* SQLite
* SignalR
* Windows Service

### フロントエンド

* React
* TypeScript
* Vite

### 本番環境

サーバー上で Windows Service として稼働します。

```text
サービス名：CompanyChat
実行ファイル：C:\Apps\CompanyChat\publish\Server.exe
ポート：5098
```

ブラウザから以下でアクセスします。

```text
http://192.168.130.10:5098/
```

## 2. データベース

本番環境では以下のSQLiteデータベースを使用します。

```text
C:\Apps\CompanyChat\Data\chat.db
```

開発環境と本番環境でデータベースの場所を混同しないよう注意してください。

本番環境では `publish` フォルダ内の `chat.db` を直接編集するのではなく、設定されているデータベースの場所を確認してから作業してください。

## 3. メンバー管理

現在、メンバー一覧はSQLiteの `Users` テーブルで管理しています。

APIを使用してメンバーを追加できます。

### 3-1. 現在のメンバーを確認する

サーバー上、またはネットワーク上のPCからPowerShellで以下を実行します。

```powershell
Invoke-RestMethod "http://192.168.130.10:5098/api/users" |
    Format-Table Id,Name
```

例えば、

```text
id name
-- ----
 1 押柄
 2 市場
 3 熊谷
 4 新山
 5 神田
```

のように表示されます。

### 3-2. メンバーを追加する

`POST /api/users` を使用します。

例えば「山田」を追加する場合：

```powershell
Invoke-RestMethod `
    -Uri "http://192.168.130.10:5098/api/users" `
    -Method Post `
    -ContentType "application/json" `
    -Body '{"name":"山田"}'
```

成功すると、追加されたユーザーが返ります。

```text
id name
-- ----
 6 山田
```

### 3-3. 追加されたことを確認する

```powershell
Invoke-RestMethod "http://192.168.130.10:5098/api/users" |
    Format-Table Id,Name
```

一覧に追加したメンバーが表示されれば完了です。

### 3-4. 注意事項

メンバー追加は**CompanyChatサービスを停止する必要はありません**。

サービスが稼働している状態でAPIを実行してください。

```text
CompanyChat
    ↓
稼働中
    ↓
POST /api/users
    ↓
SQLiteのUsersテーブルへ追加
    ↓
新しいメンバーが登録される
```

したがって、通常のメンバー追加のためにサービスを停止したり、`chat.db` を直接編集したりする必要はありません。

## 4. メンバー追加APIの実装

メンバー追加処理は以下のControllerで実装されています。

```text
Server/Controllers/UsersController.cs
```

GETについては次の処理でユーザー一覧を取得します。

```csharp
[HttpGet]
public async Task<IActionResult> GetUsers()
{
    var users = await _db.Users
        .OrderBy(u => u.Id)
        .ToListAsync();

    return Ok(users);
}
```

メンバー追加にはPOST処理を追加しています。

```csharp
[HttpPost]
public async Task<IActionResult> AddUser([FromBody] User user)
{
    if (string.IsNullOrWhiteSpace(user.Name))
    {
        return BadRequest("名前を入力してください。");
    }

    var newUser = new User
    {
        Name = user.Name.Trim()
    };

    _db.Users.Add(newUser);
    await _db.SaveChangesAsync();

    return Ok(newUser);
}
```

このAPIによって、

```text
POST /api/users
```

に

```json
{
  "name": "山田"
}
```

を送ると、`Users` テーブルに新しいユーザーが登録されます。


サービス停止後、管理者Poershellにて
 $json = '{"name":"任意"}'
>> $body = [System.Text.Encoding]::UTF8.GetBytes($json)
>>
>> Invoke-RestMethod `
>>     -Uri "http://127.0.0.1:5098/api/users" `
>>     -Method Post `
>>     -ContentType "application/json; charset=utf-8" `
>>     -Body $body



## 5. メンバー追加時の注意

### 同じ名前の登録

現在の実装では、同じ名前を登録することを防止していません。

例えば、

```text
山田
山田
```

のように同名ユーザーを複数登録できます。

必要になった場合は、後から重複チェックを追加します。

### 名前の変更

現在はメンバー追加APIを中心とした構成です。

既存メンバーの名前変更や削除を行う場合は、ControllerにそれぞれAPIを追加する必要があります。

SQLiteの `chat.db` を直接編集する方法は、通常のメンテナンス方法としては推奨しません。

## 6. データベース初期化

初回起動時には、

```text
Server/Data/DbInitializer.cs
```

によってデータベースの初期化が行われます。

初期メンバーはこのファイルに記述されています。

```csharp
if (!await db.Users.AnyAsync())
{
    db.Users.AddRange(
        new User { Name = "押柄" },
        new User { Name = "市場" },
        new User { Name = "熊谷" },
        new User { Name = "新山" }
    );

    await db.SaveChangesAsync();
}
```

ただし、**本番稼働後にメンバーを追加する場合は、このファイルを変更する必要はありません。**

APIから追加してください。

## 7. 本番環境の更新

開発PCで変更した場合はGitにコミットしてGitHubへPushします。

本番サーバーでは変更をPullした後、必要に応じてPublishを更新します。

基本的な流れ：

```text
開発PC
  ↓
ソースコード修正
  ↓
ビルド・動作確認
  ↓
git commit
  ↓
git push
  ↓
本番サーバー
  ↓
git pull
  ↓
publish更新
  ↓
CompanyChatサービス再起動
```

設定ファイルや本番用DBについては、開発環境と本番環境を混同しないよう注意してください。

## 8. CompanyChatサービスの操作

サービス停止：

```powershell
Stop-Service CompanyChat
```

サービス開始：

```powershell
Start-Service CompanyChat
```

状態確認：

```powershell
Get-Service CompanyChat
```

5098番ポートの確認：

```powershell
Get-NetTCPConnection -State Listen |
    Where-Object {$_.LocalPort -eq 5098} |
    Format-Table LocalAddress,LocalPort,State,OwningProcess
```

正常なら、

```text
0.0.0.0    5098    Listen
```

となります。

## 9. 障害時の基本確認

### サービスが動いているか

```powershell
Get-Service CompanyChat
```

### プロセスが存在するか

```powershell
Get-Process Server
```

### 5098番ポートがListenしているか

```powershell
Get-NetTCPConnection -State Listen |
    Where-Object {$_.LocalPort -eq 5098}
```

### サーバー自身からアクセスできるか

```powershell
Invoke-WebRequest http://127.0.0.1:5098/ -UseBasicParsing
```

`StatusCode : 200` なら、CompanyChatのWebサーバーは正常に応答しています。

### LANアドレスからアクセスできるか

```powershell
Invoke-WebRequest http://192.168.130.10:5098/ -UseBasicParsing
```

ここまで正常で別PCから接続できない場合は、Windowsファイアウォールやネットワーク側を確認します。

## 10. 重要な運用上の原則

* 通常のメンバー追加でサービスを停止しない
* メンバー追加は `/api/users` のPOST APIを使用する
* 本番の `chat.db` を直接編集しない
* 本番環境のDBを開発環境のDBで上書きしない
* ソースコード変更は原則として開発PCで行う
* 本番サーバーではPublish済みファイルを使用する
* 本番環境では5098番ポートを使用する
* サービスの状態と5098番ポートのListen状態を障害時の最初の確認項目とする
