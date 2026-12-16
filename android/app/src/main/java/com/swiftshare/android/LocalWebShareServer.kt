package com.swiftshare.android

import android.content.ContentUris
import android.content.ContentValues
import android.content.Context
import android.database.Cursor
import android.os.Environment
import android.provider.MediaStore
import org.json.JSONArray
import org.json.JSONObject
import java.io.BufferedInputStream
import java.io.ByteArrayOutputStream
import java.io.File
import java.io.FileInputStream
import java.io.IOException
import java.io.InputStream
import java.io.OutputStream
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.ServerSocket
import java.net.Socket
import java.net.SocketException
import java.net.URLDecoder
import java.net.URLEncoder
import java.nio.charset.StandardCharsets
import java.security.MessageDigest
import java.security.SecureRandom
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

/** Temporary token-protected browser transfer server. Exposes only Downloads/Swift Share. */
internal class LocalWebShareServer(context: Context, val port: Int = DEFAULT_PORT) : AutoCloseable {
    private data class SharedFile(val id: Long, val name: String, val size: Long, val mime: String) {
        fun json() = JSONObject().put("id", id.toString()).put("name", name).put("size", size).put("mimeType", mime)
    }

    private val appContext = context.applicationContext
    private val resolver = appContext.contentResolver
    private val collection = MediaStore.Downloads.EXTERNAL_CONTENT_URI
    private val relativePath = Environment.DIRECTORY_DOWNLOADS + "/Swift Share/"
    private val key = ByteArray(32).also(SecureRandom()::nextBytes).joinToString("") { "%02x".format(it) }
    private val closed = AtomicBoolean(false)
    private val workers = Executors.newFixedThreadPool(4)
    private val clients = ConcurrentHashMap.newKeySet<Socket>()
    @Volatile private var listener: ServerSocket? = null
    @Volatile private var acceptThread: Thread? = null

    fun start() {
        check(!closed.get()) { "WebShare is closed." }
        if (listener != null) return
        val server = ServerSocket()
        try {
            server.reuseAddress = true
            server.bind(InetSocketAddress(InetAddress.getByName("0.0.0.0"), port), 24)
            listener = server
            acceptThread = Thread({ acceptLoop(server) }, "SwiftShare-WebShare").apply { isDaemon = true; start() }
        } catch (error: Exception) {
            runCatching { server.close() }
            throw error
        }
    }

    fun urlFor(ipv4: String) = "http://" + ipv4 + ":" + port + "/?key=" + key

    private fun acceptLoop(server: ServerSocket) {
        while (!closed.get()) {
            try {
                val socket = server.accept()
                socket.soTimeout = 120_000
                clients.add(socket)
                try {
                    workers.execute {
                        try { handle(socket) } finally { clients.remove(socket) }
                    }
                } catch (_: RuntimeException) {
                    clients.remove(socket)
                    runCatching { socket.close() }
                }
            } catch (_: SocketException) {
                if (closed.get()) return
            } catch (_: IOException) {
                if (closed.get()) return
            }
        }
    }

