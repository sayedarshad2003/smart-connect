export type PlatformKind = 'windows' | 'android' | 'ios' | 'macos' | 'linux';

export interface QrPairingPayload {
  v: 1;
  deviceId: string;
  name: string;
  ips: string[];
  wsPort: number;
  udpPort: number;
  pairingCode: string;
}

export interface WsEnvelope<T = unknown> {
  type: string;
  id: string;
  ts: number;
  payload: T;
}

export interface PairRequestPayload {
  deviceId: string;
  deviceName: string;
  platform: PlatformKind;
  pairingCode: string;
}

export interface PairAcceptPayload {
  authToken: string;
  udpSessionId: number;
  hostDeviceId: string;
  hostName: string;
}

export interface KeyEventPayload {
  action: 'down' | 'up' | 'press';
  keyCode?: string;
  text?: string;
  modifiers?: Array<'ctrl' | 'alt' | 'shift' | 'meta'>;
}

export interface ClipboardSyncPayload {
  mimeType: 'text/plain';
  content: string;
}

export interface AudioStartPayload {
  udpPort: number;
}

export interface AudioFormatPayload {
  sampleRate: number;
  channels: number;
  bitsPerSample: number;
  udpPort: number;
}

export const AUDIO_PACKET_MAGIC = 0x5341; // "SA"
export const AUDIO_PACKET_VERSION = 1;
export const AUDIO_DEFAULT_UDP_PORT = 49202;

export const INPUT_PACKET_MAGIC = 0x5343; // "SC"
export const INPUT_PACKET_VERSION = 1;
export const INPUT_PACKET_SIZE = 20;

export enum InputEventType {
  MouseMoveRel = 1,
  MouseButton = 2,
  Scroll = 3,
  TouchAbs = 4,
  KeepAlive = 5,
}

export enum MouseButtonMask {
  Left = 1 << 0,
  Right = 1 << 1,
  Middle = 1 << 2,
  Back = 1 << 3,
  Forward = 1 << 4,
}

export enum InputFlagMask {
  Down = 1 << 0,
  Up = 1 << 1,
  DoubleTap = 1 << 2,
}
