using Dalamud.Game.Command;
using Dalamud.Plugin;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Dalamud.Game;
using Dalamud.Plugin.Services;
using System.IO;
using System.Runtime.InteropServices;

namespace XIVChatPlugin {
    internal class Plugin : IDalamudPlugin {
        internal static string Name => "XIVChat";

        private bool _disposedValue;

        internal static IPluginLog Log { get; private set; } = null!;

        internal IDalamudPluginInterface Interface { get; }

        internal IChatGui ChatGui { get; }

        internal IClientState ClientState { get; }

        private ICommandManager CommandManager { get; }

        internal IDataManager DataManager { get; }

        internal IFramework Framework { get; }

        internal IObjectTable ObjectTable { get; }

        internal IPlayerState PlayerState { get; }
        internal IGameInventory GameInventory { get; }
        internal ITextureProvider TextureProvider { get; }
        internal ITextureReadbackProvider TextureReadback { get; }

        internal IGameInteropProvider GameInteropProvider { get; }

        private ISigScanner SigScanner { get; }

        internal Configuration Config { get; }
        private PluginUi Ui { get; }
        internal Server Server { get; private set; }
        internal Relay? Relay { get; private set; }
        internal GameFunctions Functions { get; }
        internal InternalEvents Events { get; }
        private List<IDisposable> Ipcs { get; } = [];

        // ReSharper disable once UnusedMember.Global
        // ReSharper disable once AutoPropertyCanBeMadeGetOnly.Local
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        // ReSharper disable once MemberCanBePrivate.Global
        internal string Location { get; private set; } = Assembly.GetExecutingAssembly().Location;

        [SuppressMessage("ReSharper", "UnusedMember.Local")]
        private void SetLocation(string path) {
            this.Location = path;
        }

        public Plugin(IDalamudPluginInterface pluginInterface, IPluginLog log, IChatGui chatGui,
            IClientState clientState, ICommandManager commandManager, IDataManager dataManager,
            IFramework framework, IObjectTable objectTable, IPlayerState playerState,
            IGameInteropProvider gameInteropProvider, ISigScanner sigScanner, IGameInventory gameInventory,
            ITextureProvider textureProvider, ITextureReadbackProvider textureReadback) {
            // Assign dependencies before configuration, hooks, or the listener are initialized.
            this.Interface = pluginInterface;
            Log = log;
            this.ChatGui = chatGui;
            this.ClientState = clientState;
            this.CommandManager = commandManager;
            this.DataManager = dataManager;
            this.Framework = framework;
            this.ObjectTable = objectTable;
            this.PlayerState = playerState;
            this.GameInventory = gameInventory;
            this.TextureProvider = textureProvider;
            this.TextureReadback = textureReadback;
            this.GameInteropProvider = gameInteropProvider;
            this.SigScanner = sigScanner;
            this.Events = new InternalEvents();

            try {
                var pluginDir = Path.GetDirectoryName(this.Location)!;
                var currentPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                if (!currentPath.Contains(pluginDir, StringComparison.OrdinalIgnoreCase)) {
                    Environment.SetEnvironmentVariable("PATH", $"{currentPath};{pluginDir}");
                }
                var libPath = Path.Combine(pluginDir, "libsodium.dll");
                if (!File.Exists(libPath)) {
                    libPath = Path.Combine(pluginDir, "runtimes", "win-x64", "native", "libsodium.dll");
                }
                if (File.Exists(libPath)) {
                    NativeLibrary.TryLoad(libPath, out _);
                }
                NativeLibrary.SetDllImportResolver(typeof(Sodium.SodiumCore).Assembly, (libraryName, assembly, searchPath) => {
                    if (libraryName == "libsodium" || libraryName == "libsodium.dll") {
                        if (File.Exists(libPath) && NativeLibrary.TryLoad(libPath, out var handle)) {
                            return handle;
                        }
                    }
                    return IntPtr.Zero;
                });
            } catch {
                // Ignore if SetDllImportResolver was already initialized
            }

            this.Config = this.Interface.GetPluginConfig() as Configuration ?? new Configuration();
            this.Config.Initialise(this);

            this.Functions = new GameFunctions(this);

            this.Ui = new PluginUi(this);

            this.LaunchServer();

            if (this.Config.AllowRelayConnections) {
                this.StartRelay();
            }

            this.Interface.UiBuilder.Draw += this.Ui.Draw;
            this.Interface.UiBuilder.OpenConfigUi += this.Ui.OpenSettings;
            this.CommandManager.AddHandler("/xivchat", new CommandInfo(this.OnCommand) {
                HelpMessage = "Opens the config for the XIVChat plugin",
            });

            this.Ipcs.Add(new Ipc.PeepingTom(this));

            this.ClientState.Login += this.ShowLegacyProtocolHint;
            this.ShowLegacyProtocolHint();
        }

