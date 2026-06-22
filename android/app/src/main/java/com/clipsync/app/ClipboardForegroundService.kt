package com.clipsync.app

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.IBinder
import android.util.Log
import androidx.core.app.NotificationCompat

/**
 * Long-running foreground service that:
 *  - Owns the ClipSyncServer (TCP server, listens for the laptop).
 *  - Writes incoming clipboard content from the laptop into the Android clipboard.
 *  - Exposes sendClipToLaptop() for MainActivity to push the current clipboard
 *    content to the connected laptop.
 *
 * Started by MainActivity and kept alive via a persistent notification, as
 * required for any Android foreground service.
 */
class ClipboardForegroundService : Service(), ClipSyncServer.Listener {

    companion object {
        const val CHANNEL_ID = "clipsync_channel"
        const val NOTIFICATION_ID = 1001

        const val ACTION_SEND_CLIP = "com.clipsync.app.ACTION_SEND_CLIP"
        const val EXTRA_CLIP_CONTENT = "extra_clip_content"

        const val BROADCAST_STATUS = "com.clipsync.app.STATUS_CHANGED"
        const val EXTRA_CONNECTED = "extra_connected"

        private const val TAG = "ClipboardFgService"

        @Volatile
        var instance: ClipboardForegroundService? = null
            private set
    }

    private lateinit var server: ClipSyncServer
    private lateinit var clipboardManager: ClipboardManager

    override fun onCreate() {
        super.onCreate()
        instance = this
        clipboardManager = getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
        server = ClipSyncServer(ClipSyncServer.DEFAULT_PORT, this)
        createNotificationChannel()
    }

    private val backgroundExecutor = java.util.concurrent.Executors.newSingleThreadExecutor()

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        startForeground(NOTIFICATION_ID, buildNotification(connected = false))
        server.start()

        if (intent?.action == ACTION_SEND_CLIP) {
            val content = intent.getStringExtra(EXTRA_CLIP_CONTENT)
            if (!content.isNullOrEmpty()) {
                // Dispatch off the main thread - sendClipToLaptop performs a
                // blocking socket write, which would throw
                // NetworkOnMainThreadException if run directly here.
                backgroundExecutor.execute { sendClipToLaptop(content) }
            }
        }

        return START_STICKY
    }

    override fun onDestroy() {
        super.onDestroy()
        server.stop()
        backgroundExecutor.shutdown()
        instance = null
    }

    override fun onBind(intent: Intent?): IBinder? = null

    /** Called from MainActivity when the user taps "Send Clipboard to Laptop". */
    fun sendClipToLaptop(content: String): Boolean {
        if (ClipboardEchoGuard.isEcho(content)) {
            Log.d(TAG, "sendClipToLaptop: skipped, is echo")
            return false // this is our own echo from a remote write, don't re-send
        }
        val connected = server.isConnected()
        Log.i(TAG, "sendClipToLaptop: server.isConnected()=$connected, sending...")
        val sent = server.send(ClipMessage.clip(content, origin = "phone"))
        Log.i(TAG, "sendClipToLaptop: server.send() returned $sent")
        return sent
    }

    fun isLaptopConnected(): Boolean = server.isConnected()

    // ---- ClipSyncServer.Listener ----

    override fun onClientConnected() {
        updateNotification(connected = true)
        broadcastStatus(connected = true)
    }

    override fun onClientDisconnected() {
        updateNotification(connected = false)
        broadcastStatus(connected = false)
    }

    override fun onMessageReceived(message: ClipMessage) {
        Log.i(TAG, "onMessageReceived from laptop: \"${message.content}\"")
        // Content arrived from the laptop - write it into the Android clipboard.
        ClipboardEchoGuard.markIncoming(message.content)
        val clip = ClipData.newPlainText("clipsync", message.content)
        clipboardManager.setPrimaryClip(clip)
    }

    override fun onServerError(error: String) {
        updateNotification(connected = false, errorText = error)
    }

    // ---- notification plumbing ----

    private fun createNotificationChannel() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val channel = NotificationChannel(
                CHANNEL_ID,
                "ClipSync",
                NotificationManager.IMPORTANCE_LOW
            ).apply {
                description = "Keeps clipboard sync running with your laptop"
            }
            val manager = getSystemService(NotificationManager::class.java)
            manager.createNotificationChannel(channel)
        }
    }

    private fun buildNotification(connected: Boolean, errorText: String? = null): Notification {
        val openIntent = Intent(this, MainActivity::class.java)
        val pendingIntent = PendingIntent.getActivity(
            this, 0, openIntent,
            PendingIntent.FLAG_IMMUTABLE
        )

        val text = when {
            errorText != null -> errorText
            connected -> "Connected to laptop"
            else -> "Waiting for laptop to connect..."
        }

        return NotificationCompat.Builder(this, CHANNEL_ID)
            .setContentTitle("ClipSync")
            .setContentText(text)
            .setSmallIcon(android.R.drawable.ic_menu_share)
            .setContentIntent(pendingIntent)
            .setOngoing(true)
            .setPriority(NotificationCompat.PRIORITY_LOW)
            .build()
    }

    private fun updateNotification(connected: Boolean, errorText: String? = null) {
        val manager = getSystemService(NotificationManager::class.java)
        manager.notify(NOTIFICATION_ID, buildNotification(connected, errorText))
    }

    private fun broadcastStatus(connected: Boolean) {
        val intent = Intent(BROADCAST_STATUS)
        intent.putExtra(EXTRA_CONNECTED, connected)
        intent.setPackage(packageName)
        sendBroadcast(intent)
    }
}
