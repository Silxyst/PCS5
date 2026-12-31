// language: Kotlin, file: Ps2GameActivity.kt, target: PCS5 Android (ARMSX2 / PCSX2 ARM64 Native Engine)
package com.silxyst.pcs5

import android.annotation.SuppressLint
import android.app.UiModeManager
import android.content.Context
import android.content.pm.PackageManager
import android.content.res.Configuration
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.os.Build
import android.os.Bundle
import android.util.TypedValue
import android.view.Gravity
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.SurfaceHolder
import android.view.SurfaceView
import android.view.View
import android.view.WindowInsets
import android.view.WindowInsetsController
import android.view.WindowManager
import android.widget.Button
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.TextView
import android.widget.Toast
import androidx.appcompat.app.AppCompatActivity
import kr.co.iefriends.pcsx2.NativeApp
import java.io.File

class Ps2GameActivity : AppCompatActivity(), SurfaceHolder.Callback {

    private lateinit var rootLayout: FrameLayout
    private lateinit var surfaceView: SurfaceView
    private var touchOverlay: FrameLayout? = null
    private var pauseOverlay: LinearLayout? = null
    private var emuThread: Thread? = null
    private var gameUriStr: String = ""
    private var gameTitle: String = "PlayStation 2"
    private var isPausedMenuOpen = false
    private var vmStarted = false

    companion object {
        const val EXTRA_GAME_URI = "pcs5_game_uri"
        const val EXTRA_GAME_TITLE = "pcs5_game_title"
        const val EXTRA_GAME_FILENAME = "pcs5_game_filename"
        const val EXTRA_GAME_ID = "pcs5_game_id"
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.N) {
            try {
                window.setSustainedPerformanceMode(true)
            } catch (_: Throwable) {
            }
        }

        gameUriStr = intent.getStringExtra(EXTRA_GAME_URI).orEmpty()
        gameTitle = intent.getStringExtra(EXTRA_GAME_TITLE) ?: "PlayStation 2"

        rootLayout = FrameLayout(this).apply {
            setBackgroundColor(Color.BLACK)
        }

        if (NativeApp.hasNoNativeBinary) {
            showFatalError("Núcleo PCSX2 ARM64 (libemucore.so) não suportado neste aparelho.")
            setContentView(rootLayout)
            return
        }

        // Verify BIOS exists before starting PCSX2 VM
        val biosDir = File(getExternalFilesDir(null) ?: filesDir, "bios")
        val hasBios = biosDir.listFiles()?.any { it.isFile && it.length() >= 512 * 1024 } == true
        if (!hasBios) {
            showFatalError("Nenhuma BIOS PlayStation 2 encontrada.\n\nVolte à tela inicial do PCS5 e clique em '+ Importar BIOS (.bin)' para selecionar sua BIOS de PS2.")
            setContentView(rootLayout)
            return
        }

        NativeApp.initializeOnce(applicationContext)

