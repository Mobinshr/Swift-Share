package com.swiftshare.android

import android.content.Context
import android.util.Base64
import org.json.JSONArray
import org.json.JSONObject
import java.util.UUID

/**
 * Stores paired-device records as plain JSON for the v4.1.0 connectivity diagnostic.
 * Pairing secrets are not encrypted at rest and are not used to authenticate TCP sessions.
 */
internal object WifiPairingStore {
    private const val PREFS = "swift_share_wifi_pairing"
    private const val LOCAL_DEVICE_ID = "local_device_id"
    private const val PLAIN_PEERS = "peers_json"
    private const val LEGACY_ENCRYPTED_PEERS = "encrypted_peers"

    fun localDeviceId(context: Context): String {
        val preferences = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
        val current = preferences.getString(LOCAL_DEVICE_ID, null)
        if (!current.isNullOrBlank() && isValidDeviceId(current)) return current
        val created = UUID.randomUUID().toString().replace("-", "")
        preferences.edit().putString(LOCAL_DEVICE_ID, created).apply()
        return created
    }

    fun all(context: Context): List<WifiPeer> {
        val preferences = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
        // Discard the old encrypted store rather than retaining stale ciphertext or
        // depending on Android Keystore compatibility during this diagnostic release.
        preferences.edit().remove(LEGACY_ENCRYPTED_PEERS).apply()
        val json = preferences.getString(PLAIN_PEERS, null) ?: return emptyList()
        return try {
            val root = JSONObject(json)
            val list = root.optJSONArray("peers") ?: JSONArray()
            buildList {
                for (index in 0 until list.length()) {
                    val item = list.optJSONObject(index) ?: continue
                    val secret = try {
                        Base64.decode(item.getString("secret"), Base64.NO_WRAP)
                    } catch (_: Exception) {
                        continue
                    }
                    val id = item.optString("deviceId")
                    if (!isValidDeviceId(id) || secret.size != 32) continue
                    add(WifiPeer(
                        item.optString("name", "Swift Share"),
                        item.optString("host", ""),
                        item.optInt("port", WifiTransport.TCP_PORT),
                        id,
                        secret
                    ))
                }
            }
        } catch (_: Exception) {
            preferences.edit().remove(PLAIN_PEERS).apply()
            emptyList()
        }
    }

    fun find(context: Context, deviceId: String): WifiPeer? =
        all(context).firstOrNull { it.deviceId == deviceId }

    fun save(context: Context, peer: WifiPeer) {
        val secret = peer.pairingSecret ?: throw IllegalArgumentException("Pairing key is missing.")
        require(isValidDeviceId(peer.deviceId) && secret.size == 32)
        persist(context, all(context).filterNot { it.deviceId == peer.deviceId } + peer)
    }

    fun remove(context: Context, deviceId: String) {
        if (!isValidDeviceId(deviceId)) return
        persist(context, all(context).filterNot { it.deviceId == deviceId })
    }

    fun clear(context: Context) {
        persist(context, emptyList())
    }

    private fun persist(context: Context, peers: List<WifiPeer>) {
        val array = JSONArray()
        peers.forEach { item ->
            val itemSecret = item.pairingSecret ?: return@forEach
            array.put(JSONObject()
                .put("deviceId", item.deviceId)
                .put("name", item.name)
                .put("host", item.host)
                .put("port", item.port)
                .put("secret", Base64.encodeToString(itemSecret, Base64.NO_WRAP)))
        }
        val json = JSONObject().put("peers", array).toString()
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit()
            .putString(PLAIN_PEERS, json)
            .remove(LEGACY_ENCRYPTED_PEERS)
            .apply()
    }

    private fun isValidDeviceId(value: String): Boolean =
        value.length == 32 && value.all { it in '0'..'9' || it in 'a'..'f' }
}
