MdSave (Markdown保存ツール) - Release Candidate 3 配布パッケージ
================================================================

このパッケージには x64 版と ARM64 版の両方が入っています。
誤ったアーキテクチャを選ぶ必要はありません。

【リリース状態】Release Candidate 3
2026-09-19 に Owner から実機受け入れ済みとの報告あり。x64 / ARM64 の
個別結果は未記録のため、チェックリストの各欄には反映していません。
受入チェックリスト: docs\ACCEPTANCE_TEST.md（両アーキテクチャ分を並記）

インストール（管理者権限不要）:
    install.cmd をダブルクリック
    → 実行中 Windows のネイティブ アーキテクチャを自動判定し、
      一致する方（win-x64 / win-arm64）だけを
      %LOCALAPPDATA%\Programs\MdSave\ へ配置して常駐開始します。
    → ARM64 環境で x64 版へ勝手に切り替わることはありません。

配置されたアーキテクチャの確認:
    check-arch.cmd を実行
    → 「x64 (AMD64) native binary」または「ARM64 native binary」と表示

アンインストール:
    uninstall.cmd を実行
    → プロセス終了・自動起動登録削除・設定削除・配置ファイル削除まで一括
      （削除漏れがあった場合は [ERROR] を表示して失敗を報告します）

SmartScreen について:
    EXE は署名されていません。初回実行時に「Windows によって PC が保護されました」
    （SmartScreen）が表示されることがあります。その場合は
    「詳細情報」→「実行」で続行してください。ツールは完全ローカル動作で、
    ネットワーク通信・テレメトリはありません。

内容物:
    win-x64\MdSave.exe       x64 ネイティブ版
    win-arm64\MdSave.exe     ARM64 ネイティブ版
    install.cmd              インストーラー（アーキ自動選択）
    uninstall.cmd            アンインストーラー（削除結果を検証）
    check-arch.cmd / .ps1    配置バイナリの PE アーキテクチャ確認
    SHA256SUMS.txt           パッケージ内ファイルの SHA-256 一覧
    README.txt               このファイル
    README.md                詳細README（目的/操作/既知の制約）
    WORKLOG.md               設計判断・検証記録・レビュー対応表
    docs\ACCEPTANCE_TEST.md  Owner受入チェックリスト（x64/ARM64 並記）
    docs\ARM64-verification.md  ARM64 実機での確認手順
    third_party\dotnet\     同梱 .NET コンポーネントのライセンスと第三者通知

詳細な使い方・既知の制約は README.md、
受入検証の手順は docs\ACCEPTANCE_TEST.md を参照してください。
