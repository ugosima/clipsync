package com.clipsync.app

/**
 * Prevents infinite ping-pong loops.
 *
 * When we receive clipboard content from the laptop and write it into the
 * Android clipboard ourselves, that write triggers a clipboard-changed event
 * just like a real user copy would. Without this guard, our own send logic
 * service would immediately pick that change back up and re-send it to the
 * laptop, which would set its clipboard again, which would echo back... forever.
 *
 * Strategy: remember the last content we set programmatically (and a short time
 * window). If an observed clipboard change matches it, treat it as our own echo
 * and swallow it instead of re-broadcasting.
 */
object ClipboardEchoGuard {

    @Volatile
    private var lastRemoteContent: String? = null

    @Volatile
    private var lastRemoteSetAt: Long = 0L

    private const val ECHO_WINDOW_MS = 2000L

    /** Call right before we programmatically set the clipboard from a remote message. */
    fun markIncoming(content: String) {
        lastRemoteContent = content
        lastRemoteSetAt = System.currentTimeMillis()
    }

    /**
     * Call when we observe a clipboard change locally.
     * Returns true if this change should be SUPPRESSED (i.e. it's our own echo).
     */
    fun isEcho(content: String): Boolean {
        val remote = lastRemoteContent ?: return false
        val withinWindow = System.currentTimeMillis() - lastRemoteSetAt < ECHO_WINDOW_MS
        return withinWindow && remote == content
    }
}
