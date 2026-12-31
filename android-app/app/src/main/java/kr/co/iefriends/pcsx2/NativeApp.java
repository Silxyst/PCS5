// language: Java, file: NativeApp.java, target: PCS5 Android (ARMSX2 / PCSX2 ARM64 JNI Bridge)
package kr.co.iefriends.pcsx2;

import android.content.ContentResolver;
import android.content.Context;
import android.net.Uri;
import android.os.Build;
import android.os.ParcelFileDescriptor;
import android.system.OsConstants;
import android.util.Log;
import android.view.Surface;

import com.armsx2.BiosInfo;

import java.io.File;
import java.lang.ref.WeakReference;

public class NativeApp {
    private static final String TAG = "PCS5-NativeApp";
    public static boolean hasNoNativeBinary = true;
    private static boolean sInitialized = false;
    protected static WeakReference<Context> mContext;

    static {
        try {
            System.loadLibrary("emucore");
            hasNoNativeBinary = false;
            Log.i(TAG, "Loaded PCSX2 ARM64 native core (libemucore.so)");
        } catch (UnsatisfiedLinkError e) {
            hasNoNativeBinary = true;
            Log.e(TAG, "Failed to load libemucore.so: " + e.getMessage());
        }
    }

    public static Context getContext() {
        return mContext != null ? mContext.get() : null;
    }

    public static synchronized void initializeOnce(Context context) {
        mContext = new WeakReference<>(context.getApplicationContext());
        if (sInitialized || hasNoNativeBinary) {
            return;
        }
        File dataDir = context.getExternalFilesDir(null);
        if (dataDir == null) {
            dataDir = context.getFilesDir();
        }
        File biosDir = new File(dataDir, "bios");
        if (!biosDir.exists()) {
            biosDir.mkdirs();
        }
        File privateDir = new File(context.getFilesDir(), "pine");
        if (!privateDir.exists()) {
            privateDir.mkdirs();
        }
        initialize(
            dataDir.getAbsolutePath(),
            biosDir.getAbsolutePath(),
            privateDir.getAbsolutePath(),
            Build.VERSION.SDK_INT
        );
        sInitialized = true;
    }

    // Core native entry points implemented in libemucore.so
    public static native void initialize(String path, String biosFolder, String privateDir, int apiVer);
    public static native void onNativeSurfaceCreated();
    public static native void onNativeSurfaceChanged(Surface surface, int w, int h);
    public static native void onNativeSurfaceDestroyed();
    public static native boolean runVMThread(String path);
    public static native void pause();
    public static native void resume();
    public static native void shutdown();
    public static native boolean hasActiveVM();
    public static native int getVMState();
    public static native String getLastBootError();
    public static native void setPadButton(int index, int range, boolean iskeypressed);
    public static native void setPadButtonForPort(int port, int index, int range, boolean iskeypressed);
    public static native void resetKeyStatus();
    public static native boolean saveStateToSlot(int slot);
    public static native boolean loadStateFromSlot(int slot);
    public static native BiosInfo getBiosInfoFromFd(int fd);

    // Static callbacks invoked by libemucore.so via JNI
    public static void vmSetPaused(boolean paused) {
        Log.d(TAG, "vmSetPaused: " + paused);
    }

    public static void onDiscProgramStarted(String serial) {
        Log.i(TAG, "Disc started: " + serial);
    }

    public static void onStateLoaded() {
        Log.i(TAG, "State loaded");
    }

    public static void onPadRumble(int pad, int largeMotor, int smallMotor) {
    }

    public static void playRemoteRumble(int deviceId, int largeMotor, int smallMotor) {
    }

    public static void playSound(String path) {
    }

    public static void touchHaptic() {
    }

    public static void testRumble(int port) {
    }

    public static String rumbleStatusForPort(int port) {
        return "";
    }

    public static void onAutoTuneCommitted(String serial, String section, String key, String value) {
    }

    public static void onAutoTuneDisplayScale(int value) {
    }

    public static void onEyeToyCameraWanted() {
    }

    public static String[] findSiblingChds(String uriString) {
        return new String[0];
    }

    public static int openContentUri(String uriString) {
        Context ctx = getContext();
        if (ctx != null && uriString != null) {
            try {
                ContentResolver cr = ctx.getContentResolver();
                ParcelFileDescriptor pfd = cr.openFileDescriptor(Uri.parse(uriString), "r");
                if (pfd != null) {
                    return pfd.detachFd();
                }
            } catch (SecurityException denied) {
                return -OsConstants.EACCES;
            } catch (java.io.FileNotFoundException missing) {
                return -OsConstants.ENOENT;
            } catch (Exception ignored) {
            }
        }
        return -OsConstants.EIO;
    }

    public static boolean createDirectoryPath(String path) {
        if (path == null || path.isEmpty()) return false;
        try {
            File dir = new File(path);
            if (dir.isDirectory()) return true;
            dir.mkdirs();
            return dir.isDirectory();
        } catch (Throwable t) {
            return false;
        }
    }

    public static boolean createFilePath(String path) {
        if (path == null || path.isEmpty()) return false;
        try {
            File file = new File(path);
            if (file.isFile()) return true;
            File parent = file.getParentFile();
            if (parent != null && !parent.isDirectory()) parent.mkdirs();
            return file.createNewFile() || file.isFile();
        } catch (Throwable t) {
            return false;
        }
    }
}
