# Markdown保存ツール (MdSave)

OpenCode Desktop などでマウス選択した文章を、グローバルショートカット1発で
指定フォルダへ Markdown (.md) ファイルとして保存する Windows 常駐ツール。
完全ローカル動作・ネットワーク通信なし・管理者権限不要。

> **リリース状態: Release Candidate**
>
> | 項目 | 状態 |
> |---|---|
> | 実装 | 完了候補 |
> | x64 ビルド / ARM64 ビルド | 成功（同一ソース・同一仕様） |
> | Ox開発検証（単体テスト・スパイク・x64実機・パッケージ検証） | 実施済み |
> | x64 Owner受入 | **RC2: FAIL / RC3: 個別記録未反映** |
> | ARM64 Owner受入 | **RC2: NOT RUN / RC3: 個別記録未反映** |
> | x64／ARM64 同等性 | **未受入** |
>
> 2026-09-19 に Owner から実機受け入れ済みとの報告あり。対象端末・各項目の結果は
> このリポジトリには未記録のため、x64／ARM64 の個別判定には反映していない。
> 受入検証は [docs/ACCEPTANCE_TEST.md](docs/ACCEPTANCE_TEST.md) に沿って
> 両アーキテクチャで実施し、すべて PASS となった時点で「x64とARM64で同等に
> 利用可能」と判定する。

## 目的

「選択 → コピー → エディタ起動 → 新規ファイル → 貼り付け → 名前入力 → 保存」という
手作業を、「選択 → ショートカット → ファイル名入力 → 保存」に置き換える。

## インストール（配布パッケージ）