    private fun handle(socket: Socket) {
        socket.use { client ->
            try {
                val input = BufferedInputStream(client.getInputStream())
                val output = client.getOutputStream()
                val request = readLine(input, 8192) ?: return
                val parts = request.split(' ', limit = 3)
                if (parts.size != 3 || !parts[2].startsWith("HTTP/1.")) {
                    respond(output, 400, "Bad Request")
                    return
                }
                val headers = readHeaders(input)
                val uri = runCatching { java.net.URI(parts[1]) }.getOrNull()
                if (uri == null) {
                    respond(output, 400, "Bad Request")
                    return
                }
                val path = uri.rawPath ?: "/"
                val query = parseQuery(uri.rawQuery)
                if (parts[0].equals("GET", true) && path == "/") {
                    if (!authorized(headers, query)) respond(output, 401, "Open the QR link shown in Swift Share.")
                    else respondBytes(output, 200, "text/html; charset=utf-8", WEB_PAGE.toByteArray(StandardCharsets.UTF_8))
                    return
                }
                if (!authorized(headers, query)) {
                    respond(output, 401, "Unauthorized")
                    return
                }

                when {
                    parts[0].equals("GET", true) && path == "/api/files" -> {
                        val files = JSONArray()
                        listFiles().forEach { files.put(it.json()) }
                        respondJson(output, 200, JSONObject().put("files", files))
                    }
                    parts[0].equals("GET", true) && path.startsWith("/api/download/") -> {
                        val id = path.substringAfterLast('/').toLongOrNull()
                        if (id == null || id <= 0) respond(output, 400, "Bad file id")
                        else download(id, output)
                    }
                    parts[0].equals("POST", true) && path == "/api/upload" -> {
                        val length = headers["content-length"]?.toLongOrNull()
                        if (length == null || length < 0) respond(output, 411, "Content-Length required")
                        else if (length > MAX_UPLOAD_BYTES) respond(output, 413, "File is too large")
                        else upload(input, output, length, query["name"].orEmpty(), headers["content-type"])
                    }
                    else -> respond(output, 404, "Not Found")
                }
            } catch (_: IOException) {
                // Browser cancelled a request or disconnected.
            } catch (error: Exception) {
                runCatching { respondJson(client.getOutputStream(), 500, JSONObject().put("error", error.message ?: "Transfer failed")) }
            }
        }
    }

    private fun authorized(headers: Map<String, String>, query: Map<String, String>): Boolean {
        val supplied = headers["x-swift-share-key"] ?: query["key"] ?: return false
        return MessageDigest.isEqual(
            supplied.toByteArray(StandardCharsets.UTF_8),
            key.toByteArray(StandardCharsets.UTF_8)
        )
    }

    private fun upload(input: InputStream, output: OutputStream, length: Long, originalName: String, contentType: String?) {
        if (originalName.isBlank()) {
            respond(output, 400, "File name required")
            return
        }
        val name = sanitizeFileName(originalName)
        val temp = File.createTempFile("swift-share-web-", ".part", appContext.cacheDir)
        try {
            copyExactly(input, temp, length)
            val mime = contentType?.substringBefore(';')?.trim()
                ?.takeIf { MIME_TYPE_REGEX.matches(it) } ?: "application/octet-stream"
            val values = ContentValues().apply {
                put(MediaStore.MediaColumns.DISPLAY_NAME, name)
                put(MediaStore.MediaColumns.MIME_TYPE, mime)
                put(MediaStore.MediaColumns.RELATIVE_PATH, relativePath)
                put(MediaStore.MediaColumns.IS_PENDING, 1)
            }
            val uri = resolver.insert(collection, values) ?: throw IOException("Cannot create destination file.")
            try {
                resolver.openOutputStream(uri, "w")?.use { target ->
                    FileInputStream(temp).use { it.copyTo(target, BUFFER_SIZE) }
                } ?: throw IOException("Cannot open destination file.")
                resolver.update(uri, ContentValues().apply { put(MediaStore.MediaColumns.IS_PENDING, 0) }, null, null)
                respondJson(output, 201, JSONObject().put("ok", true).put("name", name))
            } catch (error: Exception) {
                resolver.delete(uri, null, null)
                throw error
            }
        } finally {
            temp.delete()
        }
    }

