<p align="center"><img src="docs/banner.svg" alt="PromptPad。日本語でプロンプトを書くための、Windows 専用の小さなエディター" width="100%"></p>

<p align="center"><b>Windows 11 (x64) 専用</b> · <a href="README.en.md">English</a></p>

PromptPad は、GitHub Copilot、Claude Code、Codex などのコーディングエージェントに渡すプロンプトを、日本語で落ち着いて書くための小さなエディターです。

## なぜ作ったか

日本語でプロンプトを書いていると、コーディングエージェントの入力欄はなぜか FEP の反応が遅くなったり、変換確定の Enter で書きかけのまま送信されたりします。これがめちゃくちゃだるい。

だから結局いつもメモ帳で書いていました。でもメモ帳はタブが無限に増えていくし、スクリーンショットやファイルは結局チャット側にもう一度貼らないといけない。面倒です。

PromptPad は、その「メモ帳で下書き」をそのまま置き換えるためのアプリです。

- Enter は常に改行です。何も送信しません。送信はエージェント側で自分で行います。
- タブはありません。下書きは 1 つだけで、自動保存されます。過去のプロンプトは履歴から検索できます。
- スクリーンショットやファイルを、プロンプトと一緒に添付できます。**コピー** を押すと、テキストと添付をクリップボードに入れます。テキストと画像 1 枚なら 1 回の貼り付けで渡せます。それ以外の組み合わせは 2 回に分けて貼ります。
- `Ctrl+Alt+P` でどこからでもすぐ開けます。

## 特長

- IME に完全対応したプレーンテキストエディター。
- 貼り付け、ドラッグ アンド ドロップ、ファイル選択で添付できます。
- 下書きは自動保存され、Windows DPAPI で暗号化されます。
- 最近のプロンプトを 30 日間保持し、検索できます。
- 日本語と英語の UI。
- ネットワーク通信やテレメトリはありません。

## インストール

### Microsoft Store（推奨）

