package com.clipsync.app

import android.content.BroadcastReceiver
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.View
import android.widget.Toast
import androidx.appcompat.app.AppCompatActivity
import com.clipsync.app.databinding.ActivityMainBinding
import com.google.android.material.tabs.TabLayout
import java.net.Inet4Address
import java.net.NetworkInterface
import java.util.concurrent.Executors

class MainActivity : AppCompatActivity() {

    private lateinit var binding: ActivityMainBinding
    private var serviceRunning = false
    private val networkExecutor = Executors.newSingleThreadExecutor()
    private val mainHandler = Handler(Looper.getMainLooper())

    private val statusReceiver = object : BroadcastReceiver() {
        override fun onReceive(context: Context?, intent: Intent?) {
            val connected = intent?.getBooleanExtra(
                ClipboardForegroundService.EXTRA_CONNECTED, false
            ) ?: false
            renderConnectionStatus(connected)
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        binding = ActivityMainBinding.inflate(layoutInflater)
        setContentView(binding.root)

        setupTabs()

        binding.ipValue.text = "${getLocalIpAddress()} : ${ClipSyncServer.DEFAULT_PORT}"

        binding.pasteButton.setOnClickListener {
            pasteClipboardIntoField()
        }

        binding.sendComposedButton.setOnClickListener {
            sendComposedText()
        }

        binding.serviceToggleButton.setOnClickListener {
            if (serviceRunning) stopClipSyncService() else startClipSyncService()
        }

        renderConnectionStatus(connected = false)
    }

    private fun setupTabs() {
        binding.tabLayout.addOnTabSelectedListener(object : TabLayout.OnTabSelectedListener {
            override fun onTabSelected(tab: TabLayout.Tab?) {
                when (tab?.position) {
                    0 -> {
                        binding.connectionContainer.visibility = View.VISIBLE
                        binding.transferContainer.visibility = View.GONE
                    }
                    1 -> {
                        binding.connectionContainer.visibility = View.GONE
                        binding.transferContainer.visibility = View.VISIBLE
                    }
                }
            }

            override fun onTabUnselected(tab: TabLayout.Tab?) {}
            override fun onTabReselected(tab: TabLayout.Tab?) {}
        })
    }

    override fun onResume() {
        super.onResume()
        val filter = IntentFilter(ClipboardForegroundService.BROADCAST_STATUS)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            registerReceiver(statusReceiver, filter, Context.RECEIVER_NOT_EXPORTED)
        } else {
            registerReceiver(statusReceiver, filter)
        }
        serviceRunning = ClipboardForegroundService.instance != null
        updateToggleButtonLabel()
        autoFillFromClipboard()
    }

    override fun onPause() {
        super.onPause()
        unregisterReceiver(statusReceiver)
    }

    override fun onDestroy() {
        super.onDestroy()
        networkExecutor.shutdown()
    }

    private fun startClipSyncService() {
        val intent = Intent(this, ClipboardForegroundService::class.java)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            startForegroundService(intent)
        } else {
            startService(intent)
        }
        serviceRunning = true
        updateToggleButtonLabel()
    }

    private fun stopClipSyncService() {
        stopService(Intent(this, ClipboardForegroundService::class.java))
        serviceRunning = false
        updateToggleButtonLabel()
        renderConnectionStatus(connected = false)
    }

    private fun updateToggleButtonLabel() {
        binding.serviceToggleButton.text =
            if (serviceRunning) "Stop ClipSync" else "Start ClipSync"
    }

    private fun renderConnectionStatus(connected: Boolean) {
        binding.statusText.text = if (connected) "Connected to laptop" else "Waiting for laptop..."
        binding.statusDot.setBackgroundResource(
            if (connected) R.drawable.status_dot_connected else R.drawable.status_dot
        )
    }

    /** Called on every resume - fills the field with whatever's on the clipboard right now,
     *  but only if the field is currently empty, so we don't clobber something you're mid-edit on. */
    private fun autoFillFromClipboard() {
        if (binding.composeEditText.text?.isNotEmpty() == true) return
        val text = readClipboardText() ?: return
        binding.composeEditText.setText(text)
    }

    /** Paste button - explicitly overwrites the field with the current clipboard, even if not empty. */
    private fun pasteClipboardIntoField() {
        val text = readClipboardText()
        if (text == null) {
            Toast.makeText(this, "Clipboard is empty", Toast.LENGTH_SHORT).show()
            return
        }
        binding.composeEditText.setText(text)
        binding.composeEditText.setSelection(text.length)
    }

    private fun readClipboardText(): String? {
        val clipboardManager = getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
        val clip = clipboardManager.primaryClip
        if (clip == null || clip.itemCount == 0) return null
        return clip.getItemAt(0).coerceToText(this)?.toString()?.takeIf { it.isNotBlank() }
    }

    private fun sendComposedText() {
        // If the field has something in it (typed, pasted, or auto-filled),
        // send that. If it's empty, fall back to a fresh clipboard read right
        // now - this covers copying something new while ClipSync is already
        // open in the foreground, where auto-fill (which only runs on resume)
        // wouldn't have picked it up yet.
        val fieldText = binding.composeEditText.text?.toString()?.takeIf { it.isNotBlank() }
        val text = fieldText ?: readClipboardText()

        if (text.isNullOrBlank()) {
            Toast.makeText(this, "Nothing to send - field and clipboard are both empty", Toast.LENGTH_SHORT).show()
            return
        }

        val service = ClipboardForegroundService.instance
        if (service == null) {
            Toast.makeText(this, "Start ClipSync first", Toast.LENGTH_SHORT).show()
            return
        }

        // The actual socket write is blocking I/O, so it must NOT run on the
        // main thread - Android throws NetworkOnMainThreadException if it
        // does. Dispatch it to a background thread, then hop back to the
        // main thread to show the result.
        networkExecutor.execute {
            val sent = service.sendClipToLaptop(text)
            mainHandler.post {
                val message = if (sent) "Sent to laptop" else "Not connected to laptop yet"
                Toast.makeText(this, message, Toast.LENGTH_SHORT).show()
            }
        }
    }

    /**
     * Returns the phone's IP on the current network (the hotspot gateway IP when
     * hotspot is active). Falls back to the well-known Android hotspot default
     * if no interface address is found yet.
     */
    private fun getLocalIpAddress(): String {
        try {
            val interfaces = NetworkInterface.getNetworkInterfaces()
            while (interfaces.hasMoreElements()) {
                val iface = interfaces.nextElement()
                val addresses = iface.inetAddresses
                while (addresses.hasMoreElements()) {
                    val addr = addresses.nextElement()
                    if (!addr.isLoopbackAddress && addr is Inet4Address) {
                        val host = addr.hostAddress ?: continue
                        // Hotspot interfaces are typically named ap0, wlan-ap, swlan0, etc.
                        if (iface.name.contains("ap") || iface.name.contains("wlan")) {
                            return host
                        }
                    }
                }
            }
        } catch (e: Exception) {
            // fall through to default below
        }
        return "192.168.43.1"
    }
}