    private fun download(id: Long, output: OutputStream) {
        val file = findFile(id)
        if (file == null) {
            respond(output, 404, "File Not Found")
            return
        }
        val uri = ContentUris.withAppendedId(collection, id)
        val input = resolver.openInputStream(uri)
        if (input == null) {
            respond(output, 404, "File Not Found")
            return
        }
        input.use {
            val encoded = URLEncoder.encode(file.name, StandardCharsets.UTF_8.name()).replace("+", "%20")
            val safeMime = file.mime.takeIf { MIME_TYPE_REGEX.matches(it) } ?: "application/octet-stream"
            val header = "HTTP/1.1 200 OK\r\n" +
                "Content-Type: " + safeMime + "\r\n" +
                "Content-Length: " + file.size + "\r\n" +
                "Content-Disposition: attachment; filename*=UTF-8''" + encoded + "\r\n" +
                "Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n"
            output.write(header.toByteArray(StandardCharsets.UTF_8))
            it.copyTo(output, BUFFER_SIZE)
            output.flush()
        }
    }

    private fun listFiles(): List<SharedFile> {
        val files = mutableListOf<SharedFile>()
        resolver.query(
            collection,
            arrayOf("_id", MediaStore.MediaColumns.DISPLAY_NAME, MediaStore.MediaColumns.SIZE, MediaStore.MediaColumns.MIME_TYPE),
            MediaStore.MediaColumns.RELATIVE_PATH + " LIKE ?",
            arrayOf(relativePath.trimEnd('/') + "%"),
            MediaStore.MediaColumns.DATE_MODIFIED + " DESC"
        )?.use { cursor -> while (cursor.moveToNext()) files += cursor.toSharedFile() }
        return files
    }

    private fun findFile(id: Long): SharedFile? {
        resolver.query(
            collection,
            arrayOf("_id", MediaStore.MediaColumns.DISPLAY_NAME, MediaStore.MediaColumns.SIZE, MediaStore.MediaColumns.MIME_TYPE),
            "_id = ? AND " + MediaStore.MediaColumns.RELATIVE_PATH + " LIKE ?",
            arrayOf(id.toString(), relativePath.trimEnd('/') + "%"),
            null
        )?.use { cursor -> if (cursor.moveToFirst()) return cursor.toSharedFile() }
        return null
    }

    private fun Cursor.toSharedFile(): SharedFile {
        fun text(column: String, fallback: String): String {
            val index = getColumnIndex(column)
            return if (index >= 0 && !isNull(index)) getString(index) ?: fallback else fallback
        }
        fun number(column: String): Long {
            val index = getColumnIndex(column)
            return if (index >= 0 && !isNull(index)) getLong(index) else 0L
        }
        return SharedFile(number("_id"), text(MediaStore.MediaColumns.DISPLAY_NAME, "file"),
            number(MediaStore.MediaColumns.SIZE), text(MediaStore.MediaColumns.MIME_TYPE, "application/octet-stream"))
    }

    private fun readHeaders(input: InputStream): Map<String, String> {
        val result = linkedMapOf<String, String>()
        var count = 0
        while (true) {
            val line = readLine(input, 8192) ?: throw IOException("Incomplete headers.")
            count += line.length
            if (count > 32 * 1024) throw IOException("Headers too large.")
            if (line.isEmpty()) break
            val split = line.indexOf(':')
            if (split > 0) result[line.substring(0, split).trim().lowercase()] = line.substring(split + 1).trim()
        }
        return result
    }

    private fun readLine(input: InputStream, max: Int): String? {
        val bytes = ByteArrayOutputStream()
        var last = -1
        while (bytes.size() <= max) {
            val value = input.read()
            if (value < 0) {
                if (bytes.size() == 0) return null
                break
            }
            if (last == 13 && value == 10) {
                val data = bytes.toByteArray()
                return if (data.isEmpty()) "" else String(data, 0, data.size - 1, StandardCharsets.ISO_8859_1)
            }
            bytes.write(value)
            last = value
        }
        if (bytes.size() > max) throw IOException("HTTP line too long.")
        return String(bytes.toByteArray(), StandardCharsets.ISO_8859_1).trimEnd('\r')
    }

