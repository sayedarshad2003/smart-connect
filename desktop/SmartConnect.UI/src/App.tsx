import { useEffect, useState } from 'react';
import { QRCodeSVG } from 'qrcode.react';

interface QrInfo {
  v: number;
  deviceId: string;
  name: string;
  ips: string[];
  wsPort: number;
  udpPort: number;
  pairingCode: string;
}

interface ConnectedDevice {
  deviceId: string;
  deviceName: string;
  platform: string;
  udpSessionId: number;
  connectedAt: string;
}

export default function App() {
  const [qr, setQr] = useState<QrInfo | null>(null);
  const [devices, setDevices] = useState<ConnectedDevice[]>([]);
  const [error, setError] = useState<string | null>(null);

  const fetchStatus = async () => {
    try {
      const res = await fetch('/api/status');
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      const data = await res.json();
      setQr(data.qr);
      setDevices(data.devices ?? []);
      setError(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Host unreachable');
    }
  };

  useEffect(() => {
    fetchStatus();
    const timer = setInterval(fetchStatus, 2500);
    return () => clearInterval(timer);
  }, []);

  const rotateCode = async () => {
    const res = await fetch('/api/pairing/rotate', { method: 'POST' });
    if (res.ok) {
      setQr(await res.json());
    }
  };

  return (
    <div className="container">
      <div className="header">
        <div>
          <h1 style={{ margin: 0, fontSize: 24 }}>Smart Connect</h1>
          <div className="meta">Windows Host • Milestone 1 (Touchpad &amp; Keyboard)</div>
        </div>
        <span className="badge">{error ? 'Host Offline' : 'Host Running'}</span>
      </div>

      {error && (
        <div className="card" style={{ borderColor: '#7f1d1d', marginBottom: 16 }}>
          Could not reach SmartConnect.Host ({error}). Make sure the .NET host is running on port 49200.
        </div>
      )}

      <div className="grid">
        <div className="card" style={{ textAlign: 'center' }}>
          <h2 style={{ marginTop: 0, fontSize: 18 }}>Pair Mobile Device</h2>
          {qr ? (
            <>
              <div className="qr-box">
                <QRCodeSVG value={JSON.stringify(qr)} size={210} />
              </div>
              <div className="meta">Pairing Code</div>
              <div className="code-pill">{qr.pairingCode}</div>
              <button onClick={rotateCode}>Rotate Code</button>
              <div className="meta" style={{ marginTop: 14, textAlign: 'left' }}>
                <div><strong>Host:</strong> {qr.name}</div>
                <div><strong>IPs:</strong> {qr.ips.join(', ')}</div>
                <div><strong>WS / UDP:</strong> {qr.wsPort} / {qr.udpPort}</div>
              </div>
            </>
          ) : (
            <div className="meta">Loading pairing info...</div>
          )}
        </div>

        <div className="card">
          <h2 style={{ marginTop: 0, fontSize: 18 }}>Connected Devices ({devices.length})</h2>
          {devices.length === 0 ? (
            <div className="meta">No mobile devices connected yet. Scan the QR code or enter the host IP + pairing code in the Android app.</div>
          ) : (
            devices.map((d) => (
              <div className="device-row" key={d.udpSessionId}>
                <div>
                  <div style={{ fontWeight: 600 }}>{d.deviceName}</div>
                  <div className="meta">{d.platform} • Session #{d.udpSessionId}</div>
                </div>
                <span className="badge" style={{ background: '#059669' }}>Connected</span>
              </div>
            ))
          )}

          <h3 style={{ marginTop: 28, fontSize: 15 }}>Roadmap Modules</h3>
          <div className="meta">
            <div>✅ Touchpad &amp; Remote Keyboard (UDP + WS)</div>
            <div>⬜ Clipboard &amp; File Transfer (Milestone 2)</div>
            <div>⬜ PC → Mobile Screen Share &amp; Extend (Milestone 3)</div>
            <div>⬜ Mobile → PC Screen Share &amp; Control (Milestone 4)</div>
          </div>
        </div>
      </div>
    </div>
  );
}
