# Desktop regression checks

The `Windows` GitHub Actions workflow builds the desktop client and plugin and runs the console suites below on every push. The WinUI suite and `PluginChatRegression` need a desktop session or a local CN game install and stay manual.

Run from the repository root with the SDKs described in [BUILD](../docs/development/BUILD.md).

To run every console suite at once and get a summary, use `./tests/Run-Regressions.ps1`. Add `-Game` to also build the plugin against the installed CN Dalamud and run `PluginChatRegression` against the CN game folder found in the launcher configuration (`-GamePath` and `-DalamudPath` override them). Run it with `-Game` after every game patch or Dalamud update; see [MAINTENANCE](../docs/development/MAINTENANCE.md).

一次运行全部控制台检查：`./tests/Run-Regressions.ps1`。加 `-Game` 会再用本机国服 Dalamud 编译插件，并用启动器配置里的国服游戏目录运行 `PluginChatRegression`（可用 `-GamePath`、`-DalamudPath` 指定）。每次游戏或 Dalamud 更新后都带 `-Game` 跑一遍，详见[维护清单](../docs/development/MAINTENANCE.md#简体中文)。

```powershell
dotnet run --project tests/PrivacyRegression/PrivacyRegression.csproj -c Release
```

The console suite checks identity projection, nickname isolation, pseudonym persistence and collisions, original message/link preservation, SQLite v5-to-v6 migration and rollback, and streaming TXT/RTF export. It uses a unique temporary database and deletes only its own fixture.

The Windows UI suite exercises real WinUI windows with synthetic identities and fake notifications. It does not read your normal configuration or history, connect to a game or issue Windows notifications. It creates uniquely named fixture directories, `privacy-smoke-results.txt` and Chinese screenshots next to the test executable.

The suite also floods a disconnected channel with repeated error messages, reads older messages, resizes the main window and checks a popout with multiline history. Rendered pixel comparisons with the list visible/hidden assert that no chat pixels appear outside its viewport, including over the return-to-latest button and composer. It checks that returning to the newest message still works and saves `chat-disconnected-*-zh.png` screenshots. These synthetic checks do not reproduce every live compositor timing issue.

The popout receives 80 multiline messages after opening, covering the former insertion-animation blank interval. Additional checks exercise Chinese/emoji drafts, disabled sending, view switching, layout database persistence, reopening popouts, failed-send draft preservation and recovery of off-screen bounds. A connection object with no opened transport checks actual encoded outbound packets and rejects stale owners/logins, oversized UTF-8 payloads, empty text and unavailable/cancelled connections. No test packet is sent over a network.

Chinese combat coverage includes names adjacent to generated prose, unknown actors without sender metadata, cross-world icon chunks, action/buff/expiration samples, linked emote targets, preservation of ordinary chat and longer actor names, original bytes and export consistency. The real WinUI suite checks Battle/emote rendering, toggling privacy over already-visible history, switching owners and exporting the same Chinese records. It also verifies symbol selection, cursor/selection replacement, length limits and independent main/popout draft persistence without sending. It saves `privacy-cn-battle.png`, `privacy-cn-history.png`, `privacy-cn-emote.png` and `game-symbol-picker.png`. The suite also covers DPAPI device-key storage and migration, the tray icon, close-to-tray and the global shortcut (including a conflicting registration), and saves `tray-settings-zh.png`. It finally saves `site-main-en.png` and `site-main-zh.png`, main-window captures with fictional characters used on the website. Loopback fake plugins check that the client negotiates encryption v2, remembers it, refuses a later downgrade to v1, and does not fall back to v1 for a plugin that never offered v2 but asks for it to be updated. It also checks the export entry points and writes a Markdown export through the Save path (`export-sample.md`). It also checks readable channel names and a cross-world linkshell export with its name (`export-linkshell-sample.md`). AI checks use a fake client: settings save an encrypted key, a translation is sent, stored and shown under the message, streamer mode hides names before sending, failures are explained, and a Markdown export can start with the summary (`ai-settings-en.png`, `ai-translation.png`, `export-summary-sample.md`). Translation settings (provider, language, encrypted keys) and the switch between a translation service and the AI service are covered too. The Windows suite currently reports 119 checks; the core/storage suite reports 157. Console assertion failures exit with code 1 instead of causing a Windows crash dialog.

```powershell
$privacyTargets = Join-Path (Get-Location) 'tests/DesktopPrivacySmoke.targets'
dotnet publish 'XIVChat Desktop/XIVChat Desktop.csproj' -c Debug -r win-x64 --self-contained true -p:WindowsAppSDKSelfContained=true -p:PublishSingleFile=false "-p:CustomAfterMicrosoftCommonTargets=$privacyTargets" -o artifacts/desktop-ui-fixture
$privacyExe = Join-Path (Get-Location) 'artifacts/desktop-ui-fixture/XIVChat Desktop.exe'
Start-Process -FilePath $privacyExe -WindowStyle Hidden -Wait
Get-Content (Join-Path (Split-Path $privacyExe) 'privacy-smoke-results.txt')
```

Look for `All desktop privacy checks completed.`; any `FAIL` line is a failure. This suite temporarily replaces the Debug entry point. Restore a normal Debug build with `dotnet build 'XIVChat Desktop/XIVChat Desktop.csproj' -c Debug -t:Rebuild -p:PublishSingleFile=false` before using that output interactively. Normal Release packaging does not include the test entry point.

这些检查使用虚构角色和独立数据库，不读取日常配置、不连接游戏。控制台检查覆盖存储和显示规则，Windows 检查覆盖主窗口、小窗、通知、导出及中英文设置。它们不能替代实际游戏联调或干净系统上的安装测试。

## Desktop update checks

`dotnet run --project tests/UpdateRegression -c Release` exercises the production release parser and update state against fake HTTP responses. It covers combined plugin/desktop releases, numeric version ordering, unsupported assets, URL validation, prereleases, pagination, failures/retries, shared requests and startup preferences. It does not access GitHub or the game. Add `-- --live` to perform a read-only check against the public GitHub release list.

The opt-in Windows suite also tests update progress, the nonmodal banner, release notes, multiple settings windows, immediate preference persistence and English/Chinese refresh. All update responses in that suite are synthetic; no ZIP is downloaded or installed. Captures include `updates-settings-zh.png` and `updates-banner-zh.png`.

## CN plugin item-link regression

`PluginChatRegression` reads an installed CN `game/sqpack` directory without starting Dalamud, connecting to the game or sending chat. It checks the two reported items, equipment restrictions without an English sheet, metadata failure caching, chat fallback preserving text/raw bytes, and the plugin's chat converter (item details limited to the linked text, icons, italics and fallback colour). The build references Dalamud from `DALAMUD_HOME`, otherwise `%APPDATA%\XIVLauncherCN\addon\Hooks\dev\` (then the global launcher's `dev` folder), and stops with an error if `Dalamud.dll` is not there. Override `DalamudLibPath` for another runtime; pass the same directory at runtime for dependency resolution.

