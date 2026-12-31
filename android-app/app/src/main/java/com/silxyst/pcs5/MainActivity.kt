// language: Kotlin, file: MainActivity.kt, target: PCS5 Remote Play for Android & TV Box (API 24-35)
package com.silxyst.pcs5

import android.annotation.SuppressLint
import android.app.UiModeManager
import android.content.Context
import android.content.pm.PackageManager
import android.content.res.Configuration
import android.graphics.Color
import android.os.Build
import android.os.Bundle
import android.view.KeyEvent
import android.view.View
import android.view.WindowInsets
import android.view.WindowInsetsController
import android.view.WindowManager
import android.webkit.JavascriptInterface
import android.webkit.WebChromeClient
import android.webkit.WebSettings
import android.webkit.WebView
import android.webkit.WebViewClient
import androidx.appcompat.app.AppCompatActivity
import org.json.JSONArray
import org.json.JSONObject
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetAddress
import java.net.SocketTimeoutException
import java.util.concurrent.Executors

class MainActivity : AppCompatActivity() {

    private lateinit var webView: WebView
    private val ioExecutor = Executors.newSingleThreadExecutor()
    private val prefs by lazy { getSharedPreferences("pcs5_remote_play_prefs", Context.MODE_PRIVATE) }

    @SuppressLint("SetJavaScriptEnabled")
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)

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
                mediaPlaybackRequiresUserGesture = false
                mixedContentMode = WebSettings.MIXED_CONTENT_ALWAYS_ALLOW
                cacheMode = WebSettings.LOAD_DEFAULT
                useWideViewPort = true
                loadWithOverviewMode = true
            }
            webChromeClient = WebChromeClient()
            webViewClient = WebViewClient()
            addJavascriptInterface(RemotePlayBridge(), "Pcs5Remote")
        }

        setContentView(webView)
        enableImmersiveFullscreen()
        webView.loadUrl("file:///android_asset/ui/index.html")
        webView.requestFocus()
    }

    override fun onDestroy() {
        ioExecutor.shutdownNow()
        super.onDestroy()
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
        val isDown = event.action == KeyEvent.ACTION_DOWN
        val isUp = event.action == KeyEvent.ACTION_UP
        if (!isDown && !isUp) return super.dispatchKeyEvent(event)

        val button = when (event.keyCode) {
            KeyEvent.KEYCODE_DPAD_UP -> "UP"
            KeyEvent.KEYCODE_DPAD_DOWN -> "DOWN"
            KeyEvent.KEYCODE_DPAD_LEFT -> "LEFT"
            KeyEvent.KEYCODE_DPAD_RIGHT -> "RIGHT"
            KeyEvent.KEYCODE_DPAD_CENTER,
            KeyEvent.KEYCODE_ENTER,
            KeyEvent.KEYCODE_BUTTON_A -> "CROSS"
            KeyEvent.KEYCODE_BACK,
            KeyEvent.KEYCODE_ESCAPE,
            KeyEvent.KEYCODE_BUTTON_B -> "CIRCLE"
            KeyEvent.KEYCODE_BUTTON_X -> "SQUARE"
            KeyEvent.KEYCODE_BUTTON_Y -> "TRIANGLE"
            KeyEvent.KEYCODE_BUTTON_L1 -> "L1"
            KeyEvent.KEYCODE_BUTTON_R1 -> "R1"
            KeyEvent.KEYCODE_BUTTON_L2 -> "L2"
            KeyEvent.KEYCODE_BUTTON_R2 -> "R2"
            KeyEvent.KEYCODE_BUTTON_START,
            KeyEvent.KEYCODE_MENU -> "START"
            KeyEvent.KEYCODE_BUTTON_SELECT -> "SELECT"
            else -> null
        }

        if (button != null) {
            if (isDown && event.repeatCount > 0) return true
            val js = """
                (function(){
                    var el = document.activeElement;
                    var isInput = el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA');
                    if (isInput && '$button' !== 'CIRCLE') return;
                    if (window.onPcs5RemoteKey) window.onPcs5RemoteKey('$button', $isDown);
                })();
            """.trimIndent()
            emitJs(js)
            return true
        }
        return super.dispatchKeyEvent(event)
    }

    private fun isTvDevice(): Boolean {
        val uiModeManager = getSystemService(Context.UI_MODE_SERVICE) as? UiModeManager
        val isTvMode = uiModeManager?.currentModeType == Configuration.UI_MODE_TYPE_TELEVISION
        val hasLeanback = packageManager.hasSystemFeature(PackageManager.FEATURE_LEANBACK)
        val hasNoTouch = !packageManager.hasSystemFeature(PackageManager.FEATURE_TOUCHSCREEN)
        return isTvMode || hasLeanback || hasNoTouch
    }

    private fun discoverLanPcsAsync() {
        ioExecutor.execute {
            val found = JSONArray()
            val seenHosts = HashSet<String>()
            var socket: DatagramSocket? = null
            try {
                socket = DatagramSocket().apply {
                    broadcast = true
                    soTimeout = 1400
                }
                val probe = "PCS5_DISCOVER".toByteArray(Charsets.UTF_8)
                val packet = DatagramPacket(
                    probe,
                    probe.size,
                    InetAddress.getByName("255.255.255.255"),
                    5179
                )
                socket.send(packet)

                val buf = ByteArray(2048)
                val deadline = System.currentTimeMillis() + 1800
                while (System.currentTimeMillis() < deadline) {
                    val reply = DatagramPacket(buf, buf.size)
                    try {
                        socket.receive(reply)
                        val text = String(reply.data, 0, reply.length, Charsets.UTF_8)
                        val obj = JSONObject(text)
                        if (obj.optString("service") == "PCS5_REMOTE_PLAY") {
                            val ip = reply.address.hostAddress ?: continue
                            if (seenHosts.add(ip)) {
                                obj.put("ip", ip)
                                found.put(obj)
                            }
                        }
                    } catch (_: SocketTimeoutException) {
                        break
                    }
                }
            } catch (_: Exception) {
            } finally {
                try {
                    socket?.close()
                } catch (_: Exception) {
                }
            }
            emitJs("window.onPcs5Discovered && window.onPcs5Discovered($found)")
        }
    }

    private fun emitJs(script: String) {
        runOnUiThread {
            webView.evaluateJavascript(script, null)
        }
    }

    inner class RemotePlayBridge {
        @JavascriptInterface
        fun getDeviceInfo(): String {
            return JSONObject().apply {
                put("version", "2.1.0")
                put("isTv", isTvDevice())
                put("model", Build.MODEL ?: "Android")
                put("manufacturer", Build.MANUFACTURER ?: "Generic")
                put("sdkInt", Build.VERSION.SDK_INT)
                put("savedHost", prefs.getString("saved_host", "") ?: "")
                put("quality", prefs.getString("stream_quality", "balanced") ?: "balanced")
                put("lang", prefs.getString("ui_lang", "pt-BR") ?: "pt-BR")
            }.toString()
        }

        @JavascriptInterface
        fun discoverPcs() {
            discoverLanPcsAsync()
        }

        @JavascriptInterface
        fun saveHost(host: String) {
            prefs.edit().putString("saved_host", host.trim()).apply()
        }

        @JavascriptInterface
        fun saveQuality(q: String) {
            prefs.edit().putString("stream_quality", q).apply()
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