        surfaceView = SurfaceView(this).apply {
            layoutParams = FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.MATCH_PARENT,
                FrameLayout.LayoutParams.MATCH_PARENT
            )
            holder.addCallback(this@Ps2GameActivity)
            isFocusable = true
            isFocusableInTouchMode = true
        }
        rootLayout.addView(surfaceView)

        // Built-in DualSense-style Touch Controller (auto-hidden on Android TV / TV Box)
        val overlay = buildTouchOverlay()
        touchOverlay = overlay
        overlay.visibility = if (isTvDevice()) View.GONE else View.VISIBLE
        rootLayout.addView(overlay)

        // Top-center subtle PS5 Menu pill
        val menuPill = TextView(this).apply {
            text = "PS5 MENU"
            setTextColor(Color.WHITE)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 11f)
            setPadding(dp(14), dp(6), dp(14), dp(6))
            background = pillDrawable(Color.argb(155, 10, 18, 34), Color.argb(160, 75, 163, 255))
            setOnClickListener { togglePauseMenu() }
        }
        rootLayout.addView(
            menuPill,
            FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.WRAP_CONTENT,
                FrameLayout.LayoutParams.WRAP_CONTENT,
                Gravity.TOP or Gravity.CENTER_HORIZONTAL
            ).apply {
                topMargin = dp(10)
            }
        )

        // PS5 Quick Pause Menu
        val pause = buildPauseOverlay()
        pauseOverlay = pause
        pause.visibility = View.GONE
        rootLayout.addView(pause)

        setContentView(rootLayout)
        enableImmersiveFullscreen()
    }

    override fun surfaceCreated(holder: SurfaceHolder) {
        NativeApp.onNativeSurfaceCreated()
    }

    override fun surfaceChanged(holder: SurfaceHolder, format: Int, width: Int, height: Int) {
        NativeApp.onNativeSurfaceChanged(holder.surface, width, height)
        if (!vmStarted && gameUriStr.isNotBlank()) {
            vmStarted = true
            emuThread = Thread({
                val ok = try {
                    NativeApp.runVMThread(gameUriStr)
                } catch (_: Throwable) {
                    false
                }
                if (!ok && !isFinishing && !isDestroyed) {
                    val err = try {
                        NativeApp.getLastBootError()
                    } catch (_: Throwable) {
                        ""
                    }
                    runOnUiThread {
                        if (!isFinishing && !isDestroyed) {
                            showFatalError(
                                if (!err.isNullOrBlank()) "Falha ao iniciar jogo:\n$err"
                                else "O jogo encerrou ou não pôde ser lido pelo motor PCSX2 ARM64."
                            )
                        }
                    }
                }
            }, "PCS5-VM-Thread").apply { start() }
        }
    }

    override fun surfaceDestroyed(holder: SurfaceHolder) {
        NativeApp.onNativeSurfaceDestroyed()
    }

    override fun onPause() {
        super.onPause()
        if (vmStarted && !NativeApp.hasNoNativeBinary) {
            try {
                NativeApp.pause()
            } catch (_: Throwable) {
            }
        }
    }

    override fun onResume() {
        super.onResume()
        enableImmersiveFullscreen()
        if (vmStarted && !isPausedMenuOpen && !NativeApp.hasNoNativeBinary) {
            try {
                NativeApp.resume()
            } catch (_: Throwable) {
            }
        }
    }

    override fun onDestroy() {
        if (vmStarted && !NativeApp.hasNoNativeBinary) {
            try {
                NativeApp.shutdown()
            } catch (_: Throwable) {
            }
            try {
                emuThread?.join(2000)
            } catch (_: InterruptedException) {
            }
        }
        emuThread = null
        super.onDestroy()
    }

    override fun onKeyDown(keyCode: Int, event: KeyEvent?): Boolean {
        if (keyCode == KeyEvent.KEYCODE_BACK || keyCode == KeyEvent.KEYCODE_MENU) {
            togglePauseMenu()
            return true
        }
        if (!isPausedMenuOpen && vmStarted) {
            val force = if (keyCode >= 110) 29489 else 0
            NativeApp.setPadButton(keyCode, force, true)
            return true
        }
        return super.onKeyDown(keyCode, event)
    }

    override fun onKeyUp(keyCode: Int, event: KeyEvent?): Boolean {
        if (keyCode == KeyEvent.KEYCODE_BACK || keyCode == KeyEvent.KEYCODE_MENU) {
            return true
        }
        if (!isPausedMenuOpen && vmStarted) {
            NativeApp.setPadButton(keyCode, 0, false)
            return true
        }
        return super.onKeyUp(keyCode, event)
    }

    private fun togglePauseMenu() {
        isPausedMenuOpen = !isPausedMenuOpen
        pauseOverlay?.visibility = if (isPausedMenuOpen) View.VISIBLE else View.GONE
        if (vmStarted) {
            try {
                if (isPausedMenuOpen) NativeApp.pause() else NativeApp.resume()
            } catch (_: Throwable) {
            }
        }
    }

    private fun showFatalError(message: String) {
        rootLayout.removeAllViews()
        val box = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER
            setBackgroundColor(Color.parseColor("#05070E"))
            layoutParams = FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.MATCH_PARENT,
                FrameLayout.LayoutParams.MATCH_PARENT
            )
            setPadding(dp(28), dp(28), dp(28), dp(28))
        }
        val msg = TextView(this).apply {
            text = message
            setTextColor(Color.WHITE)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 15f)
            gravity = Gravity.CENTER
            setPadding(0, 0, 0, dp(18))
        }
        val btn = Button(this).apply {
            text = "Voltar ao PCS5"
            isAllCaps = false
            setTextColor(Color.parseColor("#05070E"))
            background = pillDrawable(Color.WHITE, Color.WHITE)
            setPadding(dp(24), dp(10), dp(24), dp(10))
            setOnClickListener { finish() }
        }
        box.addView(msg)
        box.addView(btn)
        rootLayout.addView(box)
    }

    private fun buildPauseOverlay(): LinearLayout {
        val container = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER
            setBackgroundColor(Color.argb(215, 5, 8, 18))
            layoutParams = FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.MATCH_PARENT,
                FrameLayout.LayoutParams.MATCH_PARENT
            )
            setPadding(dp(24), dp(24), dp(24), dp(24))
        }

        val card = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_HORIZONTAL
            background = pillDrawable(Color.argb(240, 14, 22, 40), Color.argb(120, 75, 163, 255), dp(20).toFloat())
            setPadding(dp(26), dp(22), dp(26), dp(22))
        }

        val title = TextView(this).apply {
            text = "PCS5 • $gameTitle"
            setTextColor(Color.WHITE)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 18f)
            setPadding(0, 0, 0, dp(14))
        }
        card.addView(title)

        fun addMenuBtn(label: String, primary: Boolean = false, onClick: () -> Unit) {
            val btn = Button(this).apply {
                text = label
                isAllCaps = false
                setTextColor(if (primary) Color.parseColor("#05070E") else Color.WHITE)
                setTextSize(TypedValue.COMPLEX_UNIT_SP, 14f)
                background = pillDrawable(
                    if (primary) Color.WHITE else Color.argb(38, 255, 255, 255),
                    Color.argb(90, 255, 255, 255),
                    dp(999).toFloat()
                )
                setPadding(dp(24), dp(10), dp(24), dp(10))
                setOnClickListener { onClick() }
            }
            card.addView(
                btn,
                LinearLayout.LayoutParams(dp(260), LinearLayout.LayoutParams.WRAP_CONTENT).apply {
                    bottomMargin = dp(10)
                }
            )
        }

        addMenuBtn("▶ Retomar Jogo", primary = true) { togglePauseMenu() }
        addMenuBtn("💾 Salvar Estado (Slot 1)") {
            val ok = try { NativeApp.saveStateToSlot(1) } catch (_: Throwable) { false }
            Toast.makeText(this, if (ok) "Estado salvo no Slot 1!" else "Falha ao salvar estado.", Toast.LENGTH_SHORT).show()
            togglePauseMenu()
        }
        addMenuBtn("📂 Carregar Estado (Slot 1)") {
            val ok = try { NativeApp.loadStateFromSlot(1) } catch (_: Throwable) { false }
            Toast.makeText(this, if (ok) "Estado carregado!" else "Nenhum estado salvo no Slot 1.", Toast.LENGTH_SHORT).show()
            togglePauseMenu()
        }
        addMenuBtn("🎮 Mostrar / Ocultar Controle na Tela") {
            touchOverlay?.let {
                it.visibility = if (it.visibility == View.VISIBLE) View.GONE else View.VISIBLE
            }
            togglePauseMenu()
        }
        addMenuBtn("✕ Voltar ao Menu PCS5") { finish() }

        container.addView(card)
        return container
    }

    @SuppressLint("ClickableViewAccessibility")
    private fun buildTouchOverlay(): FrameLayout {
        val overlay = FrameLayout(this).apply {
            layoutParams = FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.MATCH_PARENT,
                FrameLayout.LayoutParams.MATCH_PARENT
            )
        }

        fun makePadButton(label: String, keyCode: Int, sizeDp: Int = 52): TextView {
            return TextView(this).apply {
                text = label
                gravity = Gravity.CENTER
                setTextColor(Color.argb(230, 255, 255, 255))
                setTextSize(TypedValue.COMPLEX_UNIT_SP, 14f)
                background = pillDrawable(Color.argb(95, 16, 26, 48), Color.argb(125, 255, 255, 255), dp(sizeDp).toFloat())
                setOnTouchListener { v, event ->
                    when (event.actionMasked) {
                        MotionEvent.ACTION_DOWN, MotionEvent.ACTION_POINTER_DOWN -> {
                            v.alpha = 1.0f
                            val force = if (keyCode >= 110) 29489 else 0
                            NativeApp.setPadButton(keyCode, force, true)
                            true
                        }
                        MotionEvent.ACTION_UP, MotionEvent.ACTION_POINTER_UP, MotionEvent.ACTION_CANCEL -> {
                            v.alpha = 0.78f
                            NativeApp.setPadButton(keyCode, 0, false)
                            true
                        }
                        else -> false
                    }
                }
                alpha = 0.78f
            }
        }

        fun addAt(view: View, w: Int, h: Int, gravity: Int, left: Int = 0, top: Int = 0, right: Int = 0, bottom: Int = 0) {
            overlay.addView(
                view,
                FrameLayout.LayoutParams(dp(w), dp(h), gravity).apply {
                    leftMargin = dp(left)
                    topMargin = dp(top)
                    rightMargin = dp(right)
                    bottomMargin = dp(bottom)
                }
            )
        }

        // Shoulder triggers (L1/L2, R1/R2)
        addAt(makePadButton("L2", KeyEvent.KEYCODE_BUTTON_L2, 46), 62, 38, Gravity.TOP or Gravity.START, left = 22, top = 16)
        addAt(makePadButton("L1", KeyEvent.KEYCODE_BUTTON_L1, 46), 62, 38, Gravity.TOP or Gravity.START, left = 22, top = 62)
        addAt(makePadButton("R2", KeyEvent.KEYCODE_BUTTON_R2, 46), 62, 38, Gravity.TOP or Gravity.END, right = 22, top = 16)
        addAt(makePadButton("R1", KeyEvent.KEYCODE_BUTTON_R1, 46), 62, 38, Gravity.TOP or Gravity.END, right = 22, top = 62)

        // Left D-Pad cluster
        addAt(makePadButton("▲", KeyEvent.KEYCODE_DPAD_UP), 52, 52, Gravity.BOTTOM or Gravity.START, left = 78, bottom = 132)
        addAt(makePadButton("▼", KeyEvent.KEYCODE_DPAD_DOWN), 52, 52, Gravity.BOTTOM or Gravity.START, left = 78, bottom = 26)
        addAt(makePadButton("◀", KeyEvent.KEYCODE_DPAD_LEFT), 52, 52, Gravity.BOTTOM or Gravity.START, left = 22, bottom = 79)
        addAt(makePadButton("▶", KeyEvent.KEYCODE_DPAD_RIGHT), 52, 52, Gravity.BOTTOM or Gravity.START, left = 134, bottom = 79)

        // Right PlayStation Face Buttons (△ ○ ✕ □)
        addAt(makePadButton("△", KeyEvent.KEYCODE_BUTTON_Y), 54, 54, Gravity.BOTTOM or Gravity.END, right = 80, bottom = 134)
        addAt(makePadButton("✕", KeyEvent.KEYCODE_BUTTON_A), 54, 54, Gravity.BOTTOM or Gravity.END, right = 80, bottom = 24)
        addAt(makePadButton("□", KeyEvent.KEYCODE_BUTTON_X), 54, 54, Gravity.BOTTOM or Gravity.END, right = 138, bottom = 79)
        addAt(makePadButton("○", KeyEvent.KEYCODE_BUTTON_B), 54, 54, Gravity.BOTTOM or Gravity.END, right = 22, bottom = 79)

        // Select / Start bottom-center
        addAt(makePadButton("SELECT", KeyEvent.KEYCODE_BUTTON_SELECT, 34), 76, 34, Gravity.BOTTOM or Gravity.CENTER_HORIZONTAL, right = 88, bottom = 18)
        addAt(makePadButton("START", KeyEvent.KEYCODE_BUTTON_START, 34), 76, 34, Gravity.BOTTOM or Gravity.CENTER_HORIZONTAL, left = 88, bottom = 18)

        return overlay
    }

    private fun pillDrawable(fillColor: Int, strokeColor: Int, radius: Float = dp(999).toFloat()): GradientDrawable {
        return GradientDrawable().apply {
            shape = GradientDrawable.RECTANGLE
            cornerRadius = radius
            setColor(fillColor)
            setStroke(dp(1), strokeColor)
        }
    }

    private fun dp(value: Int): Int {
        return TypedValue.applyDimension(
            TypedValue.COMPLEX_UNIT_DIP,
            value.toFloat(),
            resources.displayMetrics
        ).toInt()
    }

    private fun isTvDevice(): Boolean {
        val uiModeManager = getSystemService(Context.UI_MODE_SERVICE) as? UiModeManager
        val isTvMode = uiModeManager?.currentModeType == Configuration.UI_MODE_TYPE_TELEVISION
        val hasLeanback = packageManager.hasSystemFeature(PackageManager.FEATURE_LEANBACK)
        val hasNoTouch = !packageManager.hasSystemFeature(PackageManager.FEATURE_TOUCHSCREEN)
        return isTvMode || hasLeanback || hasNoTouch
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
}
