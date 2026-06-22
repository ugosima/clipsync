package com.clipsync.app

import android.app.Activity
import android.content.Intent
import android.os.Bundle
import android.widget.Toast
import java.util.concurrent.Executors

/**
 * Receives text shared from other apps via Android's Share sheet (the
 * floating "Share" option that appears after selecting text in most apps).
 * This bypasses the clipboard entirely - the text comes straight from the
 * Intent, so there's no focus restriction to work around at all.
 *
 * Deliberately minimal: no real UI, just a transparent/dialog theme (see
 * manifest), so sharing feels instant rather than launching the full app.
 */
class ShareReceiverActivity : Activity() {

    private val networkExecutor = Executors.newSingleThreadExecutor()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        val sharedText = if (intent?.action == Intent.ACTION_SEND && intent.type == "text/plain") {
            intent.getStringExtra(Intent.EXTRA_TEXT)
        } else {
            null
        }

        if (sharedText.isNullOrBlank()) {
            Toast.makeText(this, "Nothing to send", Toast.LENGTH_SHORT).show()
            finish()
            return
        }

        val service = ClipboardForegroundService.instance
        if (service == null) {
            Toast.makeText(this, "Start ClipSync first", Toast.LENGTH_SHORT).show()
            finish()
            return
        }

        // Same threading rule as MainActivity's manual send: the socket
        // write is blocking I/O and must not run on the main thread.
        networkExecutor.execute {
            val sent = service.sendClipToLaptop(sharedText)
            runOnUiThread {
                val message = if (sent) "Sent to laptop" else "Not connected to laptop yet"
                Toast.makeText(this, message, Toast.LENGTH_SHORT).show()
                finish()
            }
        }
    }

    override fun onDestroy() {
        super.onDestroy()
        networkExecutor.shutdown()
    }
}
