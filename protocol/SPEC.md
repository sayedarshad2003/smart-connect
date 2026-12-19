# Smart Connect Protocol Specification (v1)

## 1. Channels

| Channel | Transport | Default Port | Purpose |
| :--- | :--- | :--- | :--- |
| Discovery | mDNS (`_smartconnect._tcp.local.`) | `5353` | LAN host discovery |
| Control | WebSocket (`ws://` / `wss://`) | `49200` | Pairing, auth, capabilities, keyboard, clipboard, stream control |
| Realtime Input | UDP (20-byte binary, LE) | `49201` | Mouse deltas, clicks, scroll, absolute touch |
| Media / Files | UDP / HTTP | `49202` | Screen share/extend H.264 stream & chunked file transfer (Milestones 2–4) |

## 2. QR Pairing Payload

```json
{
  "v": 1,
  "deviceId": "win-...",
  "name": "DESKTOP-NAME",
  "ips": ["192.168.1.42"],
  "wsPort": 49200,
  "udpPort": 49201,
  "pairingCode": "482910"
}
```

## 3. Control Channel Envelope (JSON over WebSocket)

```json
{
  "type": "PAIR_REQUEST",
  "id": "uuid",
  "ts": 1734590000000,
  "payload": {}
}
```

### Message Types
- `PAIR_REQUEST` (`{ deviceId, deviceName, platform, pairingCode }`)
- `PAIR_ACCEPT` (`{ authToken, udpSessionId, hostDeviceId, hostName }`)
- `PAIR_REJECT` (`{ reason }`)
- `AUTH_HELLO` (`{ deviceId, authToken }`)
- `CAPS_EXCHANGE` (`{ platform, features[], displays[] }`)
- `KEY_EVENT` (`{ action: "down" | "up" | "press", keyCode?, text?, modifiers? }`)
- `CLIPBOARD_SYNC` (`{ mimeType, content }`)
- `PING` / `PONG` (`{}`)

## 4. Realtime Input Packet (20 Bytes, UDP, Little-Endian)

| Offset | Size | Type | Field | Description |
| :--- | :--- | :--- | :--- | :--- |
| `0` | 2 | `uint16` | `magic` | `0x5343` (`"SC"`) |
| `2` | 1 | `uint8` | `version` | `1` |
| `3` | 1 | `uint8` | `eventType` | `1`=MouseMoveRel, `2`=MouseButton, `3`=Scroll, `4`=TouchAbs, `5`=KeepAlive |
| `4` | 4 | `uint32` | `sessionId` | Assigned on `PAIR_ACCEPT` / `AUTH_HELLO` |
| `8` | 4 | `uint32` | `seq` | Monotonic sequence number |
| `12` | 2 | `int16` | `x` | `dx` (move), `scrollX` (scroll), or normalized `0..32767` (abs) |
| `14` | 2 | `int16` | `y` | `dy` (move), `scrollY` (scroll), or normalized `0..32767` (abs) |
| `16` | 2 | `uint16` | `buttons` | `1`=Left, `2`=Right, `4`=Middle, `8`=Back, `16`=Forward |
| `18` | 2 | `uint16` | `flags` | `1`=Down, `2`=Up, `4`=DoubleTap |
