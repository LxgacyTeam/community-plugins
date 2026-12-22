# Network

Install and enable the same build on a BCL server and a BCL client before connecting. Spawn a vehicle and watch the client BCL log. GEAPI `Vehicle.Spawned` updates the server's counter. PTAPI channel 1 supplies an initial snapshot on `Network.Ready`, and channel 2 pushes changed counts at most once per second. The server validates the empty RPC payload, and clients accept bounded numeric updates from the upstream peer. `ClientOptional` allows players without this plugin to join. Reconnect after enabling a plugin that was disabled during negotiation.
