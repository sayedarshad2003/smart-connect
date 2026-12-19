import React, { useState } from 'react';
import { Button, StyleSheet, Text, TextInput, View } from 'react-native';

export interface PairedSession {
  hostIp: string;
  wsPort: number;
  udpPort: number;
  hostName: string;
  udpSessionId: number;
  authToken: string;
  ws: WebSocket;
}

interface PairScreenProps {
  onConnected: (session: PairedSession) => void;
}

export function PairScreen({ onConnected }: PairScreenProps) {
  const [hostIp, setHostIp] = useState('192.168.1.42');
  const [pairingCode, setPairingCode] = useState('');
  const [status, setStatus] = useState<string>('Enter Windows host IP and 6-digit code');

  const connect = () => {
    setStatus('Connecting...');
    const wsPort = 49200;
    const udpPort = 49201;
    const ws = new WebSocket(`ws://${hostIp.trim()}:${wsPort}/ws`);

    ws.onopen = () => {
      ws.send(
        JSON.stringify({
          type: 'PAIR_REQUEST',
          id: `${Date.now()}`,
          ts: Date.now(),
          payload: {
            deviceId: 'android-device-1',
            deviceName: 'Android Phone',
            platform: 'android',
            pairingCode: pairingCode.trim(),
          },
        }),
      );
    };

    ws.onmessage = (event) => {
      try {
        const msg = JSON.parse(String(event.data));
        if (msg.type === 'PAIR_ACCEPT') {
          onConnected({
            hostIp: hostIp.trim(),
            wsPort,
            udpPort,
            hostName: msg.payload.hostName,
            udpSessionId: msg.payload.udpSessionId,
            authToken: msg.payload.authToken,
            ws,
          });
        } else if (msg.type === 'PAIR_REJECT') {
          setStatus(`Rejected: ${msg.payload?.reason ?? 'Unknown error'}`);
          ws.close();
        }
      } catch {
        setStatus('Invalid response from host');
      }
    };

    ws.onerror = () => setStatus('Connection failed. Check IP and Windows Firewall (port 49200).');
  };

  return (
    <View style={styles.container}>
      <Text style={styles.title}>Smart Connect</Text>
      <Text style={styles.subtitle}>{status}</Text>

      <Text style={styles.label}>Windows Host IP</Text>
      <TextInput
        style={styles.input}
        value={hostIp}
        onChangeText={setHostIp}
        placeholder="192.168.1.42"
        placeholderTextColor="#6b7280"
        autoCapitalize="none"
      />

      <Text style={styles.label}>6-Digit Pairing Code</Text>
      <TextInput
        style={styles.input}
        value={pairingCode}
        onChangeText={setPairingCode}
        placeholder="482910"
        placeholderTextColor="#6b7280"
        keyboardType="number-pad"
        maxLength={6}
      />

      <Button title="Connect & Pair" onPress={connect} />
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, backgroundColor: '#0b0f17', padding: 24, justifyContent: 'center' },
  title: { color: '#fff', fontSize: 28, fontWeight: '700', marginBottom: 8 },
  subtitle: { color: '#9ca3af', marginBottom: 24 },
  label: { color: '#d1d5db', marginBottom: 6, fontWeight: '600' },
  input: {
    backgroundColor: '#131a26',
    borderColor: '#1f2937',
    borderWidth: 1,
    borderRadius: 10,
    color: '#fff',
    padding: 12,
    marginBottom: 16,
  },
});