        /// <summary>Once ever, when v1 is still on but every trusted device has used v2, says in chat that it can be turned off.</summary>
        internal void ShowLegacyProtocolHint() {
            if (this.Config.LegacyProtocolHintShown || !this.Config.LegacyProtocolNoLongerNeeded) return;
            this.Framework.RunOnFrameworkThread(() => {
                if (this._disposedValue || this.Config.LegacyProtocolHintShown || !this.ClientState.IsLoggedIn || !this.Config.LegacyProtocolNoLongerNeeded) return;
                this.Config.LegacyProtocolHintShown = true;
                this.Config.Save();
                this.ChatGui.Print(this.Ui.T(
                    "[XIVChat] 所有已信任设备都已使用加密 v2。可以在 /xivchat →“连接”中关闭“允许旧版加密 (v1) 的客户端”。",
                    "[XIVChat] Every trusted device now uses encryption v2. You can turn off \"Allow clients using old encryption (v1)\" in /xivchat > Connection."));
            });
        }

        public void Dispose() {
            if (this._disposedValue) {
                return;
            }

            this._disposedValue = true;

            this.Relay?.Dispose();
            this.StopServer();

            this.Interface.UiBuilder.Draw -= this.Ui.Draw;
            this.Interface.UiBuilder.OpenConfigUi -= this.Ui.OpenSettings;
            this.CommandManager.RemoveHandler("/xivchat");
            this.ClientState.Login -= this.ShowLegacyProtocolHint;
            this.Functions.Dispose();

            foreach (var ipc in this.Ipcs) {
                ipc.Dispose();
            }
        }

        internal void StartRelay() {
            if (this.Relay != null) {
                return;
            }

            this.Relay = new Relay(this);
            this.Relay.Start();
        }

        internal void StopRelay() {
            if (this.Relay == null) {
                return;
            }

            this.Relay.Dispose();
            this.Relay = null;
        }

        internal nint ScanText(string sig) {
            try {
                return this.SigScanner.ScanText(sig);
            } catch (KeyNotFoundException) {
                return nint.Zero;
            }
        }

        internal nint GetStaticAddressFromSig(string sig) {
            try {
                return this.SigScanner.GetStaticAddressFromSig(sig);
            } catch (KeyNotFoundException) {
                return nint.Zero;
            }
        }

        private void LaunchServer() {
            this.Server = new Server(this);
            this.Server.Spawn();
            this.Framework.Update += this.Server.OnFrameworkUpdate;
            this.ChatGui.ChatMessage += this.Server.OnChat;
            this.ClientState.Login += this.Server.OnLogIn;
            this.ClientState.Logout += this.Server.OnLogOut;
            this.ClientState.TerritoryChanged += this.Server.OnTerritoryChange;
            this.ClientState.CfPop += this.Server.OnDutyReady;
            this.GameInventory.InventoryChanged += this.Server.GameCards.InventoryChanged;
        }

        private void StopServer() {
            this.Framework.Update -= this.Server.OnFrameworkUpdate;
            this.ChatGui.ChatMessage -= this.Server.OnChat;
            this.ClientState.Login -= this.Server.OnLogIn;
            this.ClientState.Logout -= this.Server.OnLogOut;
            this.ClientState.TerritoryChanged -= this.Server.OnTerritoryChange;
            this.ClientState.CfPop -= this.Server.OnDutyReady;
            this.GameInventory.InventoryChanged -= this.Server.GameCards.InventoryChanged;
            this.Server.Dispose();
        }

        internal void RelaunchServer() {
            this.StopRelay();
            this.StopServer();
            this.LaunchServer();
            if (this.Config.AllowRelayConnections) this.StartRelay();
        }

        internal string? ApplyPort(ushort port) {
            var previous = this.Config.Port;
            this.Config.Port = port;
            this.RelaunchServer();
            if (this.Server.Running) { this.Config.Save(); return null; }
            var error = this.Server.LastError ?? "Listener did not start.";
            this.Config.Port = previous;
            this.RelaunchServer();
            return error;
        }

        internal string? ApplyLanConnections(bool allow) {
            var previous = this.Config.AllowLanConnections;
            this.Config.AllowLanConnections = allow;
            this.RelaunchServer();
            if (this.Server.Running) { this.Config.Save(); return null; }
            var error = this.Server.LastError ?? "Listener did not start.";
            this.Config.AllowLanConnections = previous;
            this.RelaunchServer();
            return error;
        }

        private void OnCommand(string command, string args) {
            this.Ui.OpenSettings();
        }
    }
}
