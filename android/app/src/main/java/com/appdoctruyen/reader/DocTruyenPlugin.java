package com.appdoctruyen.reader;

import android.Manifest;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.os.Build;
import androidx.core.app.ActivityCompat;
import androidx.core.content.ContextCompat;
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
            call.resolve();
        } catch (Exception e) {
            call.reject("Không bật được chế độ đọc nền: " + e.getMessage());
        }
    }

    @PluginMethod
    public void stop(PluginCall call) {
        getContext().stopService(new Intent(getContext(), ReadingService.class));
        call.resolve();
    }
}
