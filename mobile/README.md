# Smart Connect Mobile (React Native + Kotlin)

## Included Files
- `src/App.tsx` — Root navigation between Pairing and Touchpad screens.
- `src/screens/PairScreen.tsx` — Connects to `SmartConnect.Host` over WebSocket (`PAIR_REQUEST`) using IP + 6-digit pairing code (or QR JSON).
- `src/screens/TouchpadScreen.tsx` — Touchpad gesture surface sending 20-byte UDP packets + remote keyboard input over WebSocket.
- `src/protocol/udpInput.ts` — JS bridge to the Kotlin `UdpInputModule`.
- `android-native/UdpInputModule.kt` & `UdpInputPackage.kt` — Kotlin native module sending 20-byte Little-Endian UDP packets via `DatagramSocket`.

## Running on Android
1. Initialize the React Native Android native shell in a fresh RN project (or copy `src/` and `android-native/` into a `npx @react-native-community/cli init SmartConnectMobile` project):
   - Copy `android-native/UdpInputModule.kt` and `android-native/UdpInputPackage.kt` into `android/app/src/main/java/com/smartconnect/`.
   - Register `UdpInputPackage()` in `MainApplication.kt`'s `getPackages()`.
2. Run `npm install` and `npx react-native run-android`.
