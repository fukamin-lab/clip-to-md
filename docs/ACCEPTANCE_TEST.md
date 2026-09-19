# MdSave 受入検証チェックリスト（Release Candidate）

正式対象はWindows x64。ARM64は実機未検証の試験版として配布する（2026-09-19 Owner指定）。
ARM64を正式対象へ昇格する際は、x64版と**同一内容**の検証を実機で実施する。
結果は各項目の欄へ `PASS` / `FAIL` / `NOT RUN` を記入する。

## RC2 x64 Owner受入結果（履歴）

RC2のx64 Owner受入は **FAIL**。以下4件はRC3で修正対象とし、この履歴をPASSへ書き換えない。

- 右上の閉じるボタンがなく、マウス操作で閉じられない
- 小窓をドラッグして移動できない
- 縦サイズ不足により文字・UIが見切れる
- ファイル名1要素の文字数上限がない

RC2 ARM64 Owner受入は NOT RUN、RC2 x64／ARM64同等性は未受入。

## RC3 Owner受入

### 1.0.0-rc.3.1 公開準備候補（2026-09-19）

保存時の一時ファイル、クリップボード保全失敗時の中止、インストーラ、同梱.NETを変更した。
以前のRC3の受け入れ報告を新候補全体のPASSにはしない。既存の版・環境・結果が対応する部分は再利用し、
変更部分は次を確認する。下表の未記入は「未実施の断定」ではなく、候補に対応する証拠が未取得という意味。

| 新候補で確認する差分 | x64 | ARM64 |
|---|---|---|
| インストール／更新、固定パス、設定保持、通知文書の配置 | PASS（Codex実施） | NOT_EXECUTED（試験版） |
| 自動起動の登録値 | PASS（実レジストリを読取） | NOT_EXECUTED |
| サインインし直して自動起動 | NOT_EXECUTED | NOT_EXECUTED |
| 新ランタイムで起動→選択取得→小窓表示 | PASS（実メモ帳の選択をCtrl+Mで取得） | NOT_EXECUTED |
| 元のクリップボードのプレーンテキスト保持 | PASS（取得前後のSHA-256一致。内容非記録） | NOT_EXECUTED |
| 小窓から新規保存・同名置き換え | PASS（2026-09-19 Ownerから両操作の成功報告） | NOT_EXECUTED |
| ロック時の既存データ保全 | PASS（自動回帰テスト。実機UIとは区別） | NOT_EXECUTED |

検証した実行ファイルは1.0.0-rc.3.1、コンパイル元commit `d1b226be0e8d52712bf5aabfc7f58fec7fdb7af9`。
x64 EXE SHA-256: `B391DD29B5CA7827523943C5D217D3D14B5D0EC21CE6695B2317E239F7D60B5A`。
ARM64 EXE SHA-256: `F7097DE46991D9C4092B88A94F38C9FC2FB665212F44A4ADA1C7E5B00C1F0833`。
Windows x64の既存配置を退避し、同じ固定パスへ更新。設定ファイルは更新前後でバイト一致。
文書だけを再梱包した場合も、このEXEハッシュが一致する範囲で実機確認結果を再利用する。
製品品質判定は正式対象のWindows x64についてREADY。保存・置き換えの確認者はOwnerであり、
Codexによるクリック実行や保存内容の独立確認としては記録しない。ARM64の実機結果に流用しない。

通常の単体テストと配布物検証は開発検証として記録し、この表の実機結果には転記しない。

2026-09-19 にOwnerから、**既存RC3のx64版は実機受け入れ済み**と確認を得た。
確認元は本人の報告であり、今回AIが再実施した結果ではない。ARM64への流用はしない。
元の項目別表は個々の実施記録が未提示なので一括PASSに書き換えず、この受け入れ報告を別に保持する。

以下は従来の項目別チェックシート。NOT RUNはこのシートへの個別結果が未記録であることを示し、上記のx64受け入れ報告を取り消すものではない。開発環境での確認は末尾の「Ox 開発検証」に記録する。

| 記入規則 | 内容 |
|---|---|
| 実施環境 | OS版数・CPU（例: Windows 11 24H2 / Surface Pro 12） |
| 実施日 | YYYY-MM-DD |
| 結果 | PASS / FAIL / NOT RUN |
| 症状 | FAIL時は具体的な挙動を記録 |

- 判定は**実動作**に基づくこと。HKCU Run へ値が存在するだけでは自動起動を PASS にしない。
- OpenCode Desktop が利用できない環境では代替アプリ（メモ帳等）で本文一致のみ確認し、
  OpenCode Desktop 分は NOT RUN のまま残す。