配布物は `dist\MdSave-RC3-win.zip`（中身は `dist\package\`）。**x64 版と ARM64 版の
両方を同梱**しており、Owner がアーキテクチャを選ぶ必要はない。

1. zip を展開する
2. `install.cmd` をダブルクリック（管理者権限不要）
   - Windows のネイティブ アーキテクチャを自動判定（レジストリ値のため
     エミュレーション下でも正しく判定）
   - 一致する版だけを `%LOCALAPPDATA%\Programs\MdSave\MdSave.exe` へ配置
   - HKCU Run へ**配置した exe のパス**を自働起動登録
   - `install-log.txt` に選択結果を記録
   - ARM64 Windows で x64 版へ勝手にフォールバックすることはない
     （明示指定したい場合のみ `install.cmd x64` / `install.cmd arm64`）

## 配置されたアーキテクチャの確認

- パッケージ同梱の `check-arch.cmd` を実行 →
  「Result : x64 (AMD64) native binary」または「Result : ARM64 native binary」と表示
- 標準手段での確認例（PowerShell）:

```powershell
$b = [IO.File]::ReadAllBytes("$env:LOCALAPPDATA\Programs\MdSave\MdSave.exe")
$pe = [BitConverter]::ToInt32($b, 0x3C)
"Machine=0x{0:X4}" -f [BitConverter]::ToUInt16($b, $pe + 4)
# 0x8664 = x64 / 0xAA64 = ARM64
```

- `install-log.txt`（配置先フォルダ内）にも native-os と selected を記録

## 初回起動

初回のみ保存先フォルダを選択するダイアログが出る。
キャンセルした場合は保存先未設定のままトレイに常駐し、次に保存を試みたとき、
またはトレイメニューの「保存先…」で再度選べる（勝手にデスクトップ等を設定しない）。

## 基本操作

1. （任意）保存用ファイル名をどこかでコピーしておく
2. OpenCode Desktop 等で保存したい文章をマウス選択
3. `Ctrl+M` を押す（初期値。使えない環境では `Ctrl+Alt+M` に自動切替し一度だけ通知）
4. カーソル付近に小窓が出る。ファイル名を入力、または「ペースト」で
   **ホットキー押下時点の元クリップボード内容**をファイル名に入れる
5. 「保存」（Enter でも可）

- 保存成功時は通知なしで小窓が消える
- Esc または右上の × で保存せず閉じる（トレイ常駐とホットキーは継続）
- 小窓は Windows 標準のタイトルバーをドラッグして移動できる。次回は新しいマウスポインター位置へ表示する
- 元クリップボードの内容（プレーンテキストは確実、画像/HTML/RTF/ファイルコピーは
  ベストエフォート）はコピー前の状態へ復元される
- 同名ファイルがある場合は「置き換える / 名前を変更 / 両方保持」を出す
  - キャンセルは確認画面右上の × または Esc
  - 両方保持は Windows 準拠の `名前 (2).md` 方式（最小の未使用番号）
- 入力末尾の `.md` / `.MD` / `.md.md` は自動的に小文字 `.md` 1個へ正規化される
  （途中の .md は変更しない: `report.md.backup → report.md.backup.md`）
- ファイル名1要素の上限は保存先が属するボリュームの Windows API 値を使う（取得できない場合は255文字）。
  `.md`を含む正規化後のUTF-16文字数で判定し、上限超過時は入力を保持して保存しない。

## 保存先の変更

- トレイアイコン右クリック → 「保存先…」
- 小窓右下の「保存先…」

どちらも選択したフォルダを永続保存する。キャンセル時は以前の設定を維持。

## ショートカットの変更

トレイアイコン右クリック → 「ショートカット…」→ 実際にキーを押して OK。
Ctrl / Alt / Win のいずれかを含む組み合わせのみ登録できる。
登録できない組み合わせはエラー表示になり、以前のショートカットは維持される。

## 終了

トレイアイコン右クリック → 「終了」。ホットキーを解除して終了する。
次回 Windows ログイン時には再び自動起動する。

## 自動起動の仕組み

`HKCU\Software\Microsoft\Windows\CurrentVersion\Run` の値 `MdSave` に
exe のフルパスを登録する（ユーザー権限のみ）。ログイン時にトレイへ常駐する。
パスは `install.cmd` が `%LOCALAPPDATA%\Programs\MdSave\` に固定するため、
ダウンロードフォルダから exe を移動しても壊れない。

## アンインストール

パッケージ同梱の `uninstall.cmd` を実行。以下をすべて削除する:

- 実行中プロセスの強制終了
- HKCU Run の自働起動登録
- 設定フォルダ `%APPDATA%\MdSave`
- インストール済みファイル `%LOCALAPPDATA%\Programs\MdSave`（フォルダごと）

取得済み・保存済みの Markdown ファイル本体には触れない。x64 / ARM64 で操作は同一。

## 対応アーキテクチャ

| アーキ | 成果物 | 証拠レベル |
|---|---|---|
| x64 | `package\win-x64\MdSave.exe`（PE: 0x8664 検証済み） | **Ox開発環境 (Windows 11 x64 実機) で動作検証済み**。Owner受入の個別記録は未反映 |
| ARM64 | `package\win-arm64\MdSave.exe`（PE: 0xAA64 検証済み） | クロスビルド＋PEヘッダ検証のみ。Owner受入の個別記録は未反映 |

両版とも同一ソース・同一仕様から生成。アーキテクチャによる機能差・UI差はない
（コード監査と PE 検証の記録は docs/ACCEPTANCE_TEST.md の Ox開発検証節を参照）。
ARM64 版の確認手順は [docs/ARM64-verification.md](docs/ARM64-verification.md)。

単一の自己完結シングルファイル exe（約50MB、.NET ランタイム同梱）。
EXE 以外のファイルなしの空フォルダでの起動を実機確認済み（x64 開発検証）。

## 既知の制約

- **管理者権限で起動されたアプリ**からは SendInput による Ctrl+C が効かない場合がある。
  その場合は短い「取得できませんでした」表示になる（本ツールは管理者権限を要求しない）
- **クリップボード復元の範囲**: プレーンテキスト (CF_UNICODETEXT) は必須保証。
  画像 (CF_DIB/DIBV5)、HTML Format、RTF、ファイルコピー (CF_HDROP) はベストエフォート
  （1形式16MBまで）。それ以外の独自形式・巨大形式・遅延レンダリング形式は保護対象外
- 選択テキストは通常の Ctrl+C でコピーできるアプリが対象（UI Automation による
  汎用選択解析は行わない）。コピー動作のないアプリでは取得に失敗する
- 取得失敗時は元クリップボードを保持したまま短いエラーを表示し、ファイルは作らない
- UI Automation / OpenCode Desktop 固有解析 / AI 加工 / 履歴 / クラウド機能は意図的に持たない
- 常駐メモリは自己完結 exe のため実測でおよそ 100〜120MB（フレームワーク依存ビルドなら
  数十MBに削減可能。要 .NET Desktop Runtime 10）

## プライバシー

選択文章・クリップボード内容・履歴を外部送信しない。ネットワーク通信・テレメトリなし。
ログにもこれらを書き込まない。設定ファイルには保存先とホットキーのみを保存する。

## ライセンス

自己完結型 EXE に含まれる .NET コンポーネントのライセンスと第三者通知は
[third_party/dotnet](third_party/dotnet/README.md) に記載し、配布ZIPにも同梱する。
MdSave 自体のソースコードについては、現時点で再利用・改変・再配布を許可する
ライセンスを設定していない。

## 開発

- ビルド＋パッケージ組立: `build.cmd` → `dist\package\` と `dist\MdSave-RC3-win.zip`
- 単体テスト: `dotnet test tests\MdSave.Tests`
- 技術スパイク: `dotnet run --project spike\MdSpike`（クリップボード取得・復元 7 シナリオ）
- 技術詳細・設計判断・作業記録: [WORKLOG.md](WORKLOG.md)
- 受入チェックリスト: [docs/ACCEPTANCE_TEST.md](docs/ACCEPTANCE_TEST.md)
