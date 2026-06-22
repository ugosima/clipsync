package com.clipsync.app

import org.json.JSONObject

/**
 * Wire format for clipboard sync messages.
 * Sent as newline-delimited JSON over the persistent TCP socket.
 */
data class ClipMessage(
    val type: String,       // "clip" | "ping" | "pong"
    val content: String,
    val origin: String,     // "phone" | "laptop"
    val timestamp: Long
) {
    fun toJson(): String {
        val obj = JSONObject()
        obj.put("type", type)
        obj.put("content", content)
        obj.put("origin", origin)
        obj.put("timestamp", timestamp)
        return obj.toString()
    }

    companion object {
        fun fromJson(line: String): ClipMessage? {
            return try {
                val obj = JSONObject(line)
                ClipMessage(
                    type = obj.getString("type"),
                    content = obj.optString("content", ""),
                    origin = obj.optString("origin", "unknown"),
                    timestamp = obj.optLong("timestamp", System.currentTimeMillis())
                )
            } catch (e: Exception) {
                null
            }
        }

        fun clip(content: String, origin: String = "phone"): ClipMessage {
            return ClipMessage("clip", content, origin, System.currentTimeMillis())
        }

        fun ping(): ClipMessage = ClipMessage("ping", "", "phone", System.currentTimeMillis())
        fun pong(): ClipMessage = ClipMessage("pong", "", "phone", System.currentTimeMillis())
    }
}
