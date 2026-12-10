# Maintenance checklists / 维护清单

[English](#english) · [简体中文](#简体中文)

## English

### 1. After a game patch or Dalamud update

Run this whenever the game, the CN launcher's Dalamud or the Dalamud API level changes, before telling users the plugin still works.

**Record the baseline.** Note the game version (`game\ffxivgame.ver`), the `Dalamud.dll` version in the launcher's `addon\Hooks\dev` folder, and whether the API level changed from `"DalamudApiLevel": 15` in `XIVChatPlugin/XIVChatNext.json`. A new API level also needs a newer `Dalamud.NET.Sdk` in `XIVChatPlugin.csproj`.

**Run the offline checks.**

```powershell
./tests/Run-Regressions.ps1 -Game
```

This runs the five console suites, builds the plugin against the installed Dalamud and runs `PluginChatRegression` against the installed CN `sqpack`. A build failure here usually means a renamed or removed FFXIVClientStructs member; fix it before testing in game.

**Check the game-dependent parts.** These read game memory or hook game functions and are what a patch breaks. Load the plugin, watch the Dalamud log (`/xllog`) for XIVChat warnings, and check each feature:

| Code | Depends on | Feature to check in game |
| --- | --- | --- |
| `GameFunctions.cs` signatures `ProcessChat` | chat send function | Send a tell and a channel message from the client |
| `Input`, `InputAfk` | input state hooks | Typing in game is not disturbed; away state still reported |
| `ChannelNameChange`, `GetColour`, `ColourLookup` | chat channel names and colours | Channel names and colours in the client match the game |
| `GameFriendListReader.cs` | `InfoProxyFriendList` vtable `EndRequest` | Friends list loads and refreshes |
| `GameFriendPresenceReader.cs` | friend list vtable slot 9 + verified signature | Friend presence appears |
| `GameLinkshellNames.cs` | `InfoProxyLinkshell`, `InfoProxyCrossWorldLinkshell` | Linkshell names appear in a Markdown export |
| `HousingLocation.cs` | `HousingManager` | Map/location cards inside housing areas |
| `GameCardCatalog.cs`, `GameSheetSource.cs` | Lumina sheets | Item and map cards, equipment comparison |
| `ScreenshotCapture.cs` | Dalamud texture API | Game screenshot preview and save |
| `Ipc/PeepingTom.cs` | `PeepingTom.Ipc` 2.0.0 | Targeting events, only if Peeping Tom is installed |

**Live smoke test** with the game running and a character logged in:

- [ ] Client connects with encryption v2; fingerprint unchanged; no trust prompt for a known device.
- [ ] Messages arrive in Say, Tell, Party, Free Company, Linkshell and Cross-world Linkshell.
- [ ] A tell and a channel message sent from the client appear in game.
- [ ] An item link and a map link open cards.
- [ ] Friends list loads; presence appears.
- [ ] A screenshot request returns an image.
- [ ] Logging out and into another character switches history scope.
- [ ] Restarting the game: the client reconnects after the plugin loads again.

**Release.** If code changed, bump the plugin version and follow the usual release steps. Record the game version, Dalamud version and results in a `VALIDATION-<version>.md`. If nothing changed and everything passed, no release is needed; note the date and versions checked in the most recent validation record instead.

### 2. Clean-install check

Changelogs since 1.3.6 note that installing on a clean machine has not been verified. Windows Sandbox gives a fresh Windows with no .NET, no previous XIVChat configuration and no game, discarded on close.

1. Turn on the **Windows Sandbox** optional feature once (administrator, restart).
2. Build the release package (`./pack.ps1 -Label <label>`), then run:

   ```powershell
   ./tests/CleanInstall/Start-CleanInstallSandbox.ps1 -Package artifacts/<label>
   ```

3. In the sandbox, from the read-only `package` folder on the desktop:
   - [ ] `XIVChatNext-win-Setup.exe` installs without administrator rights; desktop and Start menu shortcuts work.
   - [ ] The client starts; the first-run guide shows in English and Chinese.
   - [ ] An item card opens (WebView2 present).
   - [ ] With **Allow LAN connections** on in the plugin, the client connects to the host's LAN address and completes trust.
   - [ ] Settings → Updates shows the current version. For an update test, build an older installer with `-VersionOverride` and point `XIVCHAT_UPDATE_FEED` at the newer `installer` folder.
   - [ ] Uninstalling removes `%LOCALAPPDATA%\XIVChatNext` and keeps `%LOCALAPPDATA%\XIVChatDesktop`.
   - [ ] The portable ZIP, extracted into a new folder, starts as well.

Record the result in the validation record of the release being tested. Use `-NoNetwork` to confirm the client starts and fails gracefully without a network.

### 3. Retiring encryption v1

Protocol 1 has no replay protection or forward secrecy ([CHAT_V2](../protocol/CHAT_V2.md)). Plugins update themselves through Dalamud, so protocol 1 plugins are rare; desktop clients before 1.6.0 cannot update themselves, so protocol 1 clients linger. The plan therefore treats the two directions separately. Decided 2026-12-10.

| Stage | Release | Changes |
| --- | --- | --- |
| 1 | Plugin 1.9.0 · Desktop 1.7.0 | Plugin: v1 off in new configurations (configuration version 3), saved choices kept; when every trusted device has used v2, the Connection tab offers **Turn off v1** and the chat shows a one-time hint; each v1 connection is logged as a warning. Desktop: no v1 fallback; a protocol 1 plugin gets a message to update it to 1.8.0 or later. |
| 2 | Plugin 2.0, 2027-03 | Remove protocol 1 from the plugin. Announce it in the release notes from 1.9.0 on. |

---

## 简体中文

### 1. 游戏或 Dalamud 更新后

游戏版本、国服启动器的 Dalamud 或 Dalamud API 级别有变化时，先按这里检查，再告诉用户插件仍可用。

**记录基线。** 记下游戏版本（`game\ffxivgame.ver`）、启动器 `addon\Hooks\dev` 中 `Dalamud.dll` 的版本，以及 API 级别是否不再是 `XIVChatPlugin/XIVChatNext.json` 里的 `"DalamudApiLevel": 15`。API 级别变了，`XIVChatPlugin.csproj` 里的 `Dalamud.NET.Sdk` 也要升级。

**运行离线检查。**

```powershell
./tests/Run-Regressions.ps1 -Game
```

这会运行五个控制台测试，用本机 Dalamud 编译插件，并用本机国服 `sqpack` 运行 `PluginChatRegression`。这里编译失败，通常是 FFXIVClientStructs 的成员改名或删除，先修好再进游戏测。

**检查依赖游戏的部分。** 这些代码读取游戏内存或 Hook 游戏函数，版本更新最容易坏。加载插件后用 `/xllog` 看有没有 XIVChat 警告，并逐项检查：

| 代码 | 依赖 | 游戏里要检查的功能 |
| --- | --- | --- |
| `GameFunctions.cs` 特征码 `ProcessChat` | 发送聊天的函数 | 从客户端发悄悄话和频道消息 |
| `Input`、`InputAfk` | 输入状态 Hook | 游戏内打字不受影响，离开状态正常 |
| `ChannelNameChange`、`GetColour`、`ColourLookup` | 频道名称和颜色 | 客户端里的频道名和颜色与游戏一致 |
| `GameFriendListReader.cs` | `InfoProxyFriendList` 虚表 `EndRequest` | 好友列表能加载和刷新 |
| `GameFriendPresenceReader.cs` | 好友列表虚表第 9 项和校验特征码 | 好友在线状态 |
| `GameLinkshellNames.cs` | `InfoProxyLinkshell`、`InfoProxyCrossWorldLinkshell` | Markdown 导出里显示贝名 |
| `HousingLocation.cs` | `HousingManager` | 房区内的地图和位置卡片 |
| `GameCardCatalog.cs`、`GameSheetSource.cs` | Lumina 数据表 | 物品、地图卡片和装备对比 |
| `ScreenshotCapture.cs` | Dalamud 纹理接口 | 游戏截图预览和保存 |
| `Ipc/PeepingTom.cs` | `PeepingTom.Ipc` 2.0.0 | 选中目标事件（仅装了 Peeping Tom 时） |

**实机冒烟测试**（游戏运行、角色在线）：

- [ ] 客户端以加密 v2 连接，指纹不变，已信任设备不再弹确认。
- [ ] 说话、悄悄话、小队、部队、通讯贝、跨界通讯贝都能收到。
- [ ] 从客户端发的悄悄话和频道消息在游戏里出现。
- [ ] 物品链接和地图链接能打开卡片。
- [ ] 好友列表加载，在线状态显示。
- [ ] 请求截图能收到图片。
- [ ] 登出后换角色登录，历史切换到对应角色。
- [ ] 重启游戏后，插件重新加载，客户端能重新连上。

**发布。** 改了代码就升插件版本，按正常流程发布，并在 `VALIDATION-<版本>.md` 里记录游戏版本、Dalamud 版本和结果。没改代码且全部通过就不用发版，在最近一份验证记录里补上检查日期和版本即可。

### 2. 干净系统安装检查

从 1.3.6 起，更新说明一直写着“干净系统安装未验证”。Windows 沙盒是一个全新的 Windows，没有 .NET、没有旧的 XIVChat 配置、没有游戏，关闭后全部丢弃。

1. 开启一次“Windows 沙盒”可选功能（需要管理员权限并重启）。
2. 打出发布包（`./pack.ps1 -Label <标签>`），然后运行：

   ```powershell
   ./tests/CleanInstall/Start-CleanInstallSandbox.ps1 -Package artifacts/<标签>
   ```

3. 在沙盒桌面的只读 `package` 文件夹里：
   - [ ] `XIVChatNext-win-Setup.exe` 不需要管理员权限即可安装，桌面和开始菜单快捷方式可用。
   - [ ] 客户端能启动，首次引导的中英文都正常。
   - [ ] 物品卡片能打开（WebView2 可用）。
   - [ ] 插件开启“允许局域网设备连接”后，客户端能连上主机的局域网地址并完成信任。
   - [ ] “设置 → 更新”显示当前版本。测试更新时，用 `-VersionOverride` 打一个旧版安装包，并把 `XIVCHAT_UPDATE_FEED` 指向新版 `installer` 文件夹。
   - [ ] 卸载会删除 `%LOCALAPPDATA%\XIVChatNext`，保留 `%LOCALAPPDATA%\XIVChatDesktop`。
   - [ ] 免安装 ZIP 解压到新文件夹也能启动。

结果记在对应版本的验证记录里。加 `-NoNetwork` 可以检查没有网络时客户端能正常启动并给出提示。

### 3. 停用加密 v1

v1 没有防重放和前向保密（见 [CHAT_V2](../protocol/CHAT_V2.md)）。插件通过 Dalamud 自动更新，只支持 v1 的插件已经很少；1.6.0 之前的客户端不能自动更新，只支持 v1 的客户端会长期存在。所以两个方向分开处理。2026-12-10 确定。

| 阶段 | 版本 | 内容 |
| --- | --- | --- |
| 1 | 插件 1.9.0 · 客户端 1.7.0 | 插件：新配置默认关闭 v1（配置版本 3），已保存的选择保留；所有已信任设备都用过 v2 时，“连接”页提供“关闭 v1”按钮，聊天栏提示一次；每次 v1 连接写日志警告。客户端：移除 v1 回退，遇到只支持 v1 的插件时提示更新到 1.8.0 或以上。 |
| 2 | 插件 2.0，2027-03 | 插件移除 v1。从 1.9.0 起在更新说明中预告。 |
