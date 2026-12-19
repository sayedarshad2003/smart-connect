# Smart Connect (Open Source)

Cross-device continuity application for **Windows + Android** featuring QR pairing, low-latency remote touchpad & keyboard input, clipboard sync, and audio streaming.

## Workflow & Architecture
1. **Discovery & Pairing**: `SmartConnect.Host` (.NET 9) advertises on the local network and generates a pairing QR payload displayed in `SmartConnect.UI`.
2. **Control Channel (WebSocket — Port `49200`)**: Handles pairing handshakes, device status, clipboard sync, and control messages.
3. **Realtime Input Channel (UDP — Port `49201`)**: Streams compact 20-byte binary packets from the Android app (`UdpInputModule.kt`) to the Windows host, which injects native mouse/keyboard events via Win32 `SendInput`.
4. **Audio Streaming**: Android native module (`AudioStreamModule.kt`) + TypeScript protocol layer support cross-device audio features.

## Project Structure
- `protocol/` — Communication protocol specification (`SPEC.md`) and shared TypeScript types (`messages.ts`).
- `desktop/SmartConnect.Host/` — .NET 9 Windows host service (WebSocket control server, 20-byte UDP input receiver, Win32 `SendInput` injection, pairing QR payload, and static UI server).
- `desktop/SmartConnect.UI/` — React + Vite dashboard for pairing QR code, connected devices, and live status.
- `mobile/` — React Native (TypeScript) + Kotlin Android native modules (`UdpInputModule.kt`, `AudioStreamModule.kt`) for touchpad streaming, QR/manual pairing, and keyboard input.

## Setup & Quick Start

### Prerequisites
- **Desktop Host**: .NET 9 SDK (Windows)
- **Desktop UI**: Node.js 18+ & npm
- **Mobile App**: Node.js 18+, Android SDK / Android Studio

### 1. Build & Run Desktop UI + Host
```powershell
cd desktop/SmartConnect.UI
npm install
npm run build

cd ../SmartConnect.Host
dotnet run
```
The host starts:
- WebSocket & UI server on `http://<your-lan-ip>:49200`
- UDP realtime input listener on port `49201`

### 2. Mobile App (Android)
```powershell
cd mobile
npm install
npx react-native run-android
```
Pair by scanning the QR code shown on the desktop dashboard or entering the host IP manually.
