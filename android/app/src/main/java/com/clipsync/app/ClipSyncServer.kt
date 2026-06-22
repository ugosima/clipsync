package com.clipsync.app

import android.util.Log
import java.io.BufferedReader
import java.io.IOException
import java.io.InputStreamReader
import java.io.PrintWriter
import java.net.ServerSocket
import java.net.Socket
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

/**
 * Owns a ServerSocket on a fixed port. The phone acts as the server because,
 * when hosting the hotspot, it has the stable/known gateway IP - the laptop
 * (client) connects to it rather than the other way around.
 *
 * Accepts a single laptop connection at a time. If the laptop disconnects,
 * goes back to listening for a new connection.
 */
class ClipSyncServer(
    private val port: Int,
    private val listener: Listener
) {
    interface Listener {
        fun onClientConnected()
        fun onClientDisconnected()
        fun onMessageReceived(message: ClipMessage)
        fun onServerError(error: String)
    }

    companion object {
        private const val TAG = "ClipSyncServer"
        const val DEFAULT_PORT = 58901
    }

    private val executor = Executors.newCachedThreadPool()
    private val running = AtomicBoolean(false)

    @Volatile
    private var serverSocket: ServerSocket? = null

    @Volatile
    private var clientSocket: Socket? = null

    @Volatile
    private var writer: PrintWriter? = null

    fun start() {
        if (running.get()) return
        running.set(true)
        executor.execute { acceptLoop() }
    }

    fun stop() {
        running.set(false)
        closeClient()
        try {
            serverSocket?.close()
        } catch (e: IOException) {
            // ignore
        }
        serverSocket = null
        executor.shutdownNow()
    }

    /** True if a laptop is currently connected. */
    fun isConnected(): Boolean = clientSocket != null && writer != null

    /** Send a clipboard update to the connected laptop, if any. Returns true if sent. */
    fun send(message: ClipMessage): Boolean {
        val w = writer ?: return false
        return try {
            w.println(message.toJson())
            w.flush()
            true
        } catch (e: IOException) {
            Log.w(TAG, "Send failed: ${e.message}")
            closeClient()
            false
        }
    }

    private fun acceptLoop() {
        try {
            val server = ServerSocket(port)
            serverSocket = server
            Log.i(TAG, "Listening on port $port")

            while (running.get()) {
                try {
                    val socket = server.accept()
                    Log.i(TAG, "Client connected: ${socket.inetAddress.hostAddress}")
                    handleClient(socket)
                } catch (e: IOException) {
                    if (running.get()) {
                        Log.w(TAG, "Accept failed: ${e.message}")
                    }
                }
            }
        } catch (e: IOException) {
            if (running.get()) {
                listener.onServerError("Failed to start server on port $port: ${e.message}")
            }
        }
    }

    private fun handleClient(socket: Socket) {
        closeClient() // only one client at a time

        clientSocket = socket
        val out = PrintWriter(socket.getOutputStream(), true)
        writer = out
        listener.onClientConnected()

        try {
            val reader = BufferedReader(InputStreamReader(socket.getInputStream()))
            var line: String?
            while (running.get()) {
                line = reader.readLine() ?: break
                if (line.isBlank()) continue
                val message = ClipMessage.fromJson(line)
                if (message != null) {
                    if (message.type == "ping") {
                        send(ClipMessage.pong())
                    } else if (message.type == "clip") {
                        listener.onMessageReceived(message)
                    }
                }
            }
        } catch (e: IOException) {
            Log.w(TAG, "Client read loop ended: ${e.message}")
        } finally {
            closeClient()
        }
    }

    private fun closeClient() {
        val hadClient = clientSocket != null
        try {
            writer?.close()
        } catch (e: Exception) { /* ignore */ }
        try {
            clientSocket?.close()
        } catch (e: Exception) { /* ignore */ }
        writer = null
        clientSocket = null
        if (hadClient) {
            listener.onClientDisconnected()
        }
    }
}
