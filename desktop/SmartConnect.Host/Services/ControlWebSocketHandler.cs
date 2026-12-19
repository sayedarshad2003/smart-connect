using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace SmartConnect.Host.Services;

public sealed class ControlWebSocketHandler(
    PairingManager pairing,
    Win32InputInjector injector,
    AudioStreamService audioStream,
    ILogger<ControlWebSocketHandler> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task HandleAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var ws = await context.WebSockets.AcceptWebSocketAsync();
        uint? activeSessionId = null;
        var buffer = new byte[16 * 1024];

        try
        {
            while (ws.State == WebSocketState.Open)
            {
                var result = await ws.ReceiveAsync(buffer, context.RequestAborted);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }

                var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                var type = root.GetProperty("type").GetString();
                var payload = root.TryGetProperty("payload", out var p) ? p : default;

                switch (type)
                {
                    case "PAIR_REQUEST":
                    {
                        var deviceId = payload.GetProperty("deviceId").GetString() ?? "";
                        var deviceName = payload.GetProperty("deviceName").GetString() ?? "Android";
                        var platform = payload.GetProperty("platform").GetString() ?? "android";
                        var code = payload.GetProperty("pairingCode").GetString() ?? "";

                        var (ok, token, sessionId, err) = pairing.TryPair(deviceId, deviceName, platform, code);
                        if (ok)
                        {
                            activeSessionId = sessionId;
                            await SendAsync(ws, "PAIR_ACCEPT", new
                            {
                                authToken = token,
                                udpSessionId = sessionId,
                                hostDeviceId = pairing.HostDeviceId,
                                hostName = pairing.HostName
                            }, context.RequestAborted);
                        }
                        else
                        {
                            await SendAsync(ws, "PAIR_REJECT", new { reason = err }, context.RequestAborted);
                        }
                        break;
                    }

                    case "AUTH_HELLO":
                    {
                        var deviceId = payload.GetProperty("deviceId").GetString() ?? "";
                        var token = payload.GetProperty("authToken").GetString() ?? "";
                        var (ok, sessionId) = pairing.TryAuth(deviceId, token);
                        if (ok)
                        {
                            activeSessionId = sessionId;
                            await SendAsync(ws, "PAIR_ACCEPT", new
                            {
                                authToken = token,
                                udpSessionId = sessionId,
                                hostDeviceId = pairing.HostDeviceId,
                                hostName = pairing.HostName
                            }, context.RequestAborted);
                        }
                        else
                        {
                            await SendAsync(ws, "PAIR_REJECT", new { reason = "Invalid auth token" }, context.RequestAborted);
                        }
                        break;
                    }

                    case "KEY_EVENT" when activeSessionId is not null:
                    {
                        var action = payload.TryGetProperty("action", out var a) ? a.GetString() ?? "press" : "press";
                        var text = payload.TryGetProperty("text", out var t) ? t.GetString() : null;
                        var keyCode = payload.TryGetProperty("keyCode", out var k) ? k.GetString() : null;

                        if (!string.IsNullOrEmpty(text))
                        {
                            injector.SendText(text);
                        }
                        else if (Win32InputInjector.MapW3cKeyCode(keyCode) is ushort vk)
                        {
                            injector.SendVirtualKey(vk, action);
                        }
                        break;
                    }

                    case "AUDIO_START" when activeSessionId is uint sid:
                    {
                        var udpPort = payload.ValueKind == JsonValueKind.Object &&
                                      payload.TryGetProperty("udpPort", out var pPort)
                            ? pPort.GetInt32()
                            : AudioStreamService.DefaultAudioUdpPort;
                        var remoteIp = context.Connection.RemoteIpAddress;
                        if (remoteIp is not null)
                        {
                            if (remoteIp.IsIPv4MappedToIPv6)
                            {
                                remoteIp = remoteIp.MapToIPv4();
                            }
                            audioStream.StartStream(sid, remoteIp, udpPort);
                            await SendAsync(ws, "AUDIO_FORMAT", new
                            {
                                sampleRate = AudioStreamService.TargetSampleRate,
                                channels = AudioStreamService.TargetChannels,
                                bitsPerSample = AudioStreamService.TargetBitsPerSample,
                                udpPort
                            }, context.RequestAborted);
                        }
                        break;
                    }

                    case "AUDIO_STOP" when activeSessionId is uint sid:
                    {
                        audioStream.StopStream(sid);
                        break;
                    }

                    case "PING":
                        await SendAsync(ws, "PONG", new { }, context.RequestAborted);
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
        {
            logger.LogDebug("WebSocket closed: {Message}", ex.Message);
        }
        finally
        {
            if (activeSessionId is uint sid)
            {
                audioStream.StopStream(sid);
                pairing.RemoveSession(sid);
            }
        }
    }

    private static Task SendAsync(WebSocket ws, string type, object payload, CancellationToken ct)
    {
        var envelope = new
        {
            type,
            id = Guid.NewGuid().ToString("N"),
            ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            payload
        };
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(envelope, JsonOptions));
        return ws.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
    }
}
