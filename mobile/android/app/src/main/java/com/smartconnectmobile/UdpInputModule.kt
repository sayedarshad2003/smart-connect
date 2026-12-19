package com.smartconnectmobile

import com.facebook.react.bridge.ReactApplicationContext
import com.facebook.react.bridge.ReactContextBaseJavaModule
import com.facebook.react.bridge.ReactMethod
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicInteger

class UdpInputModule(reactContext: ReactApplicationContext) :
    ReactContextBaseJavaModule(reactContext) {

    private val executor = Executors.newSingleThreadExecutor()
    private val seq = AtomicInteger(0)
    private var socket: DatagramSocket? = null
    private var targetAddress: InetAddress? = null
    private var targetPort: Int = 49201
    private var sessionId: Int = 0

    override fun getName(): String = "UdpInputModule"

    @ReactMethod
    fun configure(hostIp: String, udpPort: Int, sessionId: Int) {
        executor.execute {
            try {
                socket?.close()
                socket = DatagramSocket()
                targetAddress = InetAddress.getByName(hostIp)
                targetPort = udpPort
                this.sessionId = sessionId
                seq.set(0)
            } catch (_: Exception) {
            }
        }
    }

    @ReactMethod
    fun sendPacket(eventType: Int, x: Int, y: Int, buttons: Int, flags: Int) {
        val addr = targetAddress ?: return
        val sock = socket ?: return
        val currentSeq = seq.incrementAndGet()

        executor.execute {
            try {
                val buf = ByteBuffer.allocate(20).order(ByteOrder.LITTLE_ENDIAN)
                buf.putShort(0x5343.toShort()) // "SC"
                buf.put(1.toByte())            // version
                buf.put(eventType.toByte())    // eventType
                buf.putInt(sessionId)          // uint32 sessionId
                buf.putInt(currentSeq)         // uint32 seq
                buf.putShort(x.toShort())      // int16 x
                buf.putShort(y.toShort())      // int16 y
                buf.putShort(buttons.toShort())// uint16 buttons
                buf.putShort(flags.toShort())  // uint16 flags

                val bytes = buf.array()
                sock.send(DatagramPacket(bytes, bytes.size, addr, targetPort))
            } catch (_: Exception) {
            }
        }
    }

    @ReactMethod
    fun close() {
        executor.execute {
            socket?.close()
            socket = null
            targetAddress = null
        }
    }
}
