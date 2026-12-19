using System.Buffers.Binary;
using System.Net.Sockets;

namespace SmartConnect.Host.Services;

/// <summary>
/// Receives 20-byte binary input packets over UDP and dispatches them to Win32InputInjector.
/// </summary>
public sealed class UdpInputService(
    PairingManager pairing,
    Win32InputInjector injector,
    ILogger<UdpInputService> logger) : BackgroundService
{
    private const ushort Magic = 0x5343; // "SC"
    private const byte ProtocolVersion = 1;
    private const int PacketSize = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var udp = new UdpClient(PairingManager.DefaultUdpPort);
        logger.LogInformation("UDP input listener started on port {Port}", PairingManager.DefaultUdpPort);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = await udp.ReceiveAsync(stoppingToken);
                var buf = result.Buffer;
                if (buf.Length < PacketSize) continue;

                ReadOnlySpan<byte> span = buf;
                ushort magic = BinaryPrimitives.ReadUInt16LittleEndian(span[0..2]);
                byte version = span[2];
                byte eventType = span[3];
                if (magic != Magic || version != ProtocolVersion) continue;

                uint sessionId = BinaryPrimitives.ReadUInt32LittleEndian(span[4..8]);
                uint seq = BinaryPrimitives.ReadUInt32LittleEndian(span[8..12]);
                if (!pairing.IsValidUdpSession(sessionId, seq)) continue;

                short x = BinaryPrimitives.ReadInt16LittleEndian(span[12..14]);
                short y = BinaryPrimitives.ReadInt16LittleEndian(span[14..16]);
                ushort buttons = BinaryPrimitives.ReadUInt16LittleEndian(span[16..18]);
                ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(span[18..20]);

                switch (eventType)
                {
                    case 1: // MouseMoveRel
                        injector.MoveMouseRelative(x, y);
                        break;
                    case 2: // MouseButton
                        injector.SendMouseButton(buttons, flags);
                        break;
                    case 3: // Scroll
                        injector.SendScroll(x, y);
                        break;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Error processing UDP input packet");
            }
        }
    }
}
