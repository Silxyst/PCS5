// language: Kotlin, file: MainActivity.kt, target: PCS5 Remote Play Pro for Android & TV Box (API 24-35)
package com.silxyst.pcs5

import android.annotation.SuppressLint
import android.app.UiModeManager
import android.content.Context
import android.content.pm.PackageManager
import android.content.res.Configuration
import android.graphics.Color
import android.os.Build
import android.os.Bundle
import android.view.InputDevice
import android.view.KeyEvent
import android.view.MotionEvent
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

    // Edge-state tracker for physical analog sticks & triggers so we only send changes
    private val axisStates = mutableMapOf(
        "LUP" to false, "LDOWN" to false, "LLEFT" to false, "LRIGHT" to false,
        "RUP" to false, "RDOWN" to false, "RLEFT" to false, "RRIGHT" to false,
        "UP" to false, "DOWN" to false, "LEFT" to false, "RIGHT" to false,
        "L2" to false, "R2" to false
    )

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

    private fun sendVirtualButton(button: String, isDown: Boolean) {
        val js = """
            (function(){
                var el = document.activeElement;
                var isInput = el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA');
                if (isInput && '$button' !== 'CIRCLE') return;
                if (window.onPcs5RemoteKey) window.onPcs5RemoteKey('$button', $isDown);
            })();
        """.trimIndent()
        emitJs(js)
    }

    private fun updateAxisButton(button: String, active: Boolean) {
        val prev = axisStates[button] ?: false
        if (prev != active) {
            axisStates[button] = active
            sendVirtualButton(button, active)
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
            KeyEvent.KEYCODE_BUTTON_THUMBL -> "L3"
            KeyEvent.KEYCODE_BUTTON_THUMBR -> "R3"
            KeyEvent.KEYCODE_BUTTON_START,
            KeyEvent.KEYCODE_MENU -> "START"
            KeyEvent.KEYCODE_BUTTON_SELECT -> "SELECT"
            KeyEvent.KEYCODE_BUTTON_MODE -> "PS"
            else -> null
        }

        if (button != null) {
            if (isDown && event.repeatCount > 0) return true
            sendVirtualButton(button, isDown)
            return true
        }
        return super.dispatchKeyEvent(event)
    }

    override fun dispatchGenericMotionEvent(event: MotionEvent): Boolean {
        val isJoystick = (event.source and InputDevice.SOURCE_JOYSTICK) == InputDevice.SOURCE_JOYSTICK ||
            (event.source and InputDevice.SOURCE_GAMEPAD) == InputDevice.SOURCE_GAMEPAD
        if (isJoystick && event.action == MotionEvent.ACTION_MOVE) {
            val deadzone = 0.35f

            val lx = event.getAxisValue(MotionEvent.AXIS_X)
            val ly = event.getAxisValue(MotionEvent.AXIS_Y)
            updateAxisButton("LLEFT", lx < -deadzone)
            updateAxisButton("LRIGHT", lx > deadzone)
            updateAxisButton("LUP", ly < -deadzone)
            updateAxisButton("LDOWN", ly > deadzone)

            val rx = event.getAxisValue(MotionEvent.AXIS_Z)
            val ry = event.getAxisValue(MotionEvent.AXIS_RZ)
            updateAxisButton("RLEFT", rx < -deadzone)
            updateAxisButton("RRIGHT", rx > deadzone)
            updateAxisButton("RUP", ry < -deadzone)
            updateAxisButton("RDOWN", ry > deadzone)

            val hatX = event.getAxisValue(MotionEvent.AXIS_HAT_X)
            val hatY = event.getAxisValue(MotionEvent.AXIS_HAT_Y)
            updateAxisButton("LEFT", hatX < -0.5f)
            updateAxisButton("RIGHT", hatX > 0.5f)
            updateAxisButton("UP", hatY < -0.5f)
            updateAxisButton("DOWN", hatY > 0.5f)

            val l2 = maxOf(
                event.getAxisValue(MotionEvent.AXIS_LTRIGGER),
                event.getAxisValue(MotionEvent.AXIS_BRAKE)
            )
            val r2 = maxOf(
                event.getAxisValue(MotionEvent.AXIS_RTRIGGER),
                event.getAxisValue(MotionEvent.AXIS_GAS)
            )
            updateAxisButton("L2", l2 > 0.35f)
            updateAxisButton("R2", r2 > 0.35f)
            return true
        }
        return super.dispatchGenericMotionEvent(event)
    }

    private fun getConnectedGamepadsList(): JSONArray {
        val arr = JSONArray()
        try {
            for (id in InputDevice.getDeviceIds()) {
                val dev = InputDevice.getDevice(id) ?: continue
                val src = dev.sources
                val isPad = ((src and InputDevice.SOURCE_GAMEPAD) == InputDevice.SOURCE_GAMEPAD) ||
                    ((src and InputDevice.SOURCE_JOYSTICK) == InputDevice.SOURCE_JOYSTICK)
                if (isPad && !dev.isVirtual) {
                    arr.put(dev.name ?: "Bluetooth Gamepad")
                }
            }
        } catch (_: Exception) {
        }
        return arr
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
                put("gamepads", getConnectedGamepadsList())
                put("savedHost", prefs.getString("saved_host", "") ?: "")
                put("settingsJson", prefs.getString("settings_json", "{}") ?: "{}")
            }.toString()
        }

        @JavascriptInterface
        fun getGamepads(): String {
            return getConnectedGamepadsList().toString()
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
        fun saveSettings(json: String) {
            prefs.edit().putString("settings_json", json).apply()
        }

        @JavascriptInterface
        fun exitApp() {
            runOnUiThread { finish() }
        }
    }
}