```powershell
dotnet run --project tests/PluginChatRegression -c Release -- '<game>/sqpack' '<CN Dalamud library directory>'
```

The 2026-12-10 run passed all eight checks against the CN `dev` Dalamud and installed CN data. The 2026-09-19 check passed all seven checks against CN Dalamud 15.0.3.5 and the installed CN data. The unavailable English ClassJob sheet reproduced the same `UnsupportedLanguageException` found in the live plugin log at 15:17:24 and 15:17:55. Original dropped messages never reached desktop storage and cannot be recovered from its history.

## Plugin network limits

`dotnet run --project tests/PluginNetworkRegression -c Release` checks the plugin's per-address limits on unauthenticated handshakes and trust prompts with a fake clock, and its choice between encryption v1 and v2 (v1 turned off, v1 refused for a client that used v2, unknown magic) over loopback TCP. It does not need Dalamud.

## Encryption protocol

`dotnet run --project tests/ProtocolRegression -c Release` exercises the protocol 2 handshake and framing described in [CHAT_V2](../docs/protocol/CHAT_V2.md) over loopback TCP: both directions, replay from an earlier connection, replay and reordering within a connection, tampering, oversized frames, client and plugin impersonation with a known public key, low-order keys and detection of a protocol 1 plugin.

## AI providers

`dotnet run --project tests/AiRegression -c Release` runs both AI providers against fake HTTP servers on this computer: the Claude client through the official Anthropic SDK (key header, model, streaming, low effort for translation, the server-side fallback option only for models that support it, refusals and rejected keys) and the OpenAI-compatible client (request shape, key, plain HTTP limited to this computer). It also checks that chat text stays inside its data tags and that oversized summaries are refused, and runs the five translation services (free Google, Microsoft, DeepL, Baidu, Tencent) for request shape, language codes, Baidu's MD5 signature against Baidu's published example, Tencent's TC3-HMAC-SHA256 signature, and key and quota errors. No real service is called.
