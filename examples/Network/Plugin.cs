using System;
using System.Globalization;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BigCityLegacy.Api;
using UnityEngine;

namespace Template.Network
{
    // ClientOptional permits clients without this plugin to join. PTAPI messages are
    // exchanged between peers that advertise the same GUID and compatible protocols.
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOptional, apiProtocolVersion: 1)]
    [LegacyPluginActivation(RequiresRestart = false)]
    public sealed class Plugin : BaseUnityPlugin, ILegacyPluginActivation
    {
        public const string PluginGuid = "com.example.template.network";
        public const string PluginName = "Game Events and Transport Plugin Template";
        public const string PluginVersion = "1.0.0";

        // Message IDs are scoped to this plugin GUID.
        private const ushort SnapshotMessage = 1;
        private const ushort UpdateMessage = 2;
        private ILegacyPluginContext context;
        private ConfigEntry<bool> enabledSetting;
        private ILegacyNetworkChannel snapshotChannel, updateChannel;
        private LegacyNetworkPeer upstream;
        private int localCount, lastReceived = -1;
        private float nextBroadcast;
        private bool dirty;

        public bool IsEnabled { get; private set; }

        private void OnEnable()
        {
            // The context owns each GEAPI subscription. GEAPI handlers execute on the
            // Unity thread, so the counter and network service can be used here directly.
            context = LegacyPluginApi.CreateContext(this);
            enabledSetting = context.Settings.Bind("General", "Enabled", true, "Synchronize the server spawn counter.");
            context.Events.Vehicle.Spawned.Subscribe(e =>
            {
                // The server owns the counter. Only count events on its side.
                if (!IsEnabled || !e.IsServer)
                    return;

                if (localCount < int.MaxValue)
                    localCount++;
                dirty = true;
            });
            context.Events.Network.Started.Subscribe(e =>
            {
                // Start of a new server session clears the previous session's counter.
                if (e.IsServer)
                {
                    localCount = 0;
                    nextBroadcast = 0f;
                    dirty = true;
                }
            });
            context.Events.Network.Ready.Subscribe(e =>
            {
                // Ready exposes a peer after PTAPI capability negotiation. Save the
                // upstream server for this session and request the initial state.
                if (IsEnabled && !e.IsServer && e.Peer.IsServer)
                    ConnectToServer(e.Peer);
            });
            context.Events.Network.Disconnected.Subscribe(e =>
            {
                // Peer objects identify a particular connection and expire on disconnect.
                if (e.Peer == upstream)
                    ClearUpstream();
            });
            SetActive(enabledSetting.Value);
        }

        public void Enable() => ApplyActivation(true);
        public void Disable() => ApplyActivation(false);

        private void ApplyActivation(bool active)
        {
            enabledSetting.Value = active;
            context.Settings.Save();
            SetActive(active);
        }

        private void SetActive(bool active)
        {
            if (IsEnabled == active)
                return;

            if (active)
            {
                // OpenChannel registers a handler by plugin GUID and message ID.
                // The snapshot channel is request/response. The update channel carries
                // one-way broadcasts and is reused for the lifetime of the feature.
                snapshotChannel = context.Network.OpenChannel(SnapshotMessage, request: HandleSnapshot);
                updateChannel = context.Network.OpenChannel(UpdateMessage, receive: ReceiveUpdate);
                IsEnabled = true;
                dirty = true;
                // A compatible server may already be available after re-enabling.
                // Check current peers as well as future Ready events.
                foreach (var peer in context.Network.Peers)
                {
                    if (!peer.IsServer)
                        continue;
                    ConnectToServer(peer);
                    break;
                }
            }
            else
            {
                IsEnabled = false;
                ClearUpstream();
                snapshotChannel.Dispose(); // Cancels pending RPCs on the old channel.
                updateChannel.Dispose();
                snapshotChannel = updateChannel = null;
            }
        }

        private byte[] HandleSnapshot(LegacyNetworkMessage message)
        {
            // This read-only RPC takes no arguments and can run before the client character spawns.
            if (!IsEnabled || !message.IsServer || message.Sender.IsServer || message.Payload.Length != 0)
                throw new ArgumentException("Expected an empty query from a client.");

            return EncodeCount();
        }

        private void Update()
        {
            if (!IsEnabled || !dirty || !context.Network.IsServer || Time.realtimeSinceStartup < nextBroadcast)
                return;

            // Coalesce bursts of spawn events and send at most once per second.
            // Broadcast delivers the payload to compatible client sessions.
            nextBroadcast = Time.realtimeSinceStartup + 1f;
            dirty = false;
            updateChannel.Broadcast(EncodeCount());
        }

        private byte[] EncodeCount() => Encoding.UTF8.GetBytes(localCount.ToString(CultureInfo.InvariantCulture));

        private void ConnectToServer(LegacyNetworkPeer peer)
        {
            if (upstream == peer)
                return;

            upstream = peer;
            lastReceived = -1;
            QueryServer(peer);
        }

        private async void QueryServer(LegacyNetworkPeer peer)
        {
            // Pass the upstream peer explicitly so the destination is unambiguous in host mode.
            // Retain the channel and context across the asynchronous request to identify stale replies.
            var owner = context;
            var channel = snapshotChannel;
            try
            {
                var payload = await channel.RequestAsync(Array.Empty<byte>(), peer, timeoutSeconds: 5f);
                // InvokeAsync marshals service access back to the Unity thread. Recheck that
                // the same channel and peer are still active before applying the response.
                await owner.InvokeAsync(() =>
                {
                    if (IsEnabled && snapshotChannel == channel && upstream == peer)
                        ApplyCount(payload);
                });
            }
            catch (OperationCanceledException)
            {
                // Disabling or unloading the plugin cancels the request.
            }
            catch (ObjectDisposedException) when (owner.IsDisposed)
            {
                // The context was disposed before the completed reply could be dispatched.
            }
            catch (Exception ex)
            {
                Logger.LogWarning("Spawn counter query failed: " + ex.Message);
            }
        }

        private void ReceiveUpdate(LegacyNetworkMessage message)
        {
            // Validate both the receiving side and the sender's role. Only the current
            // upstream connection can publish a counter to this client.
            if (IsEnabled && !message.IsServer && message.Sender.IsServer && upstream == message.Sender)
                ApplyCount(message.Payload);
        }

        private void ApplyCount(byte[] payload)
        {
            // The wire format is a nonnegative Int32 in UTF-8 decimal form (up to 10 bytes).
            // Keep the newest count if a snapshot arrives after a newer broadcast.
            if (payload.Length == 0 || payload.Length > 10 ||
                !int.TryParse(Encoding.UTF8.GetString(payload), NumberStyles.None, CultureInfo.InvariantCulture, out int count) ||
                count <= lastReceived)
                return;

            lastReceived = count;
            context.Logger.LogInfo($"Vehicles spawned on the server: {count}");
        }

        private void ClearUpstream()
        {
            upstream = null;
            lastReceived = -1;
        }

        private void OnDisable()
        {
            // Close the channels and let the context remove all GEAPI subscriptions.
            // The saved activation setting remains available for Unity re-enable.
            SetActive(false);
            context?.Dispose();
            context = null;
        }
    }
}
