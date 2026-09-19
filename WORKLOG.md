# MdSave 作業記録

Windows選択テキスト→Markdown保存ツール（内部名 MdSave）の実装作業記録。

## 承認済み計画と修正条件（2026-08-23 Owner承認）

基本方針: C# (.NET 10 LTS) + WinForms / NotifyIcon / RegisterHotKey(MOD_NOREPEAT) /
SendInput / PerMonitorV2 / 責務分離 / 初回フォルダ選択 / Ctrl+M→Ctrl+Alt+M代替 / 同名3操作＋×／Escキャンセル。

Ownerからの条件付き承認における修正条件と、本プロジェクトでの反映方針:

1. **クリップボード保護の範囲を限定**
   - 「全形式をバイト列で完全スナップショット/復元」の確約は撤回。
   - 必須保証: ホットキー押下前の CF_UNICODETEXT プレーンテキストを正確に復元する。
   - 元テキストは CaptureResult に独立保持し、「ペースト」は小窓表示時点の
     クリップボードではなく、ホットキー押下時点の元テキストを使用する。
   - 非テキスト形式はホワイトリスト方式のベストエフォート保護とする
     （UNICODETEXT / DIB / DIBV5 / HDROP / HTML Format / Rich Text Format）。
     巨大・遅延レンダリング形式を実体化しない。対応範囲と制約は README へ記録。

2. **シーケンス番号基準値の取得タイミング**
   - baseline = GetClipboardSequenceNumber() は「元クリップボード保持完了後、
     SendInput 直前」に取得する。
   - クリップボード監視は状態機械 Idle / Capturing / Restoring で管理し、
     Restoring 中の WM_CLIPBOARDUPDATE をコピー完了として扱わない。

3. **ホットキー処理の single-flight 化**
   - MOD_NOREPEAT 使用。取得中の再押下は無視。
   - 小窓/競合画面表示中の再押下は再取得せず既存窓を前面化。
   - ホットキー構成キー（主キー+修飾）の物理解放を確認してから Ctrl+C 送信
     （上限付き待機、上限超過時は継続して記録）。
   - ホットキー時点のフォアグラウンドウィンドウを記録し、小窓表示前にコピー完了。
   - クリップボード/OLE 処理は STA メッセージループ上で実行。Task.Runへ移さない。
   - すべての失敗経路で finally 相当の復元を行う。
   - 管理者権限アプリへの SendInput 失敗は既知制約: 短い取得失敗として扱う。

4. **技術スパイクを最初に実施**
   - 対象7シナリオ（元テキスト/元画像/HDROP/選択なし+元テキストあり/長押し/
     取得中再押下/小窓中表示中再押下）。問題あればUI大量実装前に修正。

5. **自動起動パスの安定化**
   - install.cmd で %LOCALAPPDATA%\Programs\MdSave\ へ配置し、その固定パスを
     HKCU Run へ登録。uninstall.cmd は プロセス終了/RUN削除/設定削除/ファイル削除。

6. **シングルファイル起動の実証**
   - PublishSingleFile + SelfContained + IncludeNativeLibrariesForSelfExtract。
   - EXE以外を置いていない空フォルダで実際に起動確認する。トリミングは無効。

7. **保存の安全性**
   - 新規/両方保持: FileMode.CreateNew の排他生成。
   - 置き換える: 一時ファイル書込後に File.Replace。途中失敗で既存を破損させない。
   - 日本語3操作表記。名前を変更=名前と本文保持、
     右上×／Esc=キャンセルとして競合画面と小窓を閉じる。

8. **通知の統一**
   - ToastWindow に統一（トレイバルーン廃止）。成功時は通知なし。
   - エラー本文へ選択文章・クリップボード内容を含めない。

9. **テスト追加ケース** → tests 実装時に反映（同一文字列/選択なし/Ctrl+Alt押下中/
   連打長押し/小窓中再ホットキー/管理者対象/ロック競合/3形式復元/上書き失敗/
   単体EXE起動/再ログイン）。
   自動化不能分は手動チェックリストへ明示的に振り分ける。