## 実施記録ヘッダ

### x64

| 項目 | 内容 |
|---|---|
| 実施環境 | （未記入） |
| 実施日 | NOT RUN |
| パッケージ | dist\MdSave-RC3-win.zip |
| check-arch結果 / SHA256 | （未記入） |

### ARM64

| 項目 | 内容 |
|---|---|
| 実施環境 | （未記入） |
| 実施日 | NOT RUN |
| パッケージ | dist\MdSave-RC3-win.zip（同一物） |
| check-arch結果 / SHA256 | （未記入） |

## A. インストール

| # | 手順 | x64 | ARM64 | 症状/補足 |
|---|---|---|---|---|
| A-1 | 配布パッケージから install.cmd を実行する | NOT RUN | NOT RUN | |
| A-2 | ネイティブ版が選択されたことを確認（install-log.txt の selected 行＋check-arch.cmd） | NOT RUN | NOT RUN | x64端末=x64(AMD64)／ARM64端末=ARM64 |
| A-3 | トレイに MdSave が1つだけ表示される | NOT RUN | NOT RUN | |
| A-4 | タスクバーに通常ウィンドウが出ない | NOT RUN | NOT RUN | |
| A-5 | UAC昇格（管理者権限）を要求されない | NOT RUN | NOT RUN | |

## B. 基本保存フロー

事前準備: 保存先へテスト用フォルダを選択 → `OX_TEST_RESULT` をクリップボードへコピー。

| # | 手順 | x64 | ARM64 | 症状/補足 |
|---|---|---|---|---|
| B-1 | OpenCode Desktop で複数段落の文章をマウス選択 | NOT RUN | NOT RUN | |
| B-2 | 登録されたショートカット（既定Ctrl+M／代替Ctrl+Alt+M）を押す | NOT RUN | NOT RUN | |
| B-3 | 小窓がマウスポインター付近へ表示される | NOT RUN | NOT RUN | |
| B-4 | 入力欄が空欄である（元クリップボードが自動入力されていない） | NOT RUN | NOT RUN | |
| B-5 | 「ペースト」→ 入力欄へ OX_TEST_RESULT が入る | NOT RUN | NOT RUN | |
| B-6 | 「保存」→ OX_TEST_RESULT.md が作成される | NOT RUN | NOT RUN | |
| B-7 | ファイル本文が選択文章と一致（複数段落・改行維持含む） | NOT RUN | NOT RUN | |
| B-8 | クリップボードが OX_TEST_RESULT のまま | NOT RUN | NOT RUN | |
| B-9 | 成功通知なし・小窓だけ閉じる | NOT RUN | NOT RUN | |

## C. 手入力

| # | 手順 | x64 | ARM64 | 症状/補足 |
|---|---|---|---|---|
| C-1 | 別の文章を選択 → ショートカット | NOT RUN | NOT RUN | |
| C-2 | ペーストを使わずファイル名を手入力して保存 | NOT RUN | NOT RUN | 日本語名も1回試す |
| C-3 | 正しいMarkdownファイルが作成される | NOT RUN | NOT RUN | |

## D. 拡張子正規化

各入力で保存し、実際に作られたファイル名を確認する。

| 入力 | 期待ファイル名 | x64 | ARM64 | 症状/補足 |
|---|---|---|---|---|
| test | test.md | NOT RUN | NOT RUN | |
| test.md | test.md | NOT RUN | NOT RUN | |
| test.MD | test.md | NOT RUN | NOT RUN | |
| test.md.md | test.md | NOT RUN | NOT RUN | |
| report.md.backup | report.md.backup.md | NOT RUN | NOT RUN | |

## E. 同名ファイル

同一ファイル名で繰り返し保存し、4動作すべて確認する。

| 操作 | 期待結果 | x64 | ARM64 | 症状/補足 |
|---|---|---|---|---|
| 置き換える | 既存ファイル本文が新しい内容へ置き換わる | NOT RUN | NOT RUN | |
| 名前を変更 | 元の小窓へ戻り、入力済み名と取得済み本文が維持される | NOT RUN | NOT RUN | |
| 両方保持 | 未使用最小番号で保存（name (2).md → name (3).md） | NOT RUN | NOT RUN | (3)だけ存在する場合(2)を埋めることも確認 |
| 右上×／Esc（キャンセル） | ファイルを作成・変更せず小窓と確認画面が閉じる | NOT RUN | NOT RUN | 下部キャンセルボタンは表示しない |

## F. 表示位置

各位置でショートカット押下し、小窓が作業領域内に収まることを確認する。

