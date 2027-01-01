package com.appdoctruyen.reader;

import android.Manifest;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.os.Build;
import androidx.core.app.ActivityCompat;
import androidx.core.content.ContextCompat;
import android.content.SharedPreferences;
import android.media.AudioManager;
import android.os.Handler;
import android.os.Looper;
import com.getcapacitor.JSArray;
import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import java.io.File;
import java.io.FileOutputStream;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/** Bật / tắt dịch vụ chạy nền khi trang bắt đầu / dừng đọc. */
@CapacitorPlugin(name = "DocTruyen")
public class DocTruyenPlugin extends Plugin {

    private static DocTruyenPlugin instance;
    private boolean askedNotify = false;

    /* Theo dõi cuộc gọi: xem chế độ âm thanh của máy (đổ chuông, đang gọi, gọi qua mạng như Zalo, Messenger).
       Không cần xin quyền đọc trạng thái điện thoại. Chỉ chạy khi đang đọc. */
    private final Handler handler = new Handler(Looper.getMainLooper());
    private boolean watching = false;
    private boolean inCall = false;
    private int normalCount = 0;
    private final Runnable watchCall = new Runnable() {
        @Override
        public void run() {
            if (!watching) return;
            AudioManager am = (AudioManager) getContext().getSystemService(android.content.Context.AUDIO_SERVICE);
            int mode = am != null ? am.getMode() : AudioManager.MODE_NORMAL;
            boolean callNow = mode != AudioManager.MODE_NORMAL && mode != AudioManager.MODE_INVALID && mode != AudioManager.MODE_CURRENT;
            if (callNow) {
                normalCount = 0;
                if (!inCall) {
                    inCall = true;
                    JSObject o = new JSObject();
                    o.put("on", true);
                    notifyListeners("call", o);
                }
            } else if (inCall && ++normalCount >= 3) {
                inCall = false;
                JSObject o = new JSObject();
                o.put("on", false);
                notifyListeners("call", o);
            }
            handler.postDelayed(this, 700);
        }
    };

    private void startWatch() {
        if (watching) return;
        watching = true;
        inCall = false;
        normalCount = 0;
        handler.post(watchCall);
    }

    private void stopWatch() {
        watching = false;
        handler.removeCallbacks(watchCall);
    }

    @Override
    public void load() {
        instance = this;
        warmVoice();
    }

    /** Mở sẵn giọng Piper đang chọn ngay khi app khởi động (chạy ngầm), để lúc trang cần thì giọng đã mở xong. */
    private void warmVoice() {
        try {
            String p = store().getString("dt_prefs", null);
            if (p == null) return;
            org.json.JSONObject o = new org.json.JSONObject(p);
            if (!"piper".equals(o.optString("engine"))) return;
            String id = o.optString("pvoice", "");
            if (id.isEmpty()) return;
            final File f = voiceFile(id);
            if (!f.exists() || f.length() == 0) return;
            piperExec.execute(() -> { try { piper.open(f.getPath(), piperThreads()); } catch (Throwable ignored) {} });
        } catch (Throwable ignored) {}
    }

    static void emitStop() {
        if (instance != null) instance.notifyListeners("stopPressed", new JSObject());
    }

    /** Nút trên màn hình khoá, thông báo, tai nghe: báo cho trang. */
    static void emitMedia(String a, long v) {
        if (instance == null || a == null) return;
        JSObject o = new JSObject();
        o.put("a", a);
        o.put("v", v);
        instance.notifyListeners("media", o);
    }

    /** Trang báo câu đang đọc để màn hình khoá hiện đúng. */
    @PluginMethod
    public void media(PluginCall call) {
        final String t = call.getString("title"), c = call.getString("chapter");
        final boolean p = Boolean.TRUE.equals(call.getBoolean("playing", false));
        final long at = call.getLong("pos", 0L), total = call.getLong("dur", 0L);
        handler.post(() -> { if (ReadingService.inst != null) ReadingService.inst.setState(t, c, p, at, total); });
        call.resolve();
    }

    /* ---------- sao lưu: ghi file vào thư mục Tải xuống (Download), còn lại sau khi gỡ app ---------- */
    private final ExecutorService ioExec = Executors.newSingleThreadExecutor();
    private java.io.OutputStream saveOut;
    private android.net.Uri saveUri;
    private String saveName;

