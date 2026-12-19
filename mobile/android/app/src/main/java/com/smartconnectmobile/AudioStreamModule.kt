package com.smartconnectmobile

import android.content.Context
import android.media.AudioAttributes
import android.media.AudioDeviceCallback
import android.media.AudioDeviceInfo
import android.media.AudioFormat
import android.media.AudioManager
import android.media.AudioTrack
import android.os.Build
import android.os.Handler
import android.os.Looper
import com.facebook.react.bridge.Arguments
import com.facebook.react.bridge.Promise
import com.facebook.react.bridge.ReactApplicationContext
import com.facebook.react.bridge.ReactContextBaseJavaModule
import com.facebook.react.bridge.ReactMethod
import com.facebook.react.bridge.WritableMap
import com.facebook.react.modules.core.DeviceEventManagerModule
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.util.concurrent.atomic.AtomicBoolean

class AudioStreamModule(private val reactContext: ReactApplicationContext) :
    ReactContextBaseJavaModule(reactContext) {

    private val audioManager =
        reactContext.getSystemService(Context.AUDIO_SERVICE) as AudioManager
    private val mainHandler = Handler(Looper.getMainLooper())
    private val receiving = AtomicBoolean(false)

    private var socket: DatagramSocket? = null
    private var audioTrack: AudioTrack? = null
    private var receiveThread: Thread? = null
    private var deviceCallback: AudioDeviceCallback? = null

    override fun getName(): String = "AudioStreamModule"

    @ReactMethod
    fun addListener(eventName: String) {
        // Required for React Native NativeEventEmitter
    }

    @ReactMethod
    fun removeListeners(count: Int) {
        // Required for React Native NativeEventEmitter
    }

    @ReactMethod
    fun getConnectedHeadset(promise: Promise) {
        try {
            promise.resolve(buildHeadsetMap())
        } catch (e: Exception) {
            promise.reject("AUDIO_ERR", e.message, e)
        }
    }

    @ReactMethod
    fun startDeviceMonitor() {
        if (deviceCallback != null) return

        val callback = object : AudioDeviceCallback() {
            override fun onAudioDevicesAdded(addedDevices: Array<out AudioDeviceInfo>?) {
                emitDeviceChanged()
            }

            override fun onAudioDevicesRemoved(removedDevices: Array<out AudioDeviceInfo>?) {
                emitDeviceChanged()
            }
        }
        deviceCallback = callback
        audioManager.registerAudioDeviceCallback(callback, mainHandler)
        emitDeviceChanged()
    }

    @ReactMethod
    fun stopDeviceMonitor() {
        deviceCallback?.let {
            audioManager.unregisterAudioDeviceCallback(it)
            deviceCallback = null
        }
    }

    @ReactMethod
    fun startReceiving(udpPort: Int) {
        if (receiving.getAndSet(true)) return

        val port = if (udpPort > 0) udpPort else 49202
        receiveThread = Thread({
            var sock: DatagramSocket? = null
            var track: AudioTrack? = null
            try {
                val sampleRate = 48000
                val channelMask = AudioFormat.CHANNEL_OUT_STEREO
                val encoding = AudioFormat.ENCODING_PCM_16BIT
                val minBuf = AudioTrack.getMinBufferSize(sampleRate, channelMask, encoding)
                val bufSize = maxOf(minBuf, 960 * 6)

                val builder = AudioTrack.Builder()
                    .setAudioAttributes(
                        AudioAttributes.Builder()
                            .setUsage(AudioAttributes.USAGE_MEDIA)
                            .setContentType(AudioAttributes.CONTENT_TYPE_MUSIC)
                            .build()
                    )
                    .setAudioFormat(
                        AudioFormat.Builder()
                            .setEncoding(encoding)
                            .setSampleRate(sampleRate)
                            .setChannelMask(channelMask)
                            .build()
                    )
                    .setBufferSizeInBytes(bufSize)
                    .setTransferMode(AudioTrack.MODE_STREAM)

                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                    builder.setPerformanceMode(AudioTrack.PERFORMANCE_MODE_LOW_LATENCY)
                }

                track = builder.build()
                audioTrack = track
                track.play()

                sock = DatagramSocket(port).apply {
                    reuseAddress = true
                    receiveBufferSize = 65536
                }
                socket = sock

                val buf = ByteArray(2048)
                val packet = DatagramPacket(buf, buf.size)

                while (receiving.get()) {
                    sock.receive(packet)
                    val len = packet.length
                    if (len <= 12) continue

                    // Check magic 0x5341 ("SA") in little-endian
                    val magic = ByteBuffer.wrap(buf, 0, 2)
                        .order(ByteOrder.LITTLE_ENDIAN)
                        .short
                        .toInt() and 0xFFFF
                    if (magic != 0x5341) continue

                    track.write(buf, 12, len - 12, AudioTrack.WRITE_BLOCKING)
                }
            } catch (_: Exception) {
                // Socket closed or stopped
            } finally {
                try {
                    track?.stop()
                    track?.release()
                } catch (_: Exception) {
                }
                try {
                    sock?.close()
                } catch (_: Exception) {
                }
                audioTrack = null
                socket = null
                receiving.set(false)
            }
        }, "SmartConnect-AudioRx").apply { start() }
    }

    @ReactMethod
    fun stopReceiving() {
        receiving.set(false)
        try {
            socket?.close()
        } catch (_: Exception) {
        }
        try {
            audioTrack?.stop()
        } catch (_: Exception) {
        }
        receiveThread = null
    }

    override fun invalidate() {
        stopReceiving()
        stopDeviceMonitor()
        super.invalidate()
    }

    private fun emitDeviceChanged() {
        if (!reactContext.hasActiveReactInstance()) return
        reactContext
            .getJSModule(DeviceEventManagerModule.RCTDeviceEventEmitter::class.java)
            .emit("onAudioDeviceChanged", buildHeadsetMap())
    }

    private fun buildHeadsetMap(): WritableMap {
        val devices = audioManager.getDevices(AudioManager.GET_DEVICES_OUTPUTS)
        var connected = false
        var kind = "none"
        var deviceName = ""

        for (dev in devices) {
            when (dev.type) {
                AudioDeviceInfo.TYPE_USB_HEADSET,
                AudioDeviceInfo.TYPE_USB_DEVICE -> {
                    connected = true
                    kind = "usb-c"
                    deviceName = dev.productName?.toString() ?: "USB-C Earbuds"
                    break
                }
                AudioDeviceInfo.TYPE_WIRED_HEADSET,
                AudioDeviceInfo.TYPE_WIRED_HEADPHONES -> {
                    connected = true
                    kind = "wired"
                    deviceName = dev.productName?.toString() ?: "Wired Earbuds"
                    break
                }
                AudioDeviceInfo.TYPE_BLUETOOTH_A2DP -> {
                    if (!connected) {
                        connected = true
                        kind = "bluetooth"
                        deviceName = dev.productName?.toString() ?: "Bluetooth Audio"
                    }
                }
            }
        }

        return Arguments.createMap().apply {
            putBoolean("connected", connected)
            putString("kind", kind)
            putString("name", deviceName)
        }
    }
}
