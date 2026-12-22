ClipToMd (clip-to-md) - 1.1.0 配布パッケージ
================================================================

このパッケージには x64 版と ARM64 版の両方が入っています。
正式対象はWindows x64です。ARM64版は実機未検証の試験版です。
インストーラはCPUに合う版を自動選択します。

【リリース状態】正式版 1.1.0
1.1.0 でハイブリッド化しました。既定は都度起動（ショートカットキーで
起動して1回取り込んで終了）で、常駐モードは設定で選べます。
x64版はOwner実機受け入れ済み。ARM64実機の結果は未確認です。
受入チェックリスト: docs\ACCEPTANCE_TEST.md（両アーキテクチャ分を並記）

インストール（管理者権限不要）:
    更新時は実行中のClipToMdを終了します（常駐中はトレイの「終了」）。
    install.cmd をダブルクリック（install.ps1も同じフォルダに置く）
    → 実行中 Windows のネイティブ アーキテクチャを自動判定し、
      一致する方（win-x64 / win-arm64）だけを
      %LOCALAPPDATA%\Programs\ClipToMd\ へ配置します。
      既定では常駐せず、ショートカットキーで起動します。設定で常駐モードに
      している場合は自動起動を登録して常駐開始します。
    → ARM64 環境で x64 版へ勝手に切り替わることはありません。
    → 現在のユーザーのスタートメニューへ ClipToMd（取り込み用、
      ショートカットキー割り当てつき）と ClipToMd Settingsを登録します。
      KOTODAMAのアプリ一覧からも選択できます。

配置されたアーキテクチャの確認:
    check-arch.cmd を実行
    → 「x64 (AMD64) native binary」または「ARM64 native binary」と表示

アンインストール:
    実行中のClipToMdを終了してからuninstall.cmdを実行（uninstall.ps1も同じ場所に置く）
    → 自動起動登録と既知の設定・配置ファイルを削除。不明なファイルとMarkdownは保持
      配置先のClipToMdを指すスタートメニュー項目も削除します。
      （問題がある場合は失敗を報告します。実行中のアプリは強制終了しません）

SmartScreen について:
    EXE は署名されていません。初回実行時に「Windows によって PC が保護されました」
    （SmartScreen）が表示されることがあります。取得元とZIPのSHA-256を確認し、
    信頼できる配布物だけ実行してください。組織の実行ポリシーに従ってください。完全ローカル動作で、
    ネットワーク通信・テレメトリはありません。

内容物:
    win-x64\clip-to-md.exe       x64 ネイティブ版
    win-arm64\clip-to-md.exe     ARM64 ネイティブ版（実機未検証の試験版）
    install.cmd / install.ps1  インストーラー（アーキ自動選択・通知配置）
    uninstall.cmd / uninstall.ps1  アンインストーラー（既知のファイルだけを削除）
    start-menu-shortcut.ps1  スタートメニュー登録・対象確認の共通処理
    check-arch.cmd / .ps1    配置バイナリの PE アーキテクチャ確認
    LICENSE                 ClipToMdのMITライセンス
    SHA256SUMS.txt           パッケージ内ファイルの SHA-256 一覧
    README.txt               このファイル
    README.md                詳細README（目的/操作/既知の制約）
    WORKLOG.md               設計判断・検証記録・レビュー対応表
    docs\ACCEPTANCE_TEST.md  Owner受入チェックリスト（x64/ARM64 並記）
    docs\ARM64-verification.md  ARM64 実機での確認手順
    third_party\dotnet\     同梱 .NET コンポーネントのライセンスと第三者通知

詳細な使い方・既知の制約は README.md、
受入検証の手順は docs\ACCEPTANCE_TEST.md を参照してください。