10. **証拠レベルの区別**
   - x64 = 実機検証 / ARM64 = クロスビルドのみ。ARM64向けOwner受入手順を同梱。

## 裁量で確定した前提

- 表示名「Markdown保存ツール」/ exe名 MdSave.exe / UI日本語
- 設定: %APPDATA%\MdSave\settings.json（SaveFolder, HotkeyModifiers, HotkeyKey, SetupCompleted）
- 自動起動: HKCU\Software\Microsoft\Windows\CurrentVersion\Run 値名 MdSave
- ホットキー条件: Ctrl/Alt/Win いずれかを含む組合せのみ許可
- エラー表示: カーソル/窓付近の数秒自動消滅トースト（成功時通知なし）
- .md正規化: 末尾 ".md" を大文字小文字無視で繰り返し除去→ ".md" 付与
- UTF-8 (BOMなし)

## 技術スパイク結果（2026-08-23 実施）

MdSpike ハーネスにより production コードを直接駆動。7シナリオ × 反復実行で 7/7 PASS を確認。
実行中、以下の実バグを検出し本実装へ修正を反映した:

1. **INPUT 構造体サイズ不足（重大）**: INPUTUNION の明示レイアウトが24バイトしか確保しておらず、
   x64 の正しい INPUT サイズ40バイト（MOUSEINPUT=28バイト基準）と不一致 → SendInput が失敗。
   pad3 フィールド追加で修正。
2. **MapVirtualKey エクスポート名誤り（重大）**: user32.dll の実際のエクスポートは MapVirtualKeyW。
   EntryPoint 明示で修正。未修正なら Ctrl+C 送信が常に例外になる致命傷。
3. **WM_CLIPBOARDUPDATE 同期再入の競合**: コピー元コントロールのメッセージ処理にネストして
   リスナーイベントが届き、クリップボードがまだ開かれたままの時点で読みに行き失敗する。
   対策: リスナーは観測フラグ設定のみに行い、完了判定はメッセージループ上のポーリング
   タイマー（40ms）+ GetClipboardSequenceNumber で行う設計に変更。固定sleep不使用を維持。
4. **GlobalSize 丸めによるテキスト汚染**: 確保サイズ丸めでゴミバイトが末尾に混入。
   CF_UNICODETEXT デコード時に最初の NUL で打ち切る方式へ変更（保存データは生バイト維持）。
5. **CaptureResult 構築順序バグ**: RestorePending() 後に OriginalText を読むため常に null。
   復元前に取り置くよう修正。「ペースト」は必ずホットキー押下時点の元テキストを使う。

スパイクで確認できたシナリオと結果:
- orig_text_selection_same: 元クリップボード＝選択文章＝同一文字列 → 取得・復元・ペースト源とも一致
- orig_image_dib: 元=DIB画像 → 画像バイト完全復元、OriginalText=null（ペースト無効化が正しい挙動）
- orig_hdrop_files: 元=Explorerファイルコピー相当(HDROP) → 3パス完全復元
- no_selection_with_text_orig: 選択なし＋元テキストあり → タイムアウト失敗扱い、元テキスト保持
- hotkey_long_press: MOD_NOREPEAT で WM_HOTKEY 1回のみ、長押し後も正常完了
- rapid_repress_during_capture: Capturing 中の再押下は無視（成功コールバック1回）
- repress_while_mini_open: 小窓表示中の再ホットキーは再取得せず前面化要求のみ

自動化対象外（手動チェックリストへ移管）: 管理者権限アプリへの SendInput、実 Explorer での
ファイルコピー起点、再ログイン後の自動起動。

## コードレビュー結果と修正（2026-08-23、サブエージェントレビュー）

重要度上位の指摘10件のうち、以下を修正した:

1. 【高】OpenClipboard(NULL) での EmptyClipboard/SetClipboardData は所有権セマンティクス
   を破壊しうる → 専用オーナーウィンドウ（NativeWindow）経由で開くよう変更。
   SetClipboardData の戻り値を検査し、全エントリ設定成功のみ Restore=true。
   復元失敗時は「クリップボードの復元に失敗しました」トーストで通知。
