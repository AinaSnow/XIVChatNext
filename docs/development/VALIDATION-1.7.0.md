# Desktop 1.7.0 · Plugin 1.9.0 — 2026-12-10

Released at the user's request on 2026-12-10 without live game testing of the preview packages. Encryption v1 retirement step one: the client no longer falls back to v1; new plugin configurations turn v1 off; the plugin offers to turn v1 off once every trusted device has used v2 and logs each v1 connection. MessagePack is updated to 3.1.9 (GHSA-qhrr-8q5h-9q3h). The relay is unchanged.

- Desktop: 157 core/storage, 35 update, 30 AI and 130 Windows UI checks passed. The UI suite's loopback fake plugins confirm that the client negotiates v2, refuses a downgrade, and does not fall back to v1 for a plugin that never offered v2 but asks for it to be updated.
- Plugin: 29 network checks (7 new: v1 defaults for new and saved configurations, and when v1 can be turned off) and 8 chat-conversion checks against the CN `dev` Dalamud 15.0.4.0 and the installed CN game data. The plugin builds against that Dalamud.
- Protocol: 13 checks.
- Packaged versions verified: `XIVChat Desktop.dll` 1.7.0, update feed `releases.win.json` 1.7.0, plugin manifest 1.9.0 and `XIVChatNext.dll` 1.9.0.0. Checksums are in `SHA256SUMS.txt` next to the packages.

Not yet verified live: the one-time chat hint and the **Turn off v1** button in game, keeping the saved v1 choice when 1.8.1 updates to 1.9.0, and updating an installed 1.6.2 client from GitHub Releases. Check these after release and record the result here.
