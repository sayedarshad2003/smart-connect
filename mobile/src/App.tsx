import React, { useState } from 'react';
import { SafeAreaView, StatusBar } from 'react-native';
import { closeUdpInput, configureUdpInput } from './protocol/udpInput';
import { PairScreen, type PairedSession } from './screens/PairScreen';
import { TouchpadScreen } from './screens/TouchpadScreen';

export default function App() {
  const [session, setSession] = useState<PairedSession | null>(null);

  const handleConnected = (paired: PairedSession) => {
    configureUdpInput(paired.hostIp, paired.udpPort, paired.udpSessionId);
    setSession(paired);
  };

  const handleDisconnect = () => {
    session?.ws.close();
    closeUdpInput();
    setSession(null);
  };

  return (
    <SafeAreaView style={{ flex: 1, backgroundColor: '#0b0f17' }}>
      <StatusBar barStyle="light-content" />
      {session ? (
        <TouchpadScreen session={session} onDisconnect={handleDisconnect} />
      ) : (
        <PairScreen onConnected={handleConnected} />
      )}
    </SafeAreaView>
  );
}
