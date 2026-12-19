using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Collections.Concurrent;

namespace SmartConnect.Host.Services;

public sealed record ConnectedDevice(
    string DeviceId,
    string DeviceName,
    string Platform,
    uint UdpSessionId,
    DateTimeOffset ConnectedAt);

public sealed record PairingQrInfo(
    int V,
    string DeviceId,
    string Name,
    string[] Ips,
    int WsPort,
    int UdpPort,
    string PairingCode);

public sealed class PairingManager
{
    public const int DefaultWsPort = 49200;
    public const int DefaultUdpPort = 49201;

    private readonly ConcurrentDictionary<string, string> _trustedTokens = new();
    private readonly ConcurrentDictionary<uint, ConnectedDevice> _activeSessions = new();
    private uint _lastSeq = 0;

    public string HostDeviceId { get; } = $"win-{Environment.MachineName.ToLowerInvariant()}";
    public string HostName { get; } = Environment.MachineName;
    public string CurrentPairingCode { get; private set; } = GenerateCode();

    public void RotatePairingCode() => CurrentPairingCode = GenerateCode();

    public PairingQrInfo GetQrInfo() => new(
        V: 1,
        DeviceId: HostDeviceId,
        Name: HostName,
        Ips: GetLocalIPv4Addresses(),
        WsPort: DefaultWsPort,
        UdpPort: DefaultUdpPort,
        PairingCode: CurrentPairingCode);

    public (bool Ok, string? AuthToken, uint SessionId, string? Error) TryPair(
        string deviceId,
        string deviceName,
        string platform,
        string pairingCode)
    {
        if (!string.Equals(pairingCode, CurrentPairingCode, StringComparison.Ordinal))
        {
            return (false, null, 0, "Invalid pairing code.");
        }

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        _trustedTokens[deviceId] = token;
        var sessionId = RegisterSession(deviceId, deviceName, platform);
        RotatePairingCode();
        return (true, token, sessionId, null);
    }

    public (bool Ok, uint SessionId) TryAuth(string deviceId, string authToken, string deviceName = "Mobile", string platform = "android")
    {
        if (_trustedTokens.TryGetValue(deviceId, out var expected) &&
            CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(expected),
                System.Text.Encoding.UTF8.GetBytes(authToken)))
        {
            var sessionId = RegisterSession(deviceId, deviceName, platform);
            return (true, sessionId);
        }

        return (false, 0);
    }

    public bool IsValidUdpSession(uint sessionId, uint seq)
    {
        if (!_activeSessions.ContainsKey(sessionId))
        {
            return false;
        }

        // Allow wrap-around or newer sequence numbers; drop duplicates/stale packets.
        if (seq != 0 && seq <= _lastSeq && (_lastSeq - seq) < 1000)
        {
            return false;
        }

        _lastSeq = seq;
        return true;
    }

    public void RemoveSession(uint sessionId) => _activeSessions.TryRemove(sessionId, out _);

    public IReadOnlyCollection<ConnectedDevice> GetActiveDevices() => _activeSessions.Values.ToArray();

    private uint RegisterSession(string deviceId, string deviceName, string platform)
    {
        uint sessionId;
        do
        {
            sessionId = BitConverter.ToUInt32(RandomNumberGenerator.GetBytes(4));
        } while (sessionId == 0 || _activeSessions.ContainsKey(sessionId));

        _activeSessions[sessionId] = new ConnectedDevice(
            deviceId,
            deviceName,
            platform,
            sessionId,
            DateTimeOffset.UtcNow);
        _lastSeq = 0;
        return sessionId;
    }

    private static string GenerateCode() => RandomNumberGenerator.GetInt32(100000, 999999).ToString();

    private static string[] GetLocalIPv4Addresses()
    {
        var ips = new List<string>();
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up ||
                ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            foreach (var ua in ni.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.IsLoopback(ua.Address))
                {
                    ips.Add(ua.Address.ToString());
                }
            }
        }

        return ips.Count > 0 ? ips.ToArray() : ["127.0.0.1"];
    }
}