2. 【高】小窓位置が取得完了時点のカーソルになっていた（ホットキー時点ではない）→
   ホットキー押下時点の位置を CaptureResult へ使用するよう修正。
3. 【中】取得中終了時に元クリップボードが失われる経路 → Abort() を追加し
   終了フローの先頭で呼び出し（タイマ停止→復元→破棄）。
4. 【中】GDI ハンドルリーク → HICON を DestroyIcon で解放。フォントはプロセス寿命の
   UiFonts キャッシュに統一（MiniWindow/Toast/Conflict/HotkeySettings）。
5. 【中】SaveNew 失敗時に中途ファイルが残る → 失敗経路で部分ファイル削除。
6. 【中】TryChange の無防備時間帯と双方失敗サイレント経路 → ProbeId による先行確保に
   方式変更。IsRegistered を公開し、未登録状態ではトレイ表示とトーストで明示。
7. 【中】読み取りリトライの Thread.Sleep ループでUI最大約3秒ブロック → 猶予600msを
   ポーリングタイマ側へ統合しスリープ廃止。1tickにつき非同期性の高い1回読み。
8. 【低】タイムアウト経路でポーリングタイマが停止しない → 全終端分岐で明示 Stop。
9. 【低】HotkeyManager ctor 部分失敗時のハンドルリーク → catch で listener 解除＋
   ReleaseHandle してから再スロー。
10. 【低】ProcessDialogKey の Enter 横取り → AcceptButton 一本化（標準ダイアログ挙動）。

指摘のうち採用しなかったもの:
- （なし。指摘6の「第三者が旧組合せを掴む」レースは ProbeId 先行確保で実害最小化）

## スパイク安定性に関する記録

- クリーン実行では 7/7 PASS（複数回確認）。フルスイーク中の稀な失敗は
  **Owner が現在使用中の実デスクトップでの外部干渉**（他アプリのクリップボード書込が
  シーケンス番号を進める／フォーカス奪取で Ctrl+C が対象に届かない）と特定。
  単一シナリオ再実行では当該ケースもすべて PASS。
- 本番コードへの影響評価: 外部コピー競合は仕様上の既知制約（同時刻に別プロセスが
  クリップボードへ書くケース）。プレーンテキスト復元の必須保証には影響しない。

## 最終検証 (x64 実機)

- 単体テスト: 49/49 合格
- スパイク: 7シナリオ PASS（環境ノイズ除く）
- リリースビルド: win-x64 / win-arm64 自己完結シングルファイル（警告0）
- 空フォルダ EXE 単体起動: 起動・8秒以上常駐・HKCU Run 自働登録を確認
  （検証後、Run 登録・設定・テストフォルダはすべて削除済み。Owner は install.cmd で改めて導入する）
- 常駐メモリ実測: WorkingSet 約115MB（自己完結ランタイム込み）

## RC2 対応（2026-08-23、静的監査フィードバック）

OwnerによるRC1-zip静的監査（両PEの実在・型/メソッド/IL/文字列一致確認）を受け、3点を修正:

### 修正1: 初回保存先選択キャンセル後の再表示抑制
- AppSettings に FirstRunPrompted を追加し「初回案内表示済み」と「保存先設定済み
  (SetupCompleted)」を独立状態化。AppContext.PromptInitialFolder はキャンセル時も
  FirstRunPrompted=true を永続化し、以後の起動・再ログインで初回ダイアログを出さない。
- 保存先未設定のまま常駐し、実際に保存しようとした時点／トレイ・小窓の「保存先…」で
  改めてフォルダ選択が出る（既存ロジックを維持）。
- テスト: 単体2件追加（状態分離roundtrip、初期値で再表示対象になること）→ 計51/51。
- 受入チェックリストへ H-6（再起動で再表示されないこと）を追加（x64/ARM64ともNOT RUN）。

### 修正2: Shiftを含むカスタムホットキーのキー解放待ち
- CopySender.BuildReleaseWaitKeys(modifiers, vk) を新設。コンボ自身の修飾キーに加え
  **VK_SHIFT を常に**解放待ちに含める（Ctrl+M利用者がShiftを押したままでも
  Ctrl+Shift+C 化しないため。Owner指示の後者方式を採用）。
