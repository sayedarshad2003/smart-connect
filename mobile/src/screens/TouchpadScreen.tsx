import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { PanResponder, Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import {
  DEFAULT_AUDIO_UDP_PORT,
  getConnectedHeadset,
  startAudioRx,
  startDeviceMonitor,
  stopAudioRx,
  type HeadsetStatus,
} from '../protocol/audioStream';
import { MouseButtons, sendMouseClick, sendMouseMove, sendScroll } from '../protocol/udpInput';
import type { PairedSession } from './PairScreen';

interface TouchpadScreenProps {
  session: PairedSession;
  onDisconnect: () => void;
}

export function TouchpadScreen({ session, onDisconnect }: TouchpadScreenProps) {
  const [textInput, setTextInput] = useState('');
  const [headset, setHeadset] = useState<HeadsetStatus>({ connected: false, kind: 'none', name: '' });
  const [audioStreaming, setAudioStreaming] = useState(false);
  const manualMutedRef = useRef(false);
  const lastPos = useRef<{ x: number; y: number } | null>(null);
  const moved = useRef(false);

  const enableAudioStream = useCallback(() => {
    startAudioRx(DEFAULT_AUDIO_UDP_PORT);
    if (session.ws.readyState === WebSocket.OPEN) {
      session.ws.send(
        JSON.stringify({
          type: 'AUDIO_START',
          id: `${Date.now()}`,
          ts: Date.now(),
          payload: { udpPort: DEFAULT_AUDIO_UDP_PORT },
        }),
      );
    }
    setAudioStreaming(true);
  }, [session.ws]);

  const disableAudioStream = useCallback(() => {
    stopAudioRx();
    if (session.ws.readyState === WebSocket.OPEN) {
      session.ws.send(
        JSON.stringify({
          type: 'AUDIO_STOP',
          id: `${Date.now()}`,
          ts: Date.now(),
          payload: {},
        }),
      );
    }
    setAudioStreaming(false);
  }, [session.ws]);

  useEffect(() => {
    const handleHeadset = (status: HeadsetStatus) => {
      setHeadset(status);
      if (status.connected && (status.kind === 'usb-c' || status.kind === 'wired')) {
        if (!manualMutedRef.current) {
          enableAudioStream();
        }
      } else if (!status.connected) {
        manualMutedRef.current = false;
        disableAudioStream();
      }
    };

    getConnectedHeadset().then(handleHeadset).catch(() => {});
    const stopMonitor = startDeviceMonitor(handleHeadset);

    return () => {
      stopMonitor();
      disableAudioStream();
    };
  }, [disableAudioStream, enableAudioStream]);

  const toggleAudio = () => {
    if (audioStreaming) {
      manualMutedRef.current = true;
      disableAudioStream();
    } else {
      manualMutedRef.current = false;
      enableAudioStream();
    }
  };

  const panResponder = useMemo(
    () =>
      PanResponder.create({
        onStartShouldSetPanResponder: () => true,
        onMoveShouldSetPanResponder: () => true,
        onPanResponderGrant: (evt) => {
          moved.current = false;
          lastPos.current = { x: evt.nativeEvent.pageX, y: evt.nativeEvent.pageY };
        },
        onPanResponderMove: (evt, gesture) => {
          if (evt.nativeEvent.touches.length === 2) {
            if (Math.abs(gesture.dy) > 4) {
              sendScroll(0, gesture.dy > 0 ? -1 : 1);
            }
            return;
          }

          if (!lastPos.current) return;
          const dx = (evt.nativeEvent.pageX - lastPos.current.x) * 1.6;
          const dy = (evt.nativeEvent.pageY - lastPos.current.y) * 1.6;
          if (Math.abs(dx) > 0.5 || Math.abs(dy) > 0.5) {
            moved.current = true;
            sendMouseMove(dx, dy);
            lastPos.current = { x: evt.nativeEvent.pageX, y: evt.nativeEvent.pageY };
          }
        },
        onPanResponderRelease: () => {
          if (!moved.current) {
            sendMouseClick(MouseButtons.Left, true, true);
          }
          lastPos.current = null;
        },
      }),
    [],
  );

  const sendText = (text: string) => {
    if (!text) return;
    session.ws.send(
      JSON.stringify({
        type: 'KEY_EVENT',
        id: `${Date.now()}`,
        ts: Date.now(),
        payload: { action: 'press', text },
      }),
    );
    setTextInput('');
  };

  const sendSpecialKey = (keyCode: string) => {
    session.ws.send(
      JSON.stringify({
        type: 'KEY_EVENT',
        id: `${Date.now()}`,
        ts: Date.now(),
        payload: { action: 'press', keyCode },
      }),
    );
  };

  return (
    <View style={styles.container}>
      <View style={styles.topBar}>
        <Text style={styles.hostLabel}>Connected: {session.hostName}</Text>
        <Pressable
          onPress={() => {
            disableAudioStream();
            onDisconnect();
          }}
          style={styles.disconnectBtn}>
          <Text style={styles.btnText}>Disconnect</Text>
        </Pressable>
      </View>

      <View style={styles.audioBar}>
        <Text style={styles.audioLabel} numberOfLines={1}>
          {headset.connected
            ? `🎧 ${headset.name || 'Earbuds'} (${headset.kind})`
            : '🔌 Plug in USB-C earbuds for PC audio'}
        </Text>
        <Pressable
          onPress={toggleAudio}
          style={[styles.audioBtn, audioStreaming ? styles.audioBtnActive : undefined]}>
          <Text style={styles.btnText}>{audioStreaming ? 'Audio On' : 'Audio Off'}</Text>
        </Pressable>
      </View>

      <View style={styles.keyboardRow}>
        <TextInput
          style={styles.keyInput}
          value={textInput}
          onChangeText={(val) => {
            setTextInput(val);
            if (val.length > 0) sendText(val);
          }}
          placeholder="Type to send text to PC..."
          placeholderTextColor="#6b7280"
        />
        <Pressable style={styles.keyBtn} onPress={() => sendSpecialKey('Backspace')}>
          <Text style={styles.btnText}>⌫</Text>
        </Pressable>
        <Pressable style={styles.keyBtn} onPress={() => sendSpecialKey('Enter')}>
          <Text style={styles.btnText}>↵</Text>
        </Pressable>
      </View>

      <View style={styles.touchpad} {...panResponder.panHandlers}>
        <Text style={styles.padHint}>Touchpad Area{'\n'}1-finger move/tap • 2-finger scroll</Text>
      </View>

      <View style={styles.buttonRow}>
        <Pressable
          style={styles.mouseBtn}
          onPressIn={() => sendMouseClick(MouseButtons.Left, true, false)}
          onPressOut={() => sendMouseClick(MouseButtons.Left, false, true)}>
          <Text style={styles.btnText}>Left Click</Text>
        </Pressable>
        <Pressable
          style={styles.mouseBtn}
          onPressIn={() => sendMouseClick(MouseButtons.Right, true, false)}
          onPressOut={() => sendMouseClick(MouseButtons.Right, false, true)}>
          <Text style={styles.btnText}>Right Click</Text>
        </Pressable>
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, backgroundColor: '#0b0f17', padding: 16 },
  topBar: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', marginBottom: 12 },
  hostLabel: { color: '#60a5fa', fontWeight: '700', fontSize: 16 },
  disconnectBtn: { backgroundColor: '#7f1d1d', paddingHorizontal: 12, paddingVertical: 6, borderRadius: 8 },
  audioBar: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    backgroundColor: '#131a26',
    borderColor: '#1f2937',
    borderWidth: 1,
    borderRadius: 10,
    paddingHorizontal: 12,
    paddingVertical: 8,
    marginBottom: 12,
    gap: 8,
  },
  audioLabel: { color: '#9ca3af', fontSize: 13, flex: 1 },
  audioBtn: { backgroundColor: '#1f2937', paddingHorizontal: 12, paddingVertical: 6, borderRadius: 8 },
  audioBtnActive: { backgroundColor: '#15803d' },
  keyboardRow: { flexDirection: 'row', gap: 8, marginBottom: 12 },
  keyInput: {
    flex: 1,
    backgroundColor: '#131a26',
    borderColor: '#1f2937',
    borderWidth: 1,
    borderRadius: 10,
    color: '#fff',
    paddingHorizontal: 12,
    paddingVertical: 8,
  },
  keyBtn: { backgroundColor: '#1f2937', paddingHorizontal: 14, justifyContent: 'center', borderRadius: 10 },
  touchpad: {
    flex: 1,
    backgroundColor: '#131a26',
    borderColor: '#1f2937',
    borderWidth: 1,
    borderRadius: 16,
    justifyContent: 'center',
    alignItems: 'center',
    marginBottom: 12,
  },
  padHint: { color: '#4b5563', textAlign: 'center', lineHeight: 22 },
  buttonRow: { flexDirection: 'row', gap: 12, height: 54 },
  mouseBtn: {
    flex: 1,
    backgroundColor: '#1e293b',
    borderRadius: 12,
    justifyContent: 'center',
    alignItems: 'center',
  },
  btnText: { color: '#fff', fontWeight: '600' },
});
