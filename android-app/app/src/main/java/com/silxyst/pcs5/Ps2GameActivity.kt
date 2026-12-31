// language: Kotlin, file: Ps2GameActivity.kt, target: Android 7-15 & Android TV (API 24-35)
package com.silxyst.pcs5

import android.annotation.SuppressLint
import android.app.UiModeManager
import android.content.Context
import android.content.pm.PackageManager
import android.content.res.Configuration
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.Environment
import android.provider.DocumentsContract
import android.system.Os
import android.util.TypedValue
import android.view.Gravity
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.View
import android.view.WindowInsets
import android.view.WindowInsetsController
import android.view.WindowManager
import android.widget.Button
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.ProgressBar
import android.widget.TextView
import android.widget.Toast
import androidx.appcompat.app.AppCompatActivity
import com.swordfish.libretrodroid.GLRetroView
import com.swordfish.libretrodroid.GLRetroViewData
import java.io.File
import java.io.FileOutputStream
import java.util.Locale
import java.util.concurrent.Executors

class Ps2GameActivity : AppCompatActivity() {

    private lateinit var rootLayout: FrameLayout
    private var retroView: GLRetroView? = null
    private var touchOverlay: FrameLayout? = null
    private var pauseOverlay: LinearLayout? = null
    private var loadingOverlay: LinearLayout? = null
    private var loadingStatusText: TextView? = null
    private var gameTitle: String = "PlayStation 2"
    private var gameId: String = "default"
    private var isPausedMenuOpen = false
    private val ioExecutor = Executors.newSingleThreadExecutor()

    companion object {
        const val EXTRA_GAME_URI = "pcs5_game_uri"
        const val EXTRA_GAME_TITLE = "pcs5_game_title"
        const val EXTRA_GAME_FILENAME = "pcs5_game_filename"
        const val EXTRA_GAME_ID = "pcs5_game_id"
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)

        val uriStr = intent.getStringExtra(EXTRA_GAME_URI).orEmpty()
        gameTitle = intent.getStringExtra(EXTRA_GAME_TITLE) ?: "PlayStation 2"
        val fileName = intent.getStringExtra(EXTRA_GAME_FILENAME) ?: "game.iso"
        gameId = intent.getStringExtra(EXTRA_GAME_ID) ?: "default"

        rootLayout = FrameLayout(this).apply {
            setBackgroundColor(Color.parseColor("#05070E"))
        }

        // Loading overlay shown while resolving/preparing the disc image
        val loading = buildLoadingOverlay()
        loadingOverlay = loading
        rootLayout.addView(loading)
        setContentView(rootLayout)
        enableImmersiveFullscreen()

        val coreFile = File(applicationInfo.nativeLibraryDir, "libplay_libretro_android.so")
        if (!coreFile.exists()) {
            showFatalError("Núcleo PS2 embutido não encontrado (${Build.SUPPORTED_ABIS.joinToString()}).")
            return
        }

        // CRITICAL for Play! core: retro_init() reads getenv("EXTERNAL_STORAGE")
        val ps2HomeDir = File(filesDir, "play_home").apply { mkdirs() }
        try {
            Os.setenv("EXTERNAL_STORAGE", ps2HomeDir.absolutePath, true)
        } catch (_: Throwable) {
        }

