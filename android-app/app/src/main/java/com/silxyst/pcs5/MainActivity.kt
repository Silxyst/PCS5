// language: Kotlin, file: MainActivity.kt, target: Android 7-15 & Android TV (API 24-35)
package com.silxyst.pcs5

import android.annotation.SuppressLint
import android.app.UiModeManager
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.content.res.Configuration
import android.graphics.Color
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.Environment
import android.provider.Settings
import android.view.KeyEvent
import android.view.View
import android.view.WindowInsets
import android.view.WindowInsetsController
import android.webkit.JavascriptInterface
import android.webkit.WebChromeClient
import android.webkit.WebResourceRequest
import android.webkit.WebSettings
import android.webkit.WebView
import android.webkit.WebViewClient
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.documentfile.provider.DocumentFile
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.io.FileOutputStream
import java.util.Locale
import java.util.concurrent.Executors

class MainActivity : AppCompatActivity() {

    private lateinit var webView: WebView
    private val ioExecutor = Executors.newSingleThreadExecutor()
    private val prefs by lazy { getSharedPreferences("pcs5_android_prefs", Context.MODE_PRIVATE) }

    private val supportedExtensions = setOf("iso", "chd", "cso", "bin", "gz", "nrg")
    private val serialRegex = Regex("([A-Z]{4})[-_ ]?(\\d{3})\\.?(\\d{2})", RegexOption.IGNORE_CASE)

    private val biosPickerLauncher =
        registerForActivityResult(ActivityResultContracts.OpenDocument()) { uri: Uri? ->
            if (uri == null) return@registerForActivityResult
            ioExecutor.execute {
                val importedName = importBiosFromUri(uri)
                val quoted = if (importedName != null) JSONObject.quote(importedName) else "null"
                emitJs("window.onPcs5BiosImported && window.onPcs5BiosImported($quoted)")
            }
        }

    private val folderPickerLauncher =
        registerForActivityResult(ActivityResultContracts.OpenDocumentTree()) { uri: Uri? ->
            if (uri == null) {
                emitJs("window.onPcs5FolderPicked && window.onPcs5FolderPicked(null)")
                return@registerForActivityResult
            }
            try {
                val flags = Intent.FLAG_GRANT_READ_URI_PERMISSION or
                    Intent.FLAG_GRANT_WRITE_URI_PERMISSION
                contentResolver.takePersistableUriPermission(uri, flags)
            } catch (_: SecurityException) {
                try {
                    contentResolver.takePersistableUriPermission(
                        uri,
                        Intent.FLAG_GRANT_READ_URI_PERMISSION
                    )
                } catch (_: SecurityException) {
                    // Best-effort persistable grant on older TV Box ROMs
                }
            }
            saveFolderUri(uri.toString())
            emitJs("window.onPcs5FolderPicked && window.onPcs5FolderPicked(${JSONObject.quote(uri.toString())})")
            scanAllFoldersAsync()
        }

    @SuppressLint("SetJavaScriptEnabled")
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        webView = WebView(this).apply {
            setBackgroundColor(Color.parseColor("#05070E"))
            isFocusable = true
            isFocusableInTouchMode = true
            overScrollMode = View.OVER_SCROLL_NEVER
            settings.apply {
                javaScriptEnabled = true
                domStorageEnabled = true
                databaseEnabled = true
                allowFileAccess = true
                allowContentAccess = true
                mediaPlaybackRequiresUserGesture = false
                mixedContentMode = WebSettings.MIXED_CONTENT_ALWAYS_ALLOW
                cacheMode = WebSettings.LOAD_DEFAULT
                useWideViewPort = true
                loadWithOverviewMode = true
            }
            webChromeClient = WebChromeClient()
            webViewClient = object : WebViewClient() {
                override fun shouldOverrideUrlLoading(
                    view: WebView?,
                    request: WebResourceRequest?
                ): Boolean {
                    val url = request?.url?.toString() ?: return false
                    if (url.startsWith("file:///android_asset/")) return false
                    if (url.startsWith("http://") || url.startsWith("https://")) {
                        // Allow LAN Remote Play URLs inside the WebView
                        val host = request.url?.host.orEmpty()
                        if (isLanHost(host)) return false
                        openExternalBrowser(url)
                        return true
                    }
                    return false
                }
            }
            addJavascriptInterface(Pcs5AndroidBridge(), "Pcs5Android")
        }

