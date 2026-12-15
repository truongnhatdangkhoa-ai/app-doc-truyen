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
    }

    static void emitStop() {
        if (instance != null) instance.notifyListeners("stopPressed", new JSObject());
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

    @PluginMethod
    public void stop(PluginCall call) {
        stopWatch();
        getContext().stopService(new Intent(getContext(), ReadingService.class));
        call.resolve();
    }
}