    private fun parseQuery(raw: String?): Map<String, String> {
        if (raw.isNullOrBlank()) return emptyMap()
        return raw.split('&').mapNotNull { item ->
            val split = item.indexOf('=')
            val name = if (split < 0) item else item.substring(0, split)
            val value = if (split < 0) "" else item.substring(split + 1)
            runCatching {
                URLDecoder.decode(name, "UTF-8") to URLDecoder.decode(value, "UTF-8")
            }.getOrNull()
        }.toMap()
    }

    private fun respondJson(out: OutputStream, code: Int, json: JSONObject) =
        respondBytes(out, code, "application/json; charset=utf-8", json.toString().toByteArray(StandardCharsets.UTF_8))

    private fun respond(out: OutputStream, code: Int, message: String) =
        respondBytes(out, code, "text/plain; charset=utf-8", message.toByteArray(StandardCharsets.UTF_8))

    private fun respondBytes(out: OutputStream, code: Int, mime: String, body: ByteArray) {
        val reason = when (code) {
            200 -> "OK"; 201 -> "Created"; 400 -> "Bad Request"; 401 -> "Unauthorized"
            404 -> "Not Found"; 411 -> "Length Required"; 413 -> "Payload Too Large"; else -> "Error"
        }
        val header = "HTTP/1.1 " + code + " " + reason + "\r\n" +
            "Content-Type: " + mime + "\r\nContent-Length: " + body.size + "\r\n" +
            "Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n"
        out.write(header.toByteArray(StandardCharsets.UTF_8))
        out.write(body)
        out.flush()
    }

    override fun close() {
        if (!closed.compareAndSet(false, true)) return
        runCatching { listener?.close() }
        listener = null
        clients.toList().forEach { runCatching { it.close() } }
        clients.clear()
        workers.shutdownNow()
        acceptThread = null
    }