    @PluginMethod
    public void saveOpen(PluginCall call) {
        final String name = call.getString("name", "doc-truyen-sao-luu.dtbak").replaceAll("[\\\\/:*?\"<>|]", "_");
        final String mime = call.getString("mime", "application/octet-stream");
        if (Build.VERSION.SDK_INT < 29 && ContextCompat.checkSelfPermission(getContext(), Manifest.permission.WRITE_EXTERNAL_STORAGE) != PackageManager.PERMISSION_GRANTED) {
            ActivityCompat.requestPermissions(getActivity(), new String[] { Manifest.permission.WRITE_EXTERNAL_STORAGE }, 4712);
            call.reject("cần cho phép app lưu file, bấm Cho phép rồi bấm Sao lưu lại");
            return;
        }
        ioExec.execute(() -> {
            try {
                closeSave();
                saveName = name;
                if (Build.VERSION.SDK_INT >= 29) {
                    android.content.ContentValues v = new android.content.ContentValues();
                    v.put(android.provider.MediaStore.Downloads.DISPLAY_NAME, name);
                    v.put(android.provider.MediaStore.Downloads.MIME_TYPE, mime);
                    v.put(android.provider.MediaStore.Downloads.IS_PENDING, 1);
                    saveUri = getContext().getContentResolver().insert(android.provider.MediaStore.Downloads.EXTERNAL_CONTENT_URI, v);
                    if (saveUri == null) throw new Exception("không tạo được file");
                    saveOut = getContext().getContentResolver().openOutputStream(saveUri);
                } else {
                    File d = android.os.Environment.getExternalStoragePublicDirectory(android.os.Environment.DIRECTORY_DOWNLOADS);
                    d.mkdirs();
                    saveOut = new FileOutputStream(new File(d, name));
                }
                call.resolve();
            } catch (Exception e) {
                call.reject("không tạo được file: " + e.getMessage());
            }
        });
    }

    @PluginMethod
    public void saveChunk(PluginCall call) {
        final String data = call.getString("data");
        ioExec.execute(() -> {
            try {
                if (saveOut == null || data == null) throw new Exception("chưa mở file");
                saveOut.write(java.util.Base64.getDecoder().decode(data));
                call.resolve();
            } catch (Exception e) {
                call.reject("không ghi được file: " + e.getMessage());
            }
        });
    }

    @PluginMethod
    public void saveClose(PluginCall call) {
        ioExec.execute(() -> {
            try {
                if (saveOut == null) throw new Exception("chưa mở file");
                saveOut.flush();
                saveOut.close();
                saveOut = null;
                if (saveUri != null && Build.VERSION.SDK_INT >= 29) {
                    android.content.ContentValues v = new android.content.ContentValues();
                    v.put(android.provider.MediaStore.Downloads.IS_PENDING, 0);
                    getContext().getContentResolver().update(saveUri, v, null, null);
                }
                saveUri = null;
                JSObject r = new JSObject();
                r.put("path", "Download/" + saveName);
                call.resolve(r);
            } catch (Exception e) {
                call.reject("không lưu được file: " + e.getMessage());
            }
        });
    }

    private void closeSave() {
        try { if (saveOut != null) saveOut.close(); } catch (Exception ignored) {}
        saveOut = null;
        if (saveUri != null) {
            try { getContext().getContentResolver().delete(saveUri, null, null); } catch (Exception ignored) {}
            saveUri = null;
        }
    }

