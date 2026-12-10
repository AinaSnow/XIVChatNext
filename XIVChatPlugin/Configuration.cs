using Dalamud.Configuration;
using Sodium;
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;

namespace XIVChatPlugin {
    [Serializable]
    internal class Configuration : IPluginConfiguration {
        private Plugin? _plugin;

        // New configurations start at the current version; saved files keep the version they were written with.
        public int Version { get; set; } = 3;
        public ushort Port { get; set; } = 14777;
        public string ServiceId { get; set; } = Guid.NewGuid().ToString("N");

        public bool BacklogEnabled { get; set; } = true;
        public ushort BacklogCount { get; set; } = 100;
        public int BacklogMaxMiB { get; set; } = 32;
        // Auto, Chinese, English. Plugin UI language is independent of game data language.
        public int UiLanguage { get; set; } = 2;

        public bool SendBattle { get; set; } = true;

        public bool MessagesCountAsInput { get; set; } = true;

        public bool AcceptNewClients { get; set; } = true;

        // Listen on all interfaces instead of loopback only. Defaults off; configurations from before version 2 keep it on.
        public bool AllowLanConnections { get; set; }

        // Trusted clients may capture the game window. On by default so the existing feature keeps working.
        public bool AllowScreenshots { get; set; } = true;

        // Accept clients that only speak protocol 1 (fixed session keys, no replay protection). Off for new configurations from
        // configuration version 3 (plugin 1.9.0); files written before then keep their choice, or on if they never saved one.
        // Null only between loading a file without the setting and Initialise.
        public bool? AllowLegacyProtocol { get; set; }
        internal bool LegacyProtocolAllowed => this.AllowLegacyProtocol == true;
        // The one-time chat hint that every trusted device uses v2 and v1 can be turned off has been shown.
        public bool LegacyProtocolHintShown { get; set; }
        // Upper-case hex public keys of clients that have completed a protocol 2 handshake. They are never accepted over protocol 1 again.
        public ConcurrentDictionary<string, byte> SecureClientKeys { get; set; } = new();

        public bool AllowRelayConnections { get; set; }
        public string? RelayAuth { get; set; }
        public string RelayUrl { get; set; } = "";
        public string? RelayCredential { get; set; }
        public string? RelayCertificate { get; set; }

        public ConcurrentDictionary<Guid, Tuple<string, byte[]>> TrustedKeys { get; set; } = new();
        public KeyPair? KeyPair { get; set; }

        internal void Initialise(Plugin plugin) {
            this._plugin = plugin;
            this.AllowLegacyProtocol = ProtocolNegotiation.ResolveAllowLegacy(this.AllowLegacyProtocol, this.Version);
            // Earlier versions always listened on every interface; keep existing LAN setups working.
            if (this.Version < 2) this.AllowLanConnections = true;
            this.Version = Math.Max(this.Version, 3);
            this.BacklogMaxMiB = Math.Clamp(this.BacklogMaxMiB, 1, 256);
        }

        internal bool LegacyProtocolNoLongerNeeded => ProtocolNegotiation.LegacyNoLongerNeeded(this.LegacyProtocolAllowed,
            this.TrustedKeys.Values.Select(entry => entry.Item2), key => this.SecureClientKeys.ContainsKey(Convert.ToHexString(key)));

        internal void Save() {
            this._plugin?.Interface.SavePluginConfig(this);
        }
    }
}
