import { NativeEventEmitter, NativeModules, Platform } from 'react-native';

export interface HeadsetStatus {
  connected: boolean;
  kind: 'usb-c' | 'wired' | 'bluetooth' | 'none';
  name: string;
}

export const DEFAULT_AUDIO_UDP_PORT = 49202;

const nativeAudio = NativeModules.AudioStreamModule as
  | {
      getConnectedHeadset: () => Promise<HeadsetStatus>;
      startDeviceMonitor: () => void;
      stopDeviceMonitor: () => void;
      startReceiving: (udpPort: number) => void;
      stopReceiving: () => void;
    }
  | undefined;

const emitter = nativeAudio ? new NativeEventEmitter(nativeAudio as any) : null;

export async function getConnectedHeadset(): Promise<HeadsetStatus> {
  if (Platform.OS !== 'android' || !nativeAudio) {
    return { connected: false, kind: 'none', name: '' };
  }
  return nativeAudio.getConnectedHeadset();
}

export function startDeviceMonitor(onChange: (status: HeadsetStatus) => void): () => void {
  if (Platform.OS !== 'android' || !nativeAudio || !emitter) {
    return () => {};
  }
  const sub = emitter.addListener('onAudioDeviceChanged', (data) =>
    onChange(data as HeadsetStatus),
  );
  nativeAudio.startDeviceMonitor();
  return () => {
    sub.remove();
    nativeAudio.stopDeviceMonitor();
  };
}

export function startAudioRx(udpPort: number = DEFAULT_AUDIO_UDP_PORT): void {
  if (Platform.OS === 'android') {
    nativeAudio?.startReceiving(udpPort);
  }
}

export function stopAudioRx(): void {
  if (Platform.OS === 'android') {
    nativeAudio?.stopReceiving();
  }
}