    @PluginMethod
    public void start(PluginCall call) {
        if (Build.VERSION.SDK_INT >= 33 && !askedNotify &&
            ContextCompat.checkSelfPermission(getContext(), Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED) {
            askedNotify = true;
            ActivityCompat.requestPermissions(getActivity(), new String[] { Manifest.permission.POST_NOTIFICATIONS }, 4711);
        }
        try {
            Intent i = new Intent(getContext(), ReadingService.class);
            i.putExtra("title", call.getString("title", ""));
            ContextCompat.startForegroundService(getContext(), i);
            startWatch();
            call.resolve();
        } catch (Exception e) {
            call.reject("Không bật được chế độ đọc nền: " + e.getMessage());
        }
    }

    private SharedPreferences store() {
        return getContext().getSharedPreferences("doctruyen", android.content.Context.MODE_PRIVATE);
    }

    /** Ghi ngay xuống bộ nhớ máy (commit), để chỗ đang đọc không mất khi app bị tắt đột ngột. */
    @PluginMethod
    public void saveKv(PluginCall call) {
        String key = call.getString("key");
        if (key == null) {
            call.reject("thiếu key");
            return;
        }
        SharedPreferences.Editor e = store().edit();
        String v = call.getString("value");
        if (v == null) e.remove(key);
        else e.putString(key, v);
        e.commit();
        call.resolve();
    }

    @PluginMethod
    public void loadKv(PluginCall call) {
        JSObject out = new JSObject();
        JSArray keys = call.getArray("keys", new JSArray());
        SharedPreferences sp = store();
        try {
            for (int i = 0; i < keys.length(); i++) {
                String k = keys.getString(i);
                if (sp.contains(k)) out.put(k, sp.getString(k, null));
            }
        } catch (Exception ex) {
            call.reject("không đọc được: " + ex.getMessage());
            return;
        }
        JSObject r = new JSObject();
        r.put("values", out);
        call.resolve(r);
    }

    /* ---------- giọng Piper chạy bằng mã Android gốc ---------- */
    private final ExecutorService piperExec = Executors.newSingleThreadExecutor();
    private final PiperEngine piper = new PiperEngine();

    private File voiceFile(String id) {
        File d = new File(getContext().getFilesDir(), "piper");
        if (!d.exists()) d.mkdirs();
        return new File(d, id.replaceAll("[^A-Za-z0-9_.-]", "_") + ".onnx");
    }

    private static int piperThreads() {
        int n = Runtime.getRuntime().availableProcessors();
        return Math.max(1, Math.min(4, n / 2));
    }

    @PluginMethod
    public void piperInfo(PluginCall call) {
        String id = call.getString("id");
        if (id == null) { call.reject("thiếu id"); return; }
        File f = voiceFile(id);
        JSObject r = new JSObject();
        r.put("size", f.exists() ? f.length() : 0);
        r.put("threads", piperThreads());
        call.resolve(r);
    }

    /** Chép file giọng từ trang sang bộ nhớ của app, từng phần (base64). */
    @PluginMethod
    public void piperPut(PluginCall call) {
        final String id = call.getString("id"), data = call.getString("data");
        final boolean first = Boolean.TRUE.equals(call.getBoolean("first", false));
        final boolean last = Boolean.TRUE.equals(call.getBoolean("last", false));
        final long size = call.getLong("size", 0L);
        if (id == null || data == null) { call.reject("thiếu dữ liệu"); return; }
        piperExec.execute(() -> {
            try {
                File f = voiceFile(id), part = new File(f.getPath() + ".part");
                if (first) { piper.closeIf(f.getPath()); if (f.exists()) f.delete(); new File(f.getPath() + ".opt").delete(); new File(f.getPath() + ".noopt").delete(); }
                byte[] b = java.util.Base64.getDecoder().decode(data);
                try (FileOutputStream o = new FileOutputStream(part, !first)) { o.write(b); }
                if (last) {
                    if (size > 0 && part.length() != size) { part.delete(); throw new Exception("chép thiếu (" + part.length() + "/" + size + ")"); }
                    if (!part.renameTo(f)) throw new Exception("không lưu được file giọng");
                }
                call.resolve();
            } catch (Exception e) {
                call.reject("không chép được giọng: " + e.getMessage());
            }
        });
    }

    @PluginMethod
    public void piperOpen(PluginCall call) {
        final String id = call.getString("id");
        if (id == null) { call.reject("thiếu id"); return; }
        piperExec.execute(() -> {
            try {
                File f = voiceFile(id);
                if (!f.exists()) throw new Exception("chưa có file giọng");
                long t0 = System.currentTimeMillis();
                piper.open(f.getPath(), piperThreads());
                JSObject r = new JSObject();
                r.put("ms", System.currentTimeMillis() - t0);
                r.put("threads", piperThreads());
                call.resolve(r);
            } catch (Throwable e) {
                call.reject("không mở được giọng: " + e.getMessage());
            }
        });
    }

    /** Nhận dãy số âm đã tách, trả về tiếng 16 bit (base64). */
    @PluginMethod
    public void piperRun(PluginCall call) {
        final JSArray a = call.getArray("ids", new JSArray());
        final float ns = call.getFloat("ns", 0.667f), ls = call.getFloat("ls", 1f), nw = call.getFloat("nw", 0.8f);
        piperExec.execute(() -> {
            try {
                long[] ids = new long[a.length()];
                for (int i = 0; i < ids.length; i++) ids[i] = a.getLong(i);
                long t0 = System.currentTimeMillis();
                short[] pcm = piper.run(ids, ns, ls, nw, 0);
                ByteBuffer bb = ByteBuffer.allocate(pcm.length * 2).order(ByteOrder.LITTLE_ENDIAN);
                bb.asShortBuffer().put(pcm);
                JSObject r = new JSObject();
                r.put("pcm", java.util.Base64.getEncoder().encodeToString(bb.array()));
                r.put("ms", System.currentTimeMillis() - t0);
                call.resolve(r);
            } catch (Throwable e) {
                call.reject("không tạo được tiếng: " + e.getMessage());
            }
        });
    }

    @PluginMethod
    public void piperDel(PluginCall call) {
        final String id = call.getString("id");
        if (id == null) { call.reject("thiếu id"); return; }
        piperExec.execute(() -> {
            File f = voiceFile(id);
            piper.closeIf(f.getPath());
            f.delete();
            new File(f.getPath() + ".part").delete();
            new File(f.getPath() + ".opt").delete();
            new File(f.getPath() + ".noopt").delete();
            call.resolve();
        });
    }

    @PluginMethod
    public void stop(PluginCall call) {
        stopWatch();
        getContext().stopService(new Intent(getContext(), ReadingService.class));
        call.resolve();
    }
}