        // Resolve real POSIX path in background (instant if storage permission granted; fallback to cache copy)
        ioExecutor.execute {
            val resolvedPath = resolveReadablePosixPath(uriStr, fileName)
            runOnUiThread {
                if (isFinishing || isDestroyed) return@runOnUiThread
                if (resolvedPath.isNullOrBlank()) {
                    showFatalError("Não foi possível acessar o arquivo $fileName.\nConceda permissão de armazenamento nas configurações do Android e tente novamente.")
                    return@runOnUiThread
                }
                startEmbeddedPs2Core(coreFile, resolvedPath)
            }
        }
    }

    private fun startEmbeddedPs2Core(coreFile: File, gamePath: String) {
        try {
            val savesDir = File(filesDir, "ps2_saves").apply { mkdirs() }
            val systemDir = File(filesDir, "ps2_system").apply { mkdirs() }

            val data = GLRetroViewData(this).apply {
                coreFilePath = coreFile.absolutePath
                gameFilePath = gamePath
                systemDirectory = systemDir.absolutePath
                savesDirectory = savesDir.absolutePath
                preferLowLatencyAudio = true
                rumbleEventsEnabled = false
            }

            val view = GLRetroView(this, data).apply {
                layoutParams = FrameLayout.LayoutParams(
                    FrameLayout.LayoutParams.MATCH_PARENT,
                    FrameLayout.LayoutParams.MATCH_PARENT
                )
                isFocusable = true
                isFocusableInTouchMode = true
            }
            retroView = view
            lifecycle.addObserver(view)

            rootLayout.removeAllViews()
            rootLayout.addView(view)

            // Built-in Virtual Touch Controller (shown on phones, hidden on TV Box)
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

            enableImmersiveFullscreen()
        } catch (ex: Throwable) {
            showFatalError("Erro ao iniciar motor PS2: ${ex.message ?: ex.javaClass.simpleName}")
        }
    }

    private fun resolveReadablePosixPath(uriStr: String, fileName: String): String? {
        if (uriStr.isBlank()) return null
        val uri = Uri.parse(uriStr)

        // 1. Direct file:// path
        if (uri.scheme == "file" && !uri.path.isNullOrBlank()) {
            val f = File(uri.path!!)
            if (f.exists() && f.canRead()) return f.absolutePath
        }

        // 2. Try resolving SAF Document URI directly to /storage/emulated/0/... or /storage/<UUID>/...
        val guessed = guessPosixPathFromSafUri(uri)
        if (!guessed.isNullOrBlank()) {
            val f = File(guessed)
            if (f.exists() && f.canRead()) {
                return f.absolutePath
            }
        }

        // 3. Fallback: stream from SAF contentResolver into app cache with exact extension (Play! requires real file path + extension)
        val ext = fileName.substringAfterLast('.', "iso").lowercase(Locale.ROOT)
        val safeId = gameId.replace(Regex("[^a-zA-Z0-9_-]"), "_")
        val cacheTarget = File(cacheDir, "pcs5_disc_${safeId}.$ext")

        // Reuse cached disc if already copied and non-empty
        if (cacheTarget.exists() && cacheTarget.length() > 1024L * 1024L) {
            return cacheTarget.absolutePath
        }

        runOnUiThread {
            loadingStatusText?.text = "Preparando disco PlayStation 2...\n($fileName)"
        }

        return try {
            // Keep cache clean before copying a new ISO
            cacheDir.listFiles()?.forEach { old ->
                if (old.name.startsWith("pcs5_disc_") && old.absolutePath != cacheTarget.absolutePath) {
                    old.delete()
                }
            }
            contentResolver.openInputStream(uri)?.use { input ->
                FileOutputStream(cacheTarget).use { output ->
                    val buffer = ByteArray(1024 * 1024)
                    var total = 0L
                    var read: Int
                    var lastMb = -1L
                    while (input.read(buffer).also { read = it } != -1) {
                        if (isFinishing || isDestroyed) return null
                        output.write(buffer, 0, read)
                        total += read
                        val mb = total / (1024L * 1024L)
                        if (mb - lastMb >= 32) {
                            lastMb = mb
                            runOnUiThread {
                                loadingStatusText?.text = "Preparando disco PlayStation 2... ${mb} MB"
                            }
                        }
                    }
                    output.flush()
                }
            } ?: return null

            if (cacheTarget.exists() && cacheTarget.length() > 0) cacheTarget.absolutePath else null
        } catch (_: Throwable) {
            cacheTarget.delete()
            null
        }
    }

    private fun guessPosixPathFromSafUri(uri: Uri): String? {
        return try {
            val docId = DocumentsContract.getDocumentId(uri) ?: return null
            val parts = docId.split(":")
            if (parts.size < 2) return null
            val volume = parts[0]
            val relPath = parts.drop(1).joinToString(":")
            if (volume.equals("primary", ignoreCase = true)) {
                "${Environment.getExternalStorageDirectory().absolutePath}/$relPath"
            } else {
                "/storage/$volume/$relPath"
            }
        } catch (_: Throwable) {
            null
        }
    }

    private fun buildLoadingOverlay(): LinearLayout {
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

        val spinner = ProgressBar(this).apply {
            isIndeterminate = true
        }
        val title = TextView(this).apply {
            text = "PCS5 • $gameTitle"
            setTextColor(Color.WHITE)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 20f)
            gravity = Gravity.CENTER
            setPadding(0, dp(16), 0, dp(8))
        }
        val status = TextView(this).apply {
            text = "Inicializando motor PlayStation 2..."
            setTextColor(Color.parseColor("#9FB0CC"))
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 14f)
            gravity = Gravity.CENTER
        }
        loadingStatusText = status

        box.addView(spinner)
        box.addView(title)
        box.addView(status)
        return box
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

    override fun onDestroy() {
        ioExecutor.shutdownNow()
        super.onDestroy()
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) enableImmersiveFullscreen()
    }

    override fun onKeyDown(keyCode: Int, event: KeyEvent?): Boolean {
        if (keyCode == KeyEvent.KEYCODE_BACK || keyCode == KeyEvent.KEYCODE_MENU) {
            if (retroView != null) {
                togglePauseMenu()
            } else {
                finish()
            }
            return true
        }
        if (!isPausedMenuOpen && retroView != null) {
            retroView?.sendKeyEvent(KeyEvent.ACTION_DOWN, keyCode, 0)
            return true
        }
        return super.onKeyDown(keyCode, event)
    }

    override fun onKeyUp(keyCode: Int, event: KeyEvent?): Boolean {
        if (keyCode == KeyEvent.KEYCODE_BACK || keyCode == KeyEvent.KEYCODE_MENU) {
            return true
        }
        if (!isPausedMenuOpen && retroView != null) {
            retroView?.sendKeyEvent(KeyEvent.ACTION_UP, keyCode, 0)
            return true
        }
        return super.onKeyUp(keyCode, event)
    }

    override fun onGenericMotionEvent(event: MotionEvent?): Boolean {
        if (!isPausedMenuOpen && event != null && retroView != null) {
            retroView?.sendMotionEvent(
                GLRetroView.MOTION_SOURCE_DPAD,
                event.getAxisValue(MotionEvent.AXIS_HAT_X),
                event.getAxisValue(MotionEvent.AXIS_HAT_Y),
                0
            )
            retroView?.sendMotionEvent(
                GLRetroView.MOTION_SOURCE_ANALOG_LEFT,
                event.getAxisValue(MotionEvent.AXIS_X),
                event.getAxisValue(MotionEvent.AXIS_Y),
                0
            )
            retroView?.sendMotionEvent(
                GLRetroView.MOTION_SOURCE_ANALOG_RIGHT,
                event.getAxisValue(MotionEvent.AXIS_Z),
                event.getAxisValue(MotionEvent.AXIS_RZ),
                0
            )
            return true
        }
        return super.onGenericMotionEvent(event)
    }

    private fun togglePauseMenu() {
        isPausedMenuOpen = !isPausedMenuOpen
        pauseOverlay?.visibility = if (isPausedMenuOpen) View.VISIBLE else View.GONE
        retroView?.frameSpeed = if (isPausedMenuOpen) 0 else 1
    }

    private fun getStateFile(): File {
        val dir = File(filesDir, "ps2_states").apply { mkdirs() }
        val safeId = gameId.replace(Regex("[^a-zA-Z0-9_-]"), "_")
        return File(dir, "state_$safeId.bin")
    }

    private fun saveQuickState() {
        try {
            val bytes = retroView?.serializeState()
            if (bytes != null && bytes.isNotEmpty()) {
                getStateFile().writeBytes(bytes)
                Toast.makeText(this, "Estado salvo com sucesso!", Toast.LENGTH_SHORT).show()
            } else {
                Toast.makeText(this, "Este jogo ainda não está pronto para Save State.", Toast.LENGTH_SHORT).show()
            }
        } catch (ex: Exception) {
            Toast.makeText(this, "Falha ao salvar estado: ${ex.message}", Toast.LENGTH_SHORT).show()
        }
    }

    private fun loadQuickState() {
        try {
            val f = getStateFile()
            if (!f.exists()) {
                Toast.makeText(this, "Nenhum estado salvo para este jogo.", Toast.LENGTH_SHORT).show()
                return
            }
            retroView?.unserializeState(f.readBytes())
            Toast.makeText(this, "Estado carregado!", Toast.LENGTH_SHORT).show()
            togglePauseMenu()
        } catch (ex: Exception) {
            Toast.makeText(this, "Falha ao carregar estado: ${ex.message}", Toast.LENGTH_SHORT).show()
        }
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
        addMenuBtn("💾 Salvar Estado Rápido") { saveQuickState() }
        addMenuBtn("📂 Carregar Estado Rápido") { loadQuickState() }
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
                            retroView?.sendKeyEvent(KeyEvent.ACTION_DOWN, keyCode, 0)
                            true
                        }
                        MotionEvent.ACTION_UP, MotionEvent.ACTION_POINTER_UP, MotionEvent.ACTION_CANCEL -> {
                            v.alpha = 0.78f
                            retroView?.sendKeyEvent(KeyEvent.ACTION_UP, keyCode, 0)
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