| 位置 | x64 | ARM64 | 症状/補足 |
|---|---|---|---|
| 画面中央 | NOT RUN | NOT RUN | |
| 右端 | NOT RUN | NOT RUN | 左側へ反転すること |
| 左端 | NOT RUN | NOT RUN | |
| 上端 | NOT RUN | NOT RUN | |
| 下端 | NOT RUN | NOT RUN | 上寄せ・タスクバー被りなし |
| 右下 | NOT RUN | NOT RUN | |
| 左下 | NOT RUN | NOT RUN | |
| （任意）マルチモニター間 | NOT RUN | NOT RUN | |

## F-2. 小窓の操作・DPI・ファイル名上限

| # | 確認内容 | x64 | ARM64 | 症状/補足 |
|---|---|---|---|---|
| F2-1 | 右上に Windows 標準の × が表示される | NOT RUN | NOT RUN | |
| F2-2 | × で小窓だけ閉じ、保存せずトレイ常駐とホットキーが続く | NOT RUN | NOT RUN | |
| F2-3 | 閉じた後に再度ホットキーで新しい小窓を開ける | NOT RUN | NOT RUN | |
| F2-4 | 標準タイトルバーをドラッグして移動でき、ダブルクリックで最大化しない | NOT RUN | NOT RUN | |
| F2-5 | 100% / 125% / 150% / 175% / 200%で、入力欄と全ボタンの文字・枠が見切れない | NOT RUN | NOT RUN | 利用可能な倍率を実機目視 |
| F2-6 | 正規化後（.mdを含む）が上限ちょうどのファイル名を保存できる | NOT RUN | NOT RUN | |
| F2-7 | 上限を1文字超える最終ファイル名を拒否し、入力内容と小窓を保持する | NOT RUN | NOT RUN | 既存ファイルを変更しない |
| F2-8 | `.md`を含む正規化後の最終ファイル名で上限判定される | NOT RUN | NOT RUN | `.MD` / `.md.md`も確認 |
| F2-9 | フルパス長エラーとファイル名1要素の上限エラーを区別する | NOT RUN | NOT RUN | |

## G. 再押下と失敗処理

| # | 確認内容 | x64 | ARM64 | 症状/補足 |
|---|---|---|---|---|
| G-1 | ホットキー長押しでも小窓が複数出ない | NOT RUN | NOT RUN | |
| G-2 | 取得中の連打で処理が並列化しない | NOT RUN | NOT RUN | |
| G-3 | 小窓表示中の再押下で再取得しない（既存窓前面化） | NOT RUN | NOT RUN | |
| G-4 | 選択なしでは古いクリップボード文字列を本文保存しない | NOT RUN | NOT RUN | ペーストはファイル名用として有効なのが正 |
| G-5 | 取得失敗時にファイルを作らない | NOT RUN | NOT RUN | |
| G-6 | 取得失敗時にクラッシュしない | NOT RUN | NOT RUN | 短いエラー表示のみ |
| G-7 | 失敗後も元クリップボードが維持される | NOT RUN | NOT RUN | テキスト必須／画像・HTML・ファイルコピーはベストエフォート |

## H. 設定

| # | 確認内容 | x64 | ARM64 | 症状/補足 |
|---|---|---|---|---|
| H-1 | トレイ「保存先…」から変更できる | NOT RUN | NOT RUN | |
| H-2 | 小窓右下「保存先…」から変更できる | NOT RUN | NOT RUN | 取得済み本文・入力済み名が消えないこと |
| H-3 | ショートカットを実キー入力で変更できる | NOT RUN | NOT RUN | |
| H-4 | 登録不能な組合せへの変更はエラーになり以前のショートカット維持 | NOT RUN | NOT RUN | |
| H-5 | アプリ再起動後も保存先とショートカットが維持される | NOT RUN | NOT RUN | |
| H-6 | 初回フォルダ選択をキャンセル→アプリ再起動しても初回ダイアログが再表示されない（常駐のみ）。「保存」実行時または「保存先…」で改めて選べる | NOT RUN | NOT RUN | RC2修正項目。案内表示済みと保存先設定済みは独立状態 |

## I. 自動起動

| # | 手順 | x64 | ARM64 | 症状/補足 |
|---|---|---|---|---|
| I-1 | サインアウト → 再ログイン | NOT RUN | NOT RUN | |
| I-2 | MdSave が自動でトレイ常駐する | NOT RUN | NOT RUN | 実動作で判断 |
| I-3 | 通常ウィンドウが勝手に表示されない | NOT RUN | NOT RUN | |
| I-4 | ショートカットがそのまま使える | NOT RUN | NOT RUN | |

## J. アンインストール