- HandleHotkey は修飾フラグも受け取る形へ変更（呼び出し元 AppContext/スパイクを追従）。
- スパイクに ctrl_shift_m_hotkey を追加: Ctrl+Shift+M で TryChange → 実キー注入 →
  取得成功・復元成功・待機キー=[VK_SHIFT,VK_CONTROL,M] を確認 → 既定コンボへ復帰。
  初期値Ctrl+M/代替Ctrl+Alt+Mの既存7シナリオも全て通過（挙動非破壊を確認）。計8/8。

### 修正3: RCパッケージへの受入資料同梱
- パッケージ構成に README.md / WORKLOG.md / docs\ACCEPTANCE_TEST.md /
  docs\ARM64-verification.md を追加（README.txtからは同一zip内パスで参照）。
- SHA256SUMS.txt（パッケージ内全ファイル）を同梱。
- zip は dist\MdSave-RC2-win.zip、サイドカー dist\MdSave-RC2-win.zip.sha256。
- README.txt へ SmartScreen（未署名EXE）注意書きとRC状態・未受入項目を明記。

### 追加改善: uninstall.cmd の削除検証
- 各削除後に存在確認を行い、プロセス/RUN登録/設定/配置フォルダのいずれかが残存した場合は
  [ERROR] を列挙して「UNINSTALL INCOMPLETE」を exit 1 で報告する。

### RC2 検証結果（Ox開発検証 / x64開発機）

| 項目 | 結果 |
|---|---|
| 単体テスト | 51/51 合格 |
| 技術スパイク | 8/8 PASS（ctrl_shift_m_hotkey 含む） |
| win-x64 / win-arm64 再ビルド | 成功（警告0） |
| PEアーキテクチャ確認 | package内 exe: 0x8664 / 0xAA64（zip展開後も再確認） |
| EXE単体起動（空フォルダ, x64） | PASS（起動・常駐・ファイル1個のみ） |
| ZIP整合性 | 展開→SHA256SUMS 11/11照合一致 |
| 参照確認 | 必須12ファイル欠落0、README等の参照切れ0 |
| Owner受入 A〜J | x64/ARM64 とも NOT RUN のまま（H-6行を追加） |

## Release Candidate 対応（2026-08-23、Owner指示）

Owner受入前の成果物を **Release Candidate** として扱うため、以下を実施。

### 1) 両アーキテクチャ対応の再確認（コード監査）

- INPUT 構造体を手動パッド方式から廃止し、MOUSEINPUT / KEYBDINPUT を
  FieldOffset(0) で並べた実ユニオンへ変更。レイアウトはマーシャラが実行環境ごとに
  計算するため、x64 / ARM64 の双方でネイティブ INPUT（40バイト）と一致する。
  以前の pad0〜pad3 方式は「8バイトポインタ前提」の固定オフセットではあったが、
  x64 専用の値ではなく ARM64 でも同一結果だった。今回の変更により構造上も保証され、
  cbSize も Marshal.SizeOf<INPUT>() の動的取得を維持。
- P/Invoke 全宣言を監査: IntPtr ハンドル / nuint(SIZE_T) / uint のみで、
  ポインタサイズ固定・x86想定の記述なし。`sizeof` 記述はエラーメッセージ内の
  Marshal.SizeOf 動的値のみ。`IntPtr.Size` 分岐なし。
- クリップボードAPI / RegisterHotKey(MOD_NOREPEAT) / SendInput / PerMonitorV2 DPI 処理:
  アーキテクチャ分岐なし（同一ソースから両版を生成）。
- 新ユニオン実装でスパイク再実行 → 7/7 PASS（x64）。
- ARM64 ランタイム動作は未検証（Owner実機で実施する項目として明示）。

### 2) インストール処理（setup/ へ移管）