    companion object {
        const val DEFAULT_PORT = 8765
        private const val MAX_UPLOAD_BYTES = 2L * 1024L * 1024L * 1024L
        private const val BUFFER_SIZE = 32 * 1024
        private val MIME_TYPE_REGEX = Regex("[A-Za-z0-9._+-]+/[A-Za-z0-9._+-]+")

        internal fun sanitizeFileName(input: String): String {
            val safe = input.replace('/', '_').replace('\\', '_')
                .filter { it.code >= 32 && it.code != 127 }
                .trim().trim('.').take(180)
            return safe.ifBlank { "shared-file" }
        }

        private fun copyExactly(input: InputStream, destination: File, expected: Long) {
            var remaining = expected
            java.io.FileOutputStream(destination).use { out ->
                val buffer = ByteArray(BUFFER_SIZE)
                while (remaining > 0) {
                    val read = input.read(buffer, 0, minOf(buffer.size.toLong(), remaining).toInt())
                    if (read < 0) throw IOException("Upload ended before all bytes arrived.")
                    if (read > 0) {
                        out.write(buffer, 0, read)
                        remaining -= read
                    }
                }
            }
        }

        private val WEB_PAGE = """
<!doctype html><html lang="fa" dir="rtl"><head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta name="color-scheme" content="dark">
<title>Swift Share</title><style>
:root{color-scheme:dark;--bg:#081321;--panel:#102238;--line:#27435d;--text:#edf5fc;--muted:#a9bacb;--mint:#5de0b2;--blue:#58a6ff}
*{box-sizing:border-box}body{margin:0;min-height:100vh;background:radial-gradient(circle at 12% 0%,#173b4c,transparent 36%),var(--bg);color:var(--text);font-family:Tahoma,"Segoe UI",sans-serif}
.wrap{width:min(980px,100%);margin:auto;padding:32px 22px 48px}.top{display:flex;align-items:center;justify-content:space-between;gap:14px;margin-bottom:24px}
.brand{display:flex;align-items:center;gap:12px}.logo{width:46px;height:46px;border-radius:15px;background:linear-gradient(145deg,#5de0b2,#58a6ff);display:grid;place-items:center;color:#071622;font-size:24px;font-weight:900}
h1{font-size:22px;margin:0 0 5px}.sub,.hint,.count{color:var(--muted);font-size:13px}.pill{border:1px solid #286c60;background:#123b39;color:#9cf2d7;border-radius:30px;padding:8px 12px;font-size:12px}
.grid{display:grid;grid-template-columns:1fr 1fr;gap:18px}.card{background:linear-gradient(160deg,#132b42,#0e1d30);border:1px solid var(--line);border-radius:22px;padding:22px;box-shadow:0 15px 45px #0003}
h2{font-size:17px;margin:0 0 8px}.hint{line-height:1.9;margin:0 0 18px}.drop{border:1.5px dashed #43627e;border-radius:18px;padding:28px 16px;text-align:center;background:#0b1b2c}.drop.over{border-color:var(--mint);background:#10352f}
.symbol{font-size:32px;color:var(--mint);margin-bottom:8px}.drop p{color:var(--muted);font-size:13px;margin:8px 0 16px}button{border:0;border-radius:12px;padding:11px 16px;font:inherit;font-size:13px;font-weight:700;cursor:pointer;background:var(--mint);color:#082018}
button.secondary{background:#213b55;color:var(--text);border:1px solid #365570}input[type=file]{display:none}.status{min-height:24px;color:var(--mint);font-size:12px;margin-top:12px;line-height:1.7}
.listhead{display:flex;align-items:center;justify-content:space-between;gap:10px;margin-bottom:12px}.files{display:flex;flex-direction:column;gap:9px;max-height:430px;overflow:auto}
.file{display:flex;align-items:center;gap:12px;padding:12px;border:1px solid #233e58;border-radius:14px;background:#0c1b2c}.fileicon{width:38px;height:38px;border-radius:11px;background:#1a3850;display:grid;place-items:center;color:var(--blue)}
.meta{min-width:0;flex:1}.filename{font-size:13px;overflow-wrap:anywhere}.filesize{font-size:11px;color:var(--muted);margin-top:5px}.download{padding:9px 12px}.empty{padding:24px 8px;text-align:center;color:var(--muted);font-size:13px;border:1px dashed #29455f;border-radius:14px}
.footer{color:#7890a7;font-size:11px;text-align:center;margin-top:22px;line-height:1.9}@media(max-width:720px){.wrap{padding:22px 14px 35px}.grid{grid-template-columns:1fr}.top{align-items:flex-start}.pill{font-size:10px}.card{padding:18px}}
</style></head><body><main class="wrap">
<header class="top"><div class="brand"><div class="logo">S</div><div><h1>Swift Share</h1><div class="sub">انتقال مستقیم فایل بین گوشی و رایانه</div></div></div><div class="pill">● اتصال محلی و خصوصی</div></header>
<section class="grid"><article class="card"><h2>ارسال فایل به گوشی</h2><p class="hint">فایل‌ها را انتخاب کن یا داخل کادر بکش و رها کن. فایل‌ها در پوشهٔ Downloads / Swift Share ذخیره می‌شوند.</p>
<div class="drop" id="drop"><div class="symbol">⇧</div><strong>فایل‌ها را اینجا رها کن</strong><p>یا از حافظهٔ رایانه انتخاب کن</p><button type="button" id="choose">انتخاب فایل‌ها</button><input id="picker" type="file" multiple></div><div class="status" id="uploadStatus" aria-live="polite"></div></article>
<article class="card"><div class="listhead"><div><h2>فایل‌های گوشی</h2><div class="count" id="count">در حال دریافت فهرست…</div></div><button class="secondary" id="refresh" type="button">به‌روزرسانی</button></div><div class="files" id="files"><div class="empty">در حال بارگذاری…</div></div></article></section>
<div class="footer">Swift Share · انتقال در شبکهٔ محلی گوشی انجام می‌شود؛ اینترنت برای انتقال فایل لازم نیست.</div></main>
<script>
(function(){
'use strict';var key=new URLSearchParams(location.search).get('key')||'',filesEl=document.getElementById('files'),countEl=document.getElementById('count'),statusEl=document.getElementById('uploadStatus'),picker=document.getElementById('picker'),drop=document.getElementById('drop');
function headers(){return {'X-Swift-Share-Key':key};}
function sizeText(bytes){if(!bytes)return '۰ بایت';var units=['بایت','کیلوبایت','مگابایت','گیگابایت'],i=0,n=Number(bytes);while(n>=1024&&i<3){n/=1024;i++;}return new Intl.NumberFormat('fa-IR',{maximumFractionDigits:1}).format(n)+' '+units[i];}
function empty(text){filesEl.replaceChildren();var e=document.createElement('div');e.className='empty';e.textContent=text;filesEl.appendChild(e);}
async function refresh(){countEl.textContent='در حال دریافت…';try{var r=await fetch('/api/files',{headers:headers(),cache:'no-store'});if(!r.ok)throw new Error('دریافت فهرست فایل‌ها ناموفق بود.');var data=await r.json(),files=Array.isArray(data.files)?data.files:[];filesEl.replaceChildren();countEl.textContent=new Intl.NumberFormat('fa-IR').format(files.length)+' فایل';if(!files.length){empty('هنوز فایلی در پوشهٔ Swift Share وجود ندارد.');return;}
files.forEach(function(f){var row=document.createElement('div');row.className='file';var ico=document.createElement('div');ico.className='fileicon';ico.textContent='▤';var meta=document.createElement('div');meta.className='meta';var name=document.createElement('div');name.className='filename';name.textContent=f.name;var sz=document.createElement('div');sz.className='filesize';sz.textContent=sizeText(f.size);meta.append(name,sz);var btn=document.createElement('button');btn.className='download';btn.textContent='دریافت';btn.onclick=function(){var a=document.createElement('a');a.href='/api/download/'+encodeURIComponent(f.id)+'?key='+encodeURIComponent(key);a.download=f.name;document.body.appendChild(a);a.click();a.remove();};row.append(ico,meta,btn);filesEl.appendChild(row);});
}catch(e){countEl.textContent='خطا';empty(e.message||'ارتباط با گوشی برقرار نشد.');}}
function upload(file){return new Promise(function(resolve,reject){var x=new XMLHttpRequest();x.open('POST','/api/upload?name='+encodeURIComponent(file.name));x.setRequestHeader('X-Swift-Share-Key',key);x.setRequestHeader('Content-Type',file.type||'application/octet-stream');x.upload.onprogress=function(e){statusEl.textContent=e.lengthComputable?'در حال ارسال '+file.name+' · '+Math.round(e.loaded/e.total*100)+'٪':'در حال ارسال '+file.name+'…';};x.onload=function(){if(x.status>=200&&x.status<300)resolve();else reject(new Error('ارسال '+file.name+' ناموفق بود (کد '+x.status+').'));};x.onerror=function(){reject(new Error('ارتباط شبکه هنگام ارسال قطع شد.'));};x.send(file);});}
async function uploadMany(list){var files=Array.prototype.slice.call(list||[]);for(var i=0;i<files.length;i++){try{await upload(files[i]);}catch(e){statusEl.textContent=e.message;return;}}if(files.length){statusEl.textContent='ارسال فایل‌ها کامل شد.';picker.value='';refresh();}}
document.getElementById('choose').onclick=function(){picker.click();};picker.onchange=function(){uploadMany(picker.files);};document.getElementById('refresh').onclick=refresh;
['dragenter','dragover'].forEach(function(t){drop.addEventListener(t,function(e){e.preventDefault();drop.classList.add('over');});});
['dragleave','drop'].forEach(function(t){drop.addEventListener(t,function(e){e.preventDefault();drop.classList.remove('over');});});
drop.addEventListener('drop',function(e){uploadMany(e.dataTransfer.files);});refresh();
})();
</script></body></html>
""".trimIndent()
    }
}
