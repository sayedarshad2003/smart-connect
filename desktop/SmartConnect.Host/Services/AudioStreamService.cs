using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace SmartConnect.Host.Services;

public sealed class AudioStreamService : IDisposable
{
    public const int DefaultAudioUdpPort = 49202;
    public const int TargetSampleRate = 48000;
    public const int TargetChannels = 2;
    public const int TargetBitsPerSample = 16;
    private const ushort AudioPacketMagic = 0x5341; // "SA"
    private const int ChunkBytes = 960; // 5 ms @ 48kHz stereo 16-bit (fits in single UDP MTU)

    private sealed record AudioTarget(uint SessionId, IPEndPoint EndPoint);

    private readonly ILogger<AudioStreamService> _logger;
    private readonly ConcurrentDictionary<uint, AudioTarget> _targets = new();
    private readonly object _captureLock = new();
    private readonly UdpClient _udp = new();

#pragma warning disable CS0618 // WasapiLoopbackCapture is the simplest system-wide loopback API
    private WasapiLoopbackCapture? _capture;
#pragma warning restore CS0618
    private BufferedWaveProvider? _buffered;
    private IWaveProvider? _pcm16Provider;
    private readonly byte[] _chunkBuffer = new byte[ChunkBytes];
    private int _chunkOffset;
    private uint _seq;

    public AudioStreamService(ILogger<AudioStreamService> logger)
    {
        _logger = logger;
    }

    public void StartStream(uint sessionId, IPAddress clientIp, int udpPort)
    {
        var port = udpPort > 0 ? udpPort : DefaultAudioUdpPort;
        _targets[sessionId] = new AudioTarget(sessionId, new IPEndPoint(clientIp, port));
        _logger.LogInformation("Audio stream started for session {SessionId} -> {Ip}:{Port}", sessionId, clientIp, port);
        EnsureCaptureRunning();
    }

    public void StopStream(uint sessionId)
    {
        if (_targets.TryRemove(sessionId, out _))
        {
            _logger.LogInformation("Audio stream stopped for session {SessionId}", sessionId);
        }

        if (_targets.IsEmpty)
        {
            StopCapture();
        }
    }

    private void EnsureCaptureRunning()
    {
        lock (_captureLock)
        {
            if (_capture is not null)
            {
                return;
            }

            try
            {
#pragma warning disable CS0618
                var capture = new WasapiLoopbackCapture();
#pragma warning restore CS0618
                var buffered = new BufferedWaveProvider(capture.WaveFormat)
                {
                    DiscardOnBufferOverflow = true,
                    ReadFully = false
                };

                ISampleProvider sampleProvider = buffered.ToSampleProvider();
                if (sampleProvider.WaveFormat.Channels == 1)
                {
                    sampleProvider = new MonoToStereoSampleProvider(sampleProvider);
                }
                else if (sampleProvider.WaveFormat.Channels > 2)
                {
                    var mux = new MultiplexingSampleProvider([sampleProvider], 2);
                    mux.ConnectInputToOutput(0, 0);
                    mux.ConnectInputToOutput(1, 1);
                    sampleProvider = mux;
                }

                if (sampleProvider.WaveFormat.SampleRate != TargetSampleRate)
                {
                    sampleProvider = new WdlResamplingSampleProvider(sampleProvider, TargetSampleRate);
                }

                _pcm16Provider = new SampleToWaveProvider16(sampleProvider);
                _buffered = buffered;
                _chunkOffset = 0;
                _capture = capture;

                capture.DataAvailable += OnDataAvailable;
                capture.RecordingStopped += OnRecordingStopped;
                capture.StartRecording();
                _logger.LogInformation(
                    "WASAPI loopback started ({InRate}Hz {InCh}ch -> {OutRate}Hz {OutCh}ch 16-bit)",
                    capture.WaveFormat.SampleRate,
                    capture.WaveFormat.Channels,
                    TargetSampleRate,
                    TargetChannels);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start WASAPI loopback capture");
                StopCaptureInternal();
            }
        }
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded <= 0 || _targets.IsEmpty)
        {
            return;
        }

        var buffered = _buffered;
        var pcm16 = _pcm16Provider;
        if (buffered is null || pcm16 is null)
        {
            return;
        }

        buffered.AddSamples(e.Buffer, 0, e.BytesRecorded);

        while (true)
        {
            var needed = ChunkBytes - _chunkOffset;
            var read = pcm16.Read(_chunkBuffer.AsSpan(_chunkOffset, needed));
            if (read <= 0)
            {
                break;
            }

            _chunkOffset += read;
            if (_chunkOffset == ChunkBytes)
            {
                BroadcastChunk(_chunkBuffer, ChunkBytes);
                _chunkOffset = 0;
            }
        }
    }

    private void BroadcastChunk(byte[] pcmData, int length)
    {
        var seq = Interlocked.Increment(ref _seq);
        var packet = new byte[12 + length];
        BitConverter.TryWriteBytes(packet.AsSpan(0, 2), AudioPacketMagic);
        packet[2] = 1; // version
        packet[3] = 0; // flags: 0 = PCM 16-bit LE
        BitConverter.TryWriteBytes(packet.AsSpan(8, 4), seq);
        Buffer.BlockCopy(pcmData, 0, packet, 12, length);

        foreach (var target in _targets.Values)
        {
            BitConverter.TryWriteBytes(packet.AsSpan(4, 4), target.SessionId);
            try
            {
                _udp.Send(packet, packet.Length, target.EndPoint);
            }
            catch
            {
                // Best-effort UDP audio
            }
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null)
        {
            _logger.LogWarning(e.Exception, "WASAPI loopback stopped with error");
        }
    }

    private void StopCapture()
    {
        lock (_captureLock)
        {
            StopCaptureInternal();
        }
    }

    private void StopCaptureInternal()
    {
        if (_capture is not null)
        {
            _capture.DataAvailable -= OnDataAvailable;
            _capture.RecordingStopped -= OnRecordingStopped;
            try
            {
                _capture.StopRecording();
            }
            catch
            {
                // ignore
            }
            _capture.Dispose();
            _capture = null;
        }

        _buffered = null;
        _pcm16Provider = null;
        _chunkOffset = 0;
    }

    public void Dispose()
    {
        StopCapture();
        _udp.Dispose();
    }
}