        setContentView(webView)
        enableImmersiveFullscreen()
        ensureDirectStoragePermission()
        webView.loadUrl("file:///android_asset/ui/index.html")
        webView.requestFocus()
    }

    private fun ensureDirectStoragePermission() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            if (!Environment.isExternalStorageManager() && !prefs.getBoolean("asked_all_files", false)) {
                prefs.edit().putBoolean("asked_all_files", true).apply()
                try {
                    val intent = Intent(
                        Settings.ACTION_MANAGE_APP_ALL_FILES_ACCESS_PERMISSION,
                        Uri.parse("package:$packageName")
                    )
                    startActivity(intent)
                } catch (_: Exception) {
                }
            }
        }
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) enableImmersiveFullscreen()
    }

    private fun enableImmersiveFullscreen() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            window.setDecorFitsSystemWindows(false)
            window.insetsController?.let { controller ->
                controller.hide(WindowInsets.Type.statusBars() or WindowInsets.Type.navigationBars())
                controller.systemBarsBehavior =
                    WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
            }
        } else {
            @Suppress("DEPRECATION")
            window.decorView.systemUiVisibility = (
                View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY
                    or View.SYSTEM_UI_FLAG_FULLSCREEN
                    or View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
                    or View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN
                    or View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION
                    or View.SYSTEM_UI_FLAG_LAYOUT_STABLE
                )
        }
    }

    override fun dispatchKeyEvent(event: KeyEvent): Boolean {
        if (event.action == KeyEvent.ACTION_DOWN) {
            val mapped = when (event.keyCode) {
                KeyEvent.KEYCODE_DPAD_LEFT -> "ArrowLeft"
                KeyEvent.KEYCODE_DPAD_RIGHT -> "ArrowRight"
                KeyEvent.KEYCODE_DPAD_UP -> "ArrowUp"
                KeyEvent.KEYCODE_DPAD_DOWN -> "ArrowDown"
                KeyEvent.KEYCODE_DPAD_CENTER,
                KeyEvent.KEYCODE_ENTER,
                KeyEvent.KEYCODE_BUTTON_A -> "Enter"
                KeyEvent.KEYCODE_BACK,
                KeyEvent.KEYCODE_ESCAPE,
                KeyEvent.KEYCODE_BUTTON_B -> "Escape"
                KeyEvent.KEYCODE_BUTTON_X -> "KeyX"
                KeyEvent.KEYCODE_BUTTON_Y -> "KeyY"
                KeyEvent.KEYCODE_BUTTON_L1 -> "KeyQ"
                KeyEvent.KEYCODE_BUTTON_R1 -> "KeyE"
                KeyEvent.KEYCODE_BUTTON_START,
                KeyEvent.KEYCODE_MENU -> "Tab"
                else -> null
            }

            if (mapped != null) {
                // Keep typing working when an input field is focused in WebView
                val js = """
                    (function(){
                        var el = document.activeElement;
                        var isInput = el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA' || el.tagName === 'SELECT');
                        if (isInput && '$mapped' !== 'Escape') return;
                        if (window.onPcs5NativeKey) window.onPcs5NativeKey('$mapped');
                    })();
                """.trimIndent()
                emitJs(js)
                return true
            }
        }
        return super.dispatchKeyEvent(event)
    }

    private fun isLanHost(host: String): Boolean {
        return host == "localhost" ||
            host == "127.0.0.1" ||
            host.startsWith("192.168.") ||
            host.startsWith("10.") ||
            host.startsWith("172.") ||
            host.startsWith("26.") // Radmin VPN
    }

    private fun isTvDevice(): Boolean {
        val uiModeManager = getSystemService(Context.UI_MODE_SERVICE) as? UiModeManager
        val isTvMode = uiModeManager?.currentModeType == Configuration.UI_MODE_TYPE_TELEVISION
        val hasLeanback = packageManager.hasSystemFeature(PackageManager.FEATURE_LEANBACK)
        val hasNoTouch = !packageManager.hasSystemFeature(PackageManager.FEATURE_TOUCHSCREEN)
        return isTvMode || hasLeanback || hasNoTouch
    }

    private fun getBiosDir(): File {
        val base = getExternalFilesDir(null) ?: filesDir
        return File(base, "bios").apply { mkdirs() }
    }

    private fun getFirstBiosFile(): File? {
        return getBiosDir().listFiles()?.firstOrNull { it.isFile && it.length() >= 512 * 1024 }
    }

    private fun importBiosFromUri(uri: Uri): String? {
        return try {
            val doc = DocumentFile.fromSingleUri(this, uri)
            val rawName = doc?.name?.takeIf { it.isNotBlank() } ?: "ps2_bios.bin"
            val safeName = rawName.replace(Regex("[^a-zA-Z0-9._ -]"), "_")
            val dest = File(getBiosDir(), safeName)
            contentResolver.openInputStream(uri)?.use { input ->
                FileOutputStream(dest).use { output ->
                    input.copyTo(output)
                }
            } ?: return null
            if (dest.exists() && dest.length() >= 512 * 1024) dest.name else {
                dest.delete()
                null
            }
        } catch (_: Exception) {
            null
        }
    }

    private fun detectPs2Engine(): JSONObject {
        val coreFile = File(applicationInfo.nativeLibraryDir, "libemucore.so")
        val installed = coreFile.exists()
        val bios = getFirstBiosFile()
        return JSONObject().apply {
            put("installed", installed)
            put("packageName", packageName)
            put("name", "PCS5 PS2 (PCSX2 ARM64 • Vulkan)")
            put("activity", Ps2GameActivity::class.java.name)
            put("embedded", true)
            put("biosReady", bios != null)
            put("biosName", bios?.name ?: "")
        }
    }

    private fun getSavedFolderUris(): MutableList<String> {
        val raw = prefs.getString("folder_uris", "[]") ?: "[]"
        val list = mutableListOf<String>()
        try {
            val arr = JSONArray(raw)
            for (i in 0 until arr.length()) {
                val item = arr.optString(i)
                if (item.isNotBlank()) list.add(item)
            }
        } catch (_: Exception) {
        }
        return list
    }

    private fun saveFolderUri(uri: String) {
        val list = getSavedFolderUris()
        if (!list.contains(uri)) {
            list.add(uri)
            val arr = JSONArray()
            list.forEach { arr.put(it) }
            prefs.edit().putString("folder_uris", arr.toString()).apply()
        }
    }

    private fun scanAllFoldersAsync() {
        ioExecutor.execute {
            val folders = getSavedFolderUris()
            val games = JSONArray()
            val seenUris = HashSet<String>()

            for (folderUriStr in folders) {
                try {
                    val treeUri = Uri.parse(folderUriStr)
                    val root = DocumentFile.fromTreeUri(this, treeUri) ?: continue
                    scanDocumentTree(root, games, seenUris, depth = 0)
                } catch (_: Exception) {
                }
            }

            prefs.edit().putString("cached_games", games.toString()).apply()
            emitJs("window.onPcs5GamesScanned && window.onPcs5GamesScanned(${games})")
        }
    }

    private fun scanDocumentTree(
        dir: DocumentFile,
        out: JSONArray,
        seen: HashSet<String>,
        depth: Int
    ) {
        if (depth > 3) return
        val files = try {
            dir.listFiles()
        } catch (_: Exception) {
            return
        }

        for (file in files) {
            if (file.isDirectory) {
                scanDocumentTree(file, out, seen, depth + 1)
                continue
            }
            val name = file.name ?: continue
            val ext = name.substringAfterLast('.', "").lowercase(Locale.ROOT)
            if (ext !in supportedExtensions) continue
            val uriStr = file.uri.toString()
            if (!seen.add(uriStr)) continue

            val serial = extractSerial(name)
            val cleanTitle = cleanGameTitle(name)
            val coverUrl = if (serial.isNotEmpty()) {
                "https://raw.githubusercontent.com/xlenore/ps2-covers/main/covers/3d/$serial.png"
            } else {
                ""
            }

            out.put(
                JSONObject().apply {
                    put("id", uriStr.hashCode().toString())
                    put("title", cleanTitle)
                    put("fileName", name)
                    put("uri", uriStr)
                    put("ext", ext.uppercase(Locale.ROOT))
                    put("sizeBytes", file.length())
                    put("serial", serial)
                    put("coverUrl", coverUrl)
                    put("platform", "PS2")
                }
            )
        }
    }

    private fun extractSerial(fileName: String): String {
        val m = serialRegex.find(fileName) ?: return ""
        val prefix = m.groupValues[1].uppercase(Locale.ROOT)
        val part1 = m.groupValues[2]
        val part2 = m.groupValues[3]
        return "$prefix-$part1$part2"
    }

    private fun cleanGameTitle(fileName: String): String {
        var title = fileName.substringBeforeLast('.')
        title = title.replace(Regex("\\s*\\([^)]*\\)"), "")
        title = title.replace(Regex("\\s*\\[[^]]*]"), "")
        title = title.replace('_', ' ').replace(Regex("\\s+"), " ").trim()
        return if (title.isNotEmpty()) title else fileName
    }

    private fun launchGameUri(
        uriStr: String,
        title: String,
        fileName: String,
        gameId: String
    ): JSONObject {
        val coreFile = File(applicationInfo.nativeLibraryDir, "libemucore.so")
        if (!coreFile.exists()) {
            return JSONObject().apply {
                put("ok", false)
                put("error", "CORE_MISSING")
                put("message", "Núcleo PCSX2 ARM64 embutido não compatível com a arquitetura deste aparelho.")
            }
        }

        if (getFirstBiosFile() == null) {
            return JSONObject().apply {
                put("ok", false)
                put("error", "BIOS_MISSING")
                put("message", "Importe uma BIOS PS2 (.bin) clicando em '+ Importar BIOS (.bin)' antes de jogar.")
            }
        }

        return try {
            val intent = Intent(this, Ps2GameActivity::class.java).apply {
                putExtra(Ps2GameActivity.EXTRA_GAME_URI, uriStr)
                putExtra(Ps2GameActivity.EXTRA_GAME_TITLE, title)
                putExtra(Ps2GameActivity.EXTRA_GAME_FILENAME, fileName)
                putExtra(Ps2GameActivity.EXTRA_GAME_ID, gameId)
            }
            startActivity(intent)
            JSONObject().apply {
                put("ok", true)
                put("engine", "PCS5 PS2 Embutido")
            }
        } catch (ex: Exception) {
            JSONObject().apply {
                put("ok", false)
                put("error", "LAUNCH_FAILED")
                put("message", ex.message ?: "Falha ao iniciar o jogo no motor PS2 embutido.")
            }
        }
    }

    private fun openExternalBrowser(url: String) {
        try {
            val intent = Intent(Intent.ACTION_VIEW, Uri.parse(url)).apply {
                addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            }
            startActivity(intent)
        } catch (_: Exception) {
        }
    }

    private fun emitJs(script: String) {
        runOnUiThread {
            webView.evaluateJavascript(script, null)
        }
    }

    inner class Pcs5AndroidBridge {
        @JavascriptInterface
        fun getDeviceInfo(): String {
            return JSONObject().apply {
                put("version", "2.0.0")
                put("isTv", isTvDevice())
                put("model", Build.MODEL ?: "Android")
                put("manufacturer", Build.MANUFACTURER ?: "Generic")
                put("sdkInt", Build.VERSION.SDK_INT)
                put("engine", detectPs2Engine())
                put("folders", JSONArray(getSavedFolderUris()))
                put("remotePlayUrl", prefs.getString("remote_play_url", "") ?: "")
                put("lang", prefs.getString("ui_lang", "pt-BR") ?: "pt-BR")
            }.toString()
        }

        @JavascriptInterface
        fun getCachedGames(): String {
            return prefs.getString("cached_games", "[]") ?: "[]"
        }

        @JavascriptInterface
        fun pickBiosFile() {
            runOnUiThread {
                try {
                    biosPickerLauncher.launch(arrayOf("*/*"))
                } catch (_: Exception) {
                }
            }
        }

        @JavascriptInterface
        fun pickGamesFolder() {
            runOnUiThread {
                try {
                    folderPickerLauncher.launch(null)
                } catch (_: Exception) {
                    emitJs("window.onPcs5FolderPicked && window.onPcs5FolderPicked(null)")
                }
            }
        }

        @JavascriptInterface
        fun rescanGames() {
            scanAllFoldersAsync()
        }

        @JavascriptInterface
        fun clearFolders() {
            prefs.edit()
                .putString("folder_uris", "[]")
                .putString("cached_games", "[]")
                .apply()
            emitJs("window.onPcs5GamesScanned && window.onPcs5GamesScanned([])")
        }

        @JavascriptInterface
        fun launchGame(uri: String, title: String, fileName: String, gameId: String): String {
            return launchGameUri(uri, title, fileName, gameId).toString()
        }

        @JavascriptInterface
        fun checkEngine(): String {
            return detectPs2Engine().toString()
        }

        @JavascriptInterface
        fun openUrl(url: String) {
            runOnUiThread { openExternalBrowser(url) }
        }

        @JavascriptInterface
        fun saveRemotePlayUrl(url: String) {
            prefs.edit().putString("remote_play_url", url.trim()).apply()
        }

        @JavascriptInterface
        fun saveLanguage(lang: String) {
            prefs.edit().putString("ui_lang", lang).apply()
        }

        @JavascriptInterface
        fun exitApp() {
            runOnUiThread { finish() }
        }
    }
}