| # | 手順 | x64 | ARM64 | 症状/補足 |
|---|---|---|---|---|
| J-1 | uninstall.cmd を実行 | NOT RUN | NOT RUN | |
| J-2 | MdSave プロセスが終了する | NOT RUN | NOT RUN | |
| J-3 | トレイアイコンが消える | NOT RUN | NOT RUN | |
| J-4 | HKCU Run 登録が削除される | NOT RUN | NOT RUN | reg query で見つからないこと |
| J-5 | 設定ファイル(%APPDATA%\MdSave)が削除される | NOT RUN | NOT RUN | |
| J-6 | 配置済みexe・配置フォルダが削除される | NOT RUN | NOT RUN | %LOCALAPPDATA%\Programs\MdSave ごと |
| J-7 | 再ログイン後に MdSave が起動しない | NOT RUN | NOT RUN | |

---

## Ox 開発検証の記録（Owner受入ではない）

以下は開発環境（Ox エージェント実行環境 / Windows 11 x64 実機）で実施した検証。
**Owner受入とは表現しない。**

### 実施日: 2026-08-23

| 検証 | 結果 | 備考 |
|---|---|---|
| 単体テスト (xUnit) | PASS 51/51 | 正規化・連番・排他生成・置換ロック時既存保持・初回案内状態分離 等 |
| 技術スパイク（8シナリオ） | PASS 8/8 | クリップボード取得・復元・single-flight・**Ctrl+Shift+M解放待ち**。実デスクトップ外部干渉時は環境ノイズあり（単体再実行で安定PASS） |
| win-x64 ビルド | 成功 | 自己完結シングルファイル、警告0 |
| win-arm64 ビルド | 成功 | クロスビルド。PEヘッダ確認は下記 |
| PEアーキテクチャ検証 | PASS | package\win-x64\MdSave.exe → Machine 0x8664 / package\win-arm64\MdSave.exe → Machine 0xAA64 |
| パッケージ組立 | PASS | dist\package + dist\MdSave-RC2-win.zip（SHA256SUMS.txt同梱） |
| ZIP整合性・参照確認 | PASS | 展開→SHA256SUMS照合→README等が存在しないファイルを参照していないことを確認 |
| インストーラ往復（x64開発機） | PASS | install.cmd → x64版選択を確認 → check-arch=x64(AMD64) → uninstall.cmd（削除検証付き）→ Run/設定/フォルダ全消去 |
| EXE空フォルダ単体起動（x64） | PASS | 起動・常駐・Run自動登録を確認 |
| ARM64 実機起動 | NOT RUN | Owner実機で実施する項目 |

### アーキ中立性コード監査（2026-08-23）

- INPUT構造体: 手动パッド廃止。MOUSEINPUT/KEYBDINPUT を FieldOffset(0) で並べる実ユニオンに変更し、
  レイアウトはマーシャラが環境ごとに計算。x64/ARM64 ともネイティブ INPUT=40バイトと一致。
  cbSize は定数ではなく Marshal.SizeOf<INPUT>() から取得。
- P/Invoke宣言: すべて IntPtr ハンドル／nuint(SIZE_T)／uint。ポインタサイズ前提の固定値なし。
  （唯一の sizeof 言及はエラーメッセージ内の Marshal.SizeOf による動的値）
- クリップボードAPI・RegisterHotKey・SendInput: アーキ固有分岐なし。
- DPI処理: PerMonitorV2 + Screen.WorkingArea（デバイスpx）。アーキ非依存。
- スパイク7/7は新ユニオン実装での x64 実行結果。ARM64ランタイム動作は未検証（Owner実機で確認）。

### 判定ステータス

| 項目 | 状態 |
|---|---|
| 実装 | 完了候補 |
| x64ビルド | 成功 |
| ARM64ビルド | 成功（クロスビルド＋PE検証まで） |
| x64 Owner受入 | 未実施 |
| ARM64 Owner受入 | 未実施 |
| x64/ARM64同等性 | 未受入 |
| リリース状態 | Release Candidate |

### RC3 同名確認画面の追加開発検証（2026-08-26）

| 検証 | 結果 | 備考 |
|---|---|---|
| TopMost親窓に対する同名確認画面の前面表示 | PASS | 製品の `ConflictDialog.Show` を使ったx64実画面プローブ。親窓より前面に表示 |
| 3ボタンの全文表示 | PASS | 置き換える／名前を変更／両方保持。文字切れなし、下部キャンセルボタンなし |
| 右上×の実クリック | PASS | 確認画面が閉じ、親窓へ戻り、`Cancel` が返ることを確認 |
| x64 / ARM64 Owner受入 | NOT RUN | この開発検証をOwner受入へ転記しない |