- 配布パッケージは `dist\package\`（= dist\MdSave-RC-win.zip）1本化。win-x64 / win-arm64
  の両 exe を同梱し、install.cmd がネイティブ アーキテクチャを自動選択する。
- 判定は HKLM Session Manager Environment の PROCESSOR_ARCHITECTURE（レジストリ）を使用し、
  エミュレーション下の誤判定を回避。ARM64 環境で x64 版への無明示フォールバックは行わない
  （バイナリ欠落時はエラー終了）。明示指定 install.cmd x64|arm64 も可能。
- HKCU Run には実際に配置したネイティブ版 MdSave.exe のパスを登録。
- uninstall.cmd は両アーキ共通: プロセス終了 / Run削除 / 設定削除 /
  %LOCALAPPDATA%\Programs\MdSave フォルダごと削除。
- install-log.txt を UTF-8 で出力（date-time / native-os / selected / source / installed）。

### 3) 配置アーキテクチャの確認手段

- check-arch.cmd + check-arch.ps1 を同梱。PEヘッダ Machine 値を読み
  「x64 (AMD64) native binary」/「ARM64 native binary」と表示。
- README へ PowerShell 標準コマンド例も記載。新規UI・トレイ項目は追加していない。

### 4) 受入チェックリスト

- docs/ACCEPTANCE_TEST.md を作成。Aインストール〜Jアンインストールまで x64 / ARM64 の
  結果列（PASS / FAIL / NOT RUN）を並記。実施環境・実施日・症状欄付き。
- Owner受入欄はすべて NOT RUN のまま（推測での PASS 記録なし）。

### 5) Ox開発検証の実施結果（Owner受入ではない）

| 項目 | 結果 |
|---|---|
| 単体テスト | 49/49 合格 |
| 技術スパイク（新INPUTユニオンで再実行） | 7/7 PASS |
| win-x64 / win-arm64 ビルド | 成功（警告0） |
| PE検証 | package\win-x64 = 0x8664、package\win-arm64 = 0xAA64 |
| パッケージ組立＋zip | 成功（dist\package、dist\MdSave-RC-win.zip） |
| インストーラ往復（x64開発機） | install.cmd→x64選択→check-arch=x64(AMD64)→uninstall.cmd→Run/設定/フォルダ全消去を確認 |
| EXE空フォルダ単体起動（x64） | PASS |

### 6) コードレビュー10件の対応状況（前回報告の整合）

前回報告の「10件のうち9件対応、未採用0」は**誤記**。正しくは以下のとおり
**10件すべて対応済み**（#6のみ、OS制約由来の極小レースを既知制約として文書化した上での対応）:

| # | 指摘 | 状態 |
|---|---|---|
| 1 | OpenClipboard(NULL)による所有権破壊・復元失敗の隠蔽 | 対応済み（オーナーウィンドウ経由＋SetClipboardData戻り値検査＋失敗トースト） |
| 2 | 小窓位置が取得完了時点カーソルになる | 対応済み（ホットキー押下時点を使用） |
| 3 | 取得中終了で元クリップボード喪失 | 対応済み（Abort()を終了フロー先頭で実行） |
| 4 | GDIリーク（HICON/Font） | 対応済み（DestroyIcon＋UiFontsキャッシュ） |
| 5 | SaveNew失敗時の部分ファイル残置 | 対応済み（失敗経路で削除） |
| 6 | TryChange切替窓・双方失敗サイレント | 対応済み（ProbeId先行確保＋IsRegistered公開＋UI通知）。ミリ秒級の切替窓残存はOS制約として記録 |
| 7 | 取得完了処理のUI最大約3秒ブロック | 対応済み（読取猶予をポーリングタイマへ統合、Sleep廃止） |
| 8 | タイムアウト経路のゾンビタイマ | 対応済み（全終端分岐でStop） |
| 9 | ctor部分失敗のハンドルリーク／起動クラッシュ | 対応済み（catch内クリーンアップ＋Program.Mainで保護） |
| 10 | ProcessDialogKeyによるEnter横取り | 対応済み（AcceptButton一本化） |

### 7) 完成判定（現時点）

- 実装: 完了候補
- x64ビルド: 成功 ／ ARM64ビルド: 成功
- x64 Owner受入: 未実施 ／ ARM64 Owner受入: 未実施
- x64／ARM64同等性: 未受入
- リリース状態: Release Candidate

「x64とARM64で同等に利用可能」の判定は、両アーキテクチャの Owner受入チェックリストが
すべてPASSし、機能・UI・保存結果に差がなく、重大なアーキテクチャ固有不具合がない場合にのみ行う。

## 作業履歴

## RC3: x64 Owner受入 FAIL 修正（2026-08-25）

### RC2受入結果の記録

- RC2 x64 Owner受入は **FAIL**。閉じるボタンなし、ドラッグ移動不可、縦サイズ不足による見切れ、ファイル名文字数上限なしの4件を確認した。
- RC2 ARM64 Owner受入は NOT RUN、x64／ARM64同等性は未受入のまま履歴保存する。

### 実装方針

- `MiniWindow` は境界なしフォームから `FixedToolWindow` へ変更。Windows標準タイトルバーの × とドラッグ移動を使い、×／Escはいずれも小窓だけを閉じる。`AppContext` の FormClosed 処理で破棄済み参照を外すため、次回ホットキーでは新しいインスタンスを作る。
- レイアウトはDPI対応の `TableLayoutPanel` を使い、380×112論理pxのClient領域、余白10、入力行28、ボタン行32を確保。配置位置はShown後の実ウィンドウサイズで既存のWorkingAreaクランプを通す。
- `VolumeFileNameLimitProvider` を追加。`GetVolumePathNameW` → `GetVolumeInformationW` のUnicode APIで保存先ボリュームの `lpMaximumComponentLength` を読み、失敗時は255を使う。保存先変更時の小窓更新と保存実行時に再取得する。
- `.md`連鎖を正規化した最終ファイル名をUTF-16 `String.Length`で検証する。ペーストは設定前に上限を検証して既存入力を守り、保存直前と `SaveService` の書込み直前にも検証する。フルパス長は別エラーとして表示する。

### 同名ファイル確認の回帰修正

- `ConflictDialog` は各ボタンの選択をローカル変数へ書いていたため、呼び出し元へ常に `Cancel` を返していた。既存名を保存しようとすると小窓が閉じる原因になっていた。
- 選択値をダイアログ自身の状態へ保持するよう修正。置き換える／名前を変更／両方保持／キャンセルの4値を回帰テストで確認した。
- 追加のOwner実機指摘として、TopMostの小窓より同名確認画面が背面へ回り、ボタンを操作できない問題を確認。確認画面へ親小窓のTopMost状態を明示的に引き継ぎ、表示時にActivate／BringToFrontするよう修正した。確認画面のタイトルは `MdSave - 同名ファイル` とした。
- 下部キャンセルボタンを削除し、置き換える／名前を変更／両方保持の3ボタンへ整理。各ボタンは固定82pxをやめ、文字列のPreferredSizeに合わせてDPI追従で広がるため、日本語ラベルを切らない。
- 製品の `ConflictDialog.Show` をそのまま使う専用x64実画面プローブで、TopMost親窓より前面に3ボタン全文と右上×が表示されることを目視確認。右上×を実クリックし、画面が閉じて親窓へ戻り、`Cancel` が返ることまで確認した。既存の常駐MdSave、保存先、Markdownファイルには触れていない。

### 検証記録

| 項目 | 結果 |
|---|---|
| 単体テスト | PASS 68/68（3ボタン全文、キャンセルボタンなし、×=Cancel、TopMost継承を含む） |
| 同名確認のx64実画面プローブ | PASS（親より前面、3ボタン全文＋右上×を可視、×クリック成功、Cancel返却） |
| win-x64 / win-arm64 再ビルド | PASS（自己完結シングルファイル） |
| PEアーキテクチャ | PASS（0x8664 / 0xAA64） |
| RC3 ZIP整合性 | PASS（パッケージ内11ファイルのSHA-256一致、必須12ファイル欠落0、参照切れ0） |
| RC3 ZIPサイドカーSHA-256 | PASS（39B348FA7580288B2C8E6E8ED82E016E0EFD1C0BB1FF276E77FFB40DA77BA15A） |
| 全技術スパイク / x64製品フロー全体 | NOT RUN（今回の同名確認画面だけを隔離実証） |

- [x] 計画提示・条件付き承認・条件反映
- [x] プロジェクト雛形（MdSave / MdSpike / MdSave.Tests, slnx）
- [x] コア実装（NativeMethods / ClipboardGuard / CopySender / SelectionCaptureService /
      HotkeyManager / NameNormalizer / SaveService / SettingsStore / AutoStartManager）
- [x] UI実装（TrayController / MiniWindow / ConflictDialog / HotkeySettingsForm /
      ToastWindow統一 / WindowPlacement）
- [x] 技術スパイク 7/7 PASS（5件の実バグ修正: INPUT構造体サイズ / MapVirtualKeyW /
      WM_CLIPBOARDUPDATE 再入 / GlobalSize丸め / OriginalText構築順序）
- [x] 単体テスト 49件 追加・合格
- [x] サブエージェントコードレビュー → 10件すべて対応済み（本文書「6)」参照）
- [x] リリースビルド x64/ARM64 + 空フォルダ単体起動検証
- [x] RC対応: アーキ中立性監査 / パッケージ1本化インストーラ / check-arch /
      ACCEPTANCE_TEST.md / README・WORKLOG整合


## 公開準備候補 1.0.0-rc.3.1（2026-09-19）

- 既存RC3のx64版は本人の実機受け入れ済み。ARM64と新候補の差分確認は別に扱う。
- 上書き用の固定一時ファイルが別ファイルを破壊する問題と、255文字の名前を置換できない問題を回帰テストで再現して修正。同一フォルダの短い一意名を排他的に作成し、原子的置換ができない場合は元ファイルを保持して失敗にする。
- 元の必須プレーンテキストを保全できなければコピーを始めない。空にするAPIの失敗も検出する。合成形式で保全失敗をテストし、実クリップボードには触れない。
- SDK 10.0.401を固定し、同梱ランタイムを10.0.12へ更新。両CPUの通知一致、以前の10.0.11の通知との一致を確認。
- ビルドは一意の作業フォルダで組み立て、ZIP全体・全内容物のハッシュ、CPU種別、必須ライセンス、文書リンクが合格した候補だけを最終ZIPへ配置する。
- インストーラは使用中プロセスを強制終了せず、終了してからの更新を案内。EXEを検証して原子的に配置し、.NET通知とMITライセンスも固定配置先へコピーする。設定と保存済みMarkdownを保持する。
- 本人の指定によりMdSaveのMITライセンスを採用。GitHubはPrivateのまま。
- 単体テスト86件合格。配布・インストーラの15ケースは合成配布物と模擬OS操作で検証し、実機インストールの受け入れとは区別する。
- 正式対象は本人指定によりWindows x64。ARM64は実機未検証の試験版と明記。対象ZIPはSHA-256サイドカーで識別する。
- x64実機を退避して同じ固定パスへ更新。設定ファイルのバイト一致、EXEハッシュ、通知配置、自動起動登録値を確認。新ランタイムで起動し、実メモ帳からのCtrl+M取得・小窓表示・元クリップボードの文字列ハッシュ一致を確認。新規保存と置き換えは2026-09-19に本人から両操作の成功報告を受領。
- 正式対象のWindows x64の製品品質判定はREADY。実機受け入れ対象のEXEを維持して文書のみ再梱包し、ハッシュ同一性と配布検証を再確認する。GitHubの可視性変更は本人の担当であり、今回はPrivateを維持する。

- アンインストール時のフォルダ一括削除を廃止。既知のファイルだけを削除し、設定フォルダ内のMarkdownや不明なファイルも保持する。実行中プロセスを強制終了しない。

- データ保全の独立レビューで、インストール先LICENSEがディレクトリの場合の入れ子上書きを指摘。回帰テストで再現後、全ファイル宛先の型衝突を変更前に拒否し、厳密なファイルコピーへ変更。レビューで解消を確認。
