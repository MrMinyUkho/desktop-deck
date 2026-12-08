# USB transport probe v1 (phase 1 only)

Android listens on **127.0.0.1:8765**. Windows allocates an unused local port with `adb -s SERIAL forward tcp:0 tcp:8765`. Only that forwarding is removed on exit. ADB server remains running.

One persistent TCP stream per connection. UTF-8 NDJSON, newline byte 0x0A, maximum 65,536 bytes before newline, protocol `v=1`, string `type`, unique string `id` (1–128 characters). Windows validates strict UTF-8 and depth <=16. This diagnostic is not the production protocol: Android's org.json parser still requires stricter schema/depth validation before phase 2.

Windows must start with `{"v":1,"type":"hello","id":"unique-id"}`.
Android responds `{"v":1,"type":"hello_ack","id":"unique-id","api":19,"model":"SM-T530"}` (actual values come from the device).
Windows sends `{"v":1,"type":"ping","id":"unique-id","payload":"Привет"}`; Android returns `pong` with matching ID/payload.
Tablet button sends `tablet_event` with UUID; Windows returns `event_ack` with that ID.

Android read timeout: 15s; Windows per-response timeout: 10s. The optional hold mode sends one ping per second to keep the diagnostic session alive. Disconnected button presses are disabled and not queued. Pending diagnostic event queue is bounded to 8; events are discarded on disconnect. This probe never executes Windows actions.

Socket reconnect tests open/close this single stream sequentially. They do **not** prove cable reconnection, app restart, sustained stability or end-to-end UI latency. Those are separate device checks. Later protocol work must add config/resource/state/active-screen synchronization, command acknowledgments and deduplication.
