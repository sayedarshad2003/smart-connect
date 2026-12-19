import { NativeModules } from 'react-native';

interface NativeUdpInputSpec {
  configure(hostIp: string, udpPort: number, sessionId: number): void;
  sendPacket(eventType: number, x: number, y: number, buttons: number, flags: number): void;
  close(): void;
}

const NativeUdpInput: NativeUdpInputSpec | undefined = NativeModules.UdpInputModule;

export const InputEventType = {
  MouseMoveRel: 1,
  MouseButton: 2,
  Scroll: 3,
  TouchAbs: 4,
  KeepAlive: 5,
} as const;

export const MouseButtons = {
  Left: 1 << 0,
  Right: 1 << 1,
  Middle: 1 << 2,
} as const;

export const InputFlags = {
  Down: 1 << 0,
  Up: 1 << 1,
  DoubleTap: 1 << 2,
} as const;

export function configureUdpInput(hostIp: string, udpPort: number, sessionId: number): void {
  NativeUdpInput?.configure(hostIp, udpPort, sessionId);
}

export function sendMouseMove(dx: number, dy: number): void {
  const clampedX = Math.max(-32767, Math.min(32767, Math.round(dx)));
  const clampedY = Math.max(-32767, Math.min(32767, Math.round(dy)));
  if (clampedX === 0 && clampedY === 0) return;
  NativeUdpInput?.sendPacket(InputEventType.MouseMoveRel, clampedX, clampedY, 0, 0);
}

export function sendMouseClick(button: number, down: boolean, up: boolean): void {
  const flags = (down ? InputFlags.Down : 0) | (up ? InputFlags.Up : 0);
  NativeUdpInput?.sendPacket(InputEventType.MouseButton, 0, 0, button, flags);
}

export function sendScroll(wheelX: number, wheelY: number): void {
  NativeUdpInput?.sendPacket(InputEventType.Scroll, Math.round(wheelX), Math.round(wheelY), 0, 0);
}

export function closeUdpInput(): void {
  NativeUdpInput?.close();
}