[Microsoft Store から PromptPad をインストール](https://apps.microsoft.com/detail/9P44V0BJPDGD)できます。Store 版のパッケージは Microsoft Store が署名し、更新もストア経由で配信されます。

### GitHub Releases の単体 EXE

Microsoft Store を使えない場合は、単体 EXE を利用できます。

1. [最新リリース](https://github.com/TsuyoshiUshio/PromptPad/releases/latest) から `PromptPad.exe` と `PromptPad.exe.sha256` をダウンロードします。
2. ハッシュが一致することを確認します。

	```powershell
	(Get-FileHash .\PromptPad.exe -Algorithm SHA256).Hash
	Get-Content .\PromptPad.exe.sha256
	```

3. `PromptPad.exe` を実行します。.NET ランタイムも管理者権限も不要です。

単体 EXE にはコード署名がないため、Windows SmartScreen が警告を表示する場合があります。SmartScreen やウイルス対策は有効のままにしてください。

## 使い方

どのアプリからでも `Ctrl+Alt+P` で PromptPad を開けます。ショートカットは **設定** で変更できます。

| キー | 動作 |
|---|---|
| `Enter` | 改行。コピーや送信は行いません。 |
| `Ctrl+Shift+C` | プロンプトと添付をコピー |
| `Ctrl+V` | テキスト、スクリーンショット、ファイルを貼り付け |
| `Ctrl+O` | ファイルを添付 |
| `Ctrl+N` | 新規。今のプロンプトは履歴に移ります。 |
| `Ctrl+H` | 履歴の表示と非表示 |
| `Ctrl+クリック` | テキスト中の `http`・`https` の URL を既定のブラウザーで開く |
| `Esc` | 履歴を閉じる |

### コピーでクリップボードに入るもの

GitHub Copilot アプリなどの Chromium ベースのアプリは、一部の組み合わせしか受け付けません。検証結果は [docs/SPIKE.md](docs/SPIKE.md) にあります。

| プロンプトの内容 | 1 回の貼り付けで入るもの |
|---|---|
| テキストのみ | テキスト |
| テキストと画像 1 枚 | テキストと画像 |
| 画像のみ、またはファイルのみ | すべての添付 |
| テキストと複数の添付、またはテキストとファイル | テキスト。続けて **添付をコピー** を押し、もう一度貼り付けます。 |

コピーしてもエディターは消えません。終わったら **新規** を使います。

### 履歴

コピーしたプロンプトと、**新規** で片付けたプロンプトが履歴に入ります。検索は本文のどこにでも一致し、日本語も使えます。1 件ずつ復元、コピー、削除できるほか、すべて消去もできます。復元で別の下書きが置き換わる場合は確認が表示され、今の下書きは履歴に保存されます。

### 設定

- グローバル ショートカット。既定は `Ctrl+Alt+P` です。ほかのアプリが使用中の場合はエラーを表示し、PromptPad はそのまま動きます。
- 履歴の保持期間。既定は 30 日です。
- ストレージの上限。既定は 500 MB です。古い履歴から削除され、今の下書きは削除されません。
- 言語。システム既定、English、日本語から選びます。変更は再起動後に反映されます。

## セキュリティとプライバシー

- プロンプト、添付、ファイル名は、現在の Windows ユーザーの DPAPI で暗号化して保存されます。
- コピー時に、クリップボード履歴 (Win+V) とクラウド同期から除外する Windows の形式を付けます。ただし、同じ PC のほかのアプリはクリップボードを読めます。
- ファイルを貼り付けるには、Windows が実ファイルを必要とします。PromptPad は暗号化しないコピーをデータ フォルダー内の `exports` に書き出します。保持するのは新しい 2 回分までで、それぞれ 30 分後に削除します。PromptPad を閉じるときは、クリップボード上にあるもの以外をすべて削除します。
- DPAPI は、同じ Windows ユーザーで動くマルウェアからは保護しません。
- 削除したファイルの完全消去は行いません。

[プライバシーポリシー](PRIVACY.md#日本語)に、データの取り扱いと削除方法を記載しています。脅威モデルの詳細は [docs/THREAT-MODEL.md](docs/THREAT-MODEL.md) にあります。

## すべてのデータの削除

Store 版は **設定** > **アプリ** > **インストールされているアプリ** でアンインストールします。Windows は `%LOCALAPPDATA%\Packages\<PackageFamilyName>\LocalCache\PromptPad` のデータも削除します。単体 EXE 版とはデータを共有しません。

単体 EXE 版のデータは次の手順で削除します。

1. PromptPad を閉じます。
2. 次のフォルダーを削除します。

	```powershell
	Remove-Item "$env:LOCALAPPDATA\PromptPad" -Recurse -Force
	Remove-Item "$env:TEMP\.net\PromptPad" -Recurse -Force
	```

3. `PromptPad.exe` を削除します。

2 つ目のフォルダーには、単一ファイル実行ファイルが起動時に展開する WPF のネイティブ DLL が入っています。ユーザーのデータは含まれません。

## パフォーマンス

公開した単一ファイル実行ファイルでの測定値です。基準マシンは AMD EPYC 7763、メモリ 128 GB、Windows 11 Enterprise ビルド 26300 です。

| 項目 | 目標 | 測定値 |
|---|---|---|
| コールド起動 (ビルド後の初回) | 1 秒 | 1.46 秒 (未達) |
| 起動 (ファイル キャッシュあり) | 1 秒 | 667〜734 ms (5 回) |
| 起動 (展開キャッシュ削除後) | 1 秒 | 673〜779 ms |
| グローバル ショートカットでの表示 | 200 ms | 3〜19 ms (8 回) |
| 2 回目の起動が引き渡して終了 | | 379 ms |
| アイドル CPU、最小化、30 秒 | ほぼ 0 | 0 ms |
| アイドル CPU、フォーカスあり、30 秒 | ほぼ 0 | 125 ms (メモ帳は 0 ms) |
| ワーキング セット | | 118 MB |
| 実行ファイルのサイズ | | 148 MB |

2 項目が目標に届いていません。初回起動が遅いのは、148 MB のファイルをディスクから読むためと推測しています。フォーカス時のアイドル CPU は、テキスト カーソルの点滅によるものと推測しています。

## ビルドとテスト

Windows x64 と、[global.json](global.json) に書かれたバージョンの .NET SDK が必要です。

```powershell
dotnet test PromptPad.slnx
dotnet publish src/PromptPad -c Release -r win-x64 -p:PublishSingleFile=true -o publish
```

`publish\PromptPad.exe` がリリース成果物です。

ロゴは [src/PromptPad/Logo.xaml](src/PromptPad/Logo.xaml) に定義しています。ロゴを変えたら、次のコマンドで `PromptPad.ico` と `packaging\Assets` の PNG を作り直します。バナー ([docs/banner.svg](docs/banner.svg)) は手で合わせます。

```powershell
pwsh -STA -File tools\make-icon.ps1
```

### Microsoft Store 向け MSIX

1. Windows SDK をインストールします。
2. Partner Center の **製品 ID (Product identity)** を開きます。[`packaging\AppxManifest.xml`](packaging/AppxManifest.xml) の開発用の値 `Name`、`Publisher`、`PublisherDisplayName` を、表示された値に置き換えます。
3. 上の `dotnet publish` を実行し、MSIX を作成します。パッケージのバージョンは `1.0.0.0` になります。

	```powershell
	pwsh -File tools\make-msix.ps1 -Version 1.0.0
	```

4. `artifacts\PromptPad-1.0.0-x64.msix` を Partner Center の提出画面にアップロードします。署名は Microsoft Store が行います。

タグのビルドでは、署名していない MSIX を GitHub Actions の `PromptPad-MSIX` 成果物に保存します。GitHub Releases には従来どおり EXE とチェックサムを公開します。Store 版は Microsoft Store が更新します。PromptPad 自体に更新機能はありません。

## リリース

`v1.0.1` のようなタグをプッシュします。[リリース ワークフロー](.github/workflows/release.yml) がテスト、発行、SHA-256 ファイルの作成、GitHub リリースの作成を行います。

実行ファイルには .NET ランタイムが含まれています。.NET 10 のセキュリティ修正が出たら、`global.json` を修正済みの SDK に更新し、新しいタグをプッシュします。新しい SDK については Dependabot がプル リクエストを作成します。

GitHub Releases の単体 EXE にはまだコード署名がありません。ワークフローに署名ステップを入れる場所を用意してあります。

## 状態

[docs/PLAN.md](docs/PLAN.md) に、各受け入れ基準が自動テストで検証済み、実機で確認済み、手動確認待ちのどれかを記載しています。GitHub Copilot アプリへの貼り付け、実際の IME 入力、Win+V の履歴、ダーク モード、クリーンなマシンでの実行は確認待ちです。

設計メモは [docs/FRD.md](docs/FRD.md)、仕様全文は [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md) にあります。

## ライセンス

[MIT](LICENSE)
