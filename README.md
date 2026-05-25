# Open Current Tab in Another Chrome Profile

現在のアクティブタブを、指定した別の Chrome プロファイルで開き直し、成功したら元タブを閉じる Chrome 拡張機能です。

## 構成

```text
Chrome extension
  -> Native Messaging
  -> native-host/com.example.open_current_tab_in_chrome_profile.exe
  -> chrome.exe --profile-directory="Profile 2" "https://example.com"
```

Chrome 拡張 API だけでは別プロファイルを指定して URL を開けないため、Native Messaging Host を使います。

## 必要なもの

- Windows
- Google Chrome

## セットアップ

1. Chrome 拡張を読み込む

   Chrome で `chrome://extensions` を開き、デベロッパーモードを有効にして、このリポジトリの `extension` フォルダを「パッケージ化されていない拡張機能」として読み込みます。

2. 拡張 ID を確認する

   読み込んだ拡張の ID をコピーします。

3. Native Messaging Host を登録する

   PowerShell で以下を実行します。

   ```powershell
   .\native-host\install-windows.ps1 -ExtensionId "コピーした拡張ID"
   ```

   このスクリプトは Native Messaging Host の exe をビルドし、現在のユーザーの Chrome Native Messaging Host として登録します。

4. Chrome プロファイルを設定する

   拡張のオプション画面で `Import Chrome profiles` を押すと、ローカルの Chrome プロファイルを自動取得できます。

   手動で追加する場合は、表示名と Chrome の profile directory を設定します。

   例:

   - 表示名: `Work`
   - Profile Directory: `Profile 2`

   `chrome://version` を対象プロファイルで開くと、実際の profile directory を確認できます。

## 使い方

1. 別プロファイルで開きたいタブをアクティブにする
2. 拡張アイコンをクリックする
3. プロファイルを選ぶ
4. `Open in selected profile` を押す

Native Host が Chrome 起動要求を受け付けると、元のタブを閉じます。

## Chrome の場所を明示したい場合

通常は一般的なインストール先から `chrome.exe` を探します。別の場所にある場合は、ユーザー環境変数 `CHROME_PATH` にフルパスを設定してください。

```powershell
[Environment]::SetEnvironmentVariable(
  "CHROME_PATH",
  "C:\Program Files\Google\Chrome\Application\chrome.exe",
  "User"
)
```

## Chrome User Data の場所を明示したい場合

プロファイル自動取得は通常 `%LOCALAPPDATA%\Google\Chrome\User Data` を読みます。別の場所にある場合は、ユーザー環境変数 `CHROME_USER_DATA_DIR` に User Data ディレクトリを設定してください。

```powershell
[Environment]::SetEnvironmentVariable(
  "CHROME_USER_DATA_DIR",
  "D:\Chrome\User Data",
  "User"
)
```

## アンインストール

Native Messaging Host の登録を消すには、以下を実行します。

```powershell
.\native-host\uninstall-windows.ps1
```
