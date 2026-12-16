package com.swiftshare.android

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import org.json.JSONArray
import org.json.JSONObject
import java.nio.charset.StandardCharsets
import java.security.KeyStore
import java.util.UUID
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/** Persists trusted Wi-Fi peers as AES-GCM protected data under an Android Keystore key. */
internal object WifiPairingStore {
    private const val PREFS = "swift_share_wifi_pairing"
    private const val LOCAL_DEVICE_ID = "local_device_id"
    private const val ENCRYPTED_PEERS = "encrypted_peers"
    private const val KEY_ALIAS = "SwiftShare.WifiPairing.v1"
    private const val IV_BYTES = 12

    fun localDeviceId(context: Context): String {
        val preferences = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
        val current = preferences.getString(LOCAL_DEVICE_ID, null)
        if (!current.isNullOrBlank() && isValidDeviceId(current)) return current
        val created = UUID.randomUUID().toString().replace("-", "")
        preferences.edit().putString(LOCAL_DEVICE_ID, created).apply()
        return created
    }

    fun all(context: Context): List<WifiPeer> {
        val encoded = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
            .getString(ENCRYPTED_PEERS, null) ?: return emptyList()
        return try {
            val payload = Base64.decode(encoded, Base64.NO_WRAP)
            if (payload.size <= IV_BYTES) return emptyList()
            val iv = payload.copyOfRange(0, IV_BYTES)
            val encrypted = payload.copyOfRange(IV_BYTES, payload.size)
            val cipher = Cipher.getInstance("AES/GCM/NoPadding")
            cipher.init(Cipher.DECRYPT_MODE, key(), GCMParameterSpec(128, iv))
            val clear = cipher.doFinal(encrypted)
            val root = JSONObject(String(clear, StandardCharsets.UTF_8))
            val list = root.optJSONArray("peers") ?: JSONArray()
            buildList {
                for (index in 0 until list.length()) {
                    val item = list.optJSONObject(index) ?: continue
                    val secret = try { Base64.decode(item.getString("secret"), Base64.NO_WRAP) }
                    catch (_: Exception) { continue }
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
            emptyList()
        }
    }

    fun find(context: Context, deviceId: String): WifiPeer? =
        all(context).firstOrNull { it.deviceId == deviceId }

    fun save(context: Context, peer: WifiPeer) {
        val secret = peer.pairingSecret ?: throw IllegalArgumentException("Pairing key is missing.")
        require(isValidDeviceId(peer.deviceId) && secret.size == 32)
        val peers = all(context).filterNot { it.deviceId == peer.deviceId } + peer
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
        val clear = JSONObject().put("peers", array).toString().toByteArray(StandardCharsets.UTF_8)
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        // Android Keystore keys created with randomizedEncryptionRequired=true
        // must generate the GCM IV internally. Supplying our own IV causes
        // InvalidAlgorithmParameterException on devices such as Huawei EMUI 12.
        cipher.init(Cipher.ENCRYPT_MODE, key())
        val iv = cipher.iv
            ?: throw IllegalStateException("Android Keystore did not provide a GCM IV.")
        require(iv.size == IV_BYTES) { "Unexpected AES-GCM IV length." }
        val encrypted = iv + cipher.doFinal(clear)
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit()
            .putString(ENCRYPTED_PEERS, Base64.encodeToString(encrypted, Base64.NO_WRAP))
            .apply()
    }

    private fun key(): SecretKey {
        val store = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        (store.getKey(KEY_ALIAS, null) as? SecretKey)?.let { return it }
        val generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore")
        generator.init(KeyGenParameterSpec.Builder(
            KEY_ALIAS,
            KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT
        ).setBlockModes(KeyProperties.BLOCK_MODE_GCM)
            .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
            .setRandomizedEncryptionRequired(true)
            .build())
        return generator.generateKey()
    }

    private fun isValidDeviceId(value: String): Boolean =
        value.length == 32 && value.all { it in '0'..'9' || it in 'a'..'f' }
}
