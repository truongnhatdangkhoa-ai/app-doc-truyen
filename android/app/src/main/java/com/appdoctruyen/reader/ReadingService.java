package com.appdoctruyen.reader;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Intent;
import android.content.pm.ServiceInfo;
import android.os.Build;
import android.os.Bundle;
import android.os.IBinder;
import android.os.PowerManager;
import android.support.v4.media.MediaMetadataCompat;
import android.support.v4.media.session.MediaSessionCompat;
import android.support.v4.media.session.PlaybackStateCompat;
import androidx.core.app.NotificationCompat;
import androidx.core.app.ServiceCompat;

/** Giữ app chạy khi tắt màn hình trong lúc nghe truyện, và hiện bảng điều khiển trên màn hình khoá
 *  (đọc / tạm dừng, câu trước / câu sau, chương trước / chương sau, kéo tua trong chương). */
public class ReadingService extends Service {

    static final String CHANNEL = "doc_truyen";
    static final String ACTION_STOP = "com.appdoctruyen.reader.STOP";
    static final String ACTION_MEDIA = "com.appdoctruyen.reader.MEDIA";
    static ReadingService inst;

    private PowerManager.WakeLock wakeLock;
    private MediaSessionCompat session;
    private boolean started = false;
    private String title = "Đọc và nghe truyện", chapter = "";
    private boolean playing = true;
    private long pos = 0, dur = 0;

    @Override
    public void onCreate() {
        super.onCreate();
        inst = this;
        session = new MediaSessionCompat(this, "doctruyen");
        session.setCallback(new MediaSessionCompat.Callback() {
            @Override public void onPlay() { DocTruyenPlugin.emitMedia("play", 0); }
            @Override public void onPause() { DocTruyenPlugin.emitMedia("pause", 0); }
            @Override public void onStop() { DocTruyenPlugin.emitMedia("pause", 0); }
            @Override public void onSkipToNext() { DocTruyenPlugin.emitMedia("next", 0); }
            @Override public void onSkipToPrevious() { DocTruyenPlugin.emitMedia("prev", 0); }
            @Override public void onFastForward() { DocTruyenPlugin.emitMedia("next", 0); }
            @Override public void onRewind() { DocTruyenPlugin.emitMedia("prev", 0); }
            @Override public void onSeekTo(long ms) { DocTruyenPlugin.emitMedia("seek", Math.round(ms / 1000.0)); }
            @Override public void onCustomAction(String action, Bundle extras) { DocTruyenPlugin.emitMedia(action, 0); }
        });
        session.setActive(true);
    }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        String a = intent != null ? intent.getAction() : null;
        if (ACTION_STOP.equals(a)) {
            DocTruyenPlugin.emitStop();
            return START_NOT_STICKY;
        }
        if (ACTION_MEDIA.equals(a)) {
            DocTruyenPlugin.emitMedia(intent.getStringExtra("m"), 0);
            if (started) return START_NOT_STICKY;
        }
        if (intent != null && intent.hasExtra("title")) {
            String t = intent.getStringExtra("title");
            if (t != null && !t.isEmpty()) title = t;
            playing = true;
        }
        NotificationManager nm = getSystemService(NotificationManager.class);
        if (Build.VERSION.SDK_INT >= 26 && nm != null) {
            NotificationChannel ch = new NotificationChannel(CHANNEL, "Đang đọc truyện", NotificationManager.IMPORTANCE_LOW);
            ch.setShowBadge(false);
            nm.createNotificationChannel(ch);
        }
        int type = Build.VERSION.SDK_INT >= 29 ? ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PLAYBACK : 0;
        ServiceCompat.startForeground(this, 1, build(), type);
        started = true;
        applySession();
        lock();
        return START_NOT_STICKY;
    }

    /** Trang báo trạng thái mới (câu đang đọc, đang đọc hay tạm dừng). */
    void setState(String t, String c, boolean p, long at, long total) {
        if (t != null && !t.isEmpty()) title = t;
        if (c != null) chapter = c;
        playing = p;
        pos = Math.max(0, at);
        dur = Math.max(0, total);
        applySession();
        lock();
        if (started) {
            NotificationManager nm = getSystemService(NotificationManager.class);
            if (nm != null) nm.notify(1, build());
        }
    }

    private void applySession() {
        if (session == null) return;
        MediaMetadataCompat.Builder mb = new MediaMetadataCompat.Builder()
            .putString(MediaMetadataCompat.METADATA_KEY_TITLE, chapter.isEmpty() ? title : chapter)
            .putString(MediaMetadataCompat.METADATA_KEY_ARTIST, title)
            .putString(MediaMetadataCompat.METADATA_KEY_ALBUM, title);
        if (dur > 0) mb.putLong(MediaMetadataCompat.METADATA_KEY_DURATION, dur * 1000);
        session.setMetadata(mb.build());
        PlaybackStateCompat st = new PlaybackStateCompat.Builder()
            .setActions(PlaybackStateCompat.ACTION_PLAY | PlaybackStateCompat.ACTION_PAUSE | PlaybackStateCompat.ACTION_PLAY_PAUSE
                | PlaybackStateCompat.ACTION_SKIP_TO_NEXT | PlaybackStateCompat.ACTION_SKIP_TO_PREVIOUS
                | PlaybackStateCompat.ACTION_FAST_FORWARD | PlaybackStateCompat.ACTION_REWIND
                | PlaybackStateCompat.ACTION_SEEK_TO | PlaybackStateCompat.ACTION_STOP)
            .addCustomAction(new PlaybackStateCompat.CustomAction.Builder("prevCh", "Chương trước", android.R.drawable.ic_media_previous).build())
            .addCustomAction(new PlaybackStateCompat.CustomAction.Builder("nextCh", "Chương sau", android.R.drawable.ic_media_next).build())
            .setState(playing ? PlaybackStateCompat.STATE_PLAYING : PlaybackStateCompat.STATE_PAUSED, pos * 1000, 0f)
            .build();
        session.setPlaybackState(st);
    }

    private PendingIntent act(String m, int code) {
        Intent i = new Intent(this, ReadingService.class).setAction(ACTION_MEDIA).putExtra("m", m);
        return PendingIntent.getService(this, code, i, PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT);
    }

    private Notification build() {
        Intent open = getPackageManager().getLaunchIntentForPackage(getPackageName());
        PendingIntent openPi = PendingIntent.getActivity(this, 0, open, PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT);
        String where = dur > 0 ? "Câu " + (pos + 1) + "/" + dur : "";
        return new NotificationCompat.Builder(this, CHANNEL)
            .setSmallIcon(playing ? android.R.drawable.ic_media_play : android.R.drawable.ic_media_pause)
            .setContentTitle(chapter.isEmpty() ? title : chapter)
            .setContentText(title)
            .setSubText(where)
            .setContentIntent(openPi)
            .setOngoing(playing)
            .setSilent(true)
            .setShowWhen(false)
            .setVisibility(NotificationCompat.VISIBILITY_PUBLIC)
            .addAction(android.R.drawable.ic_media_previous, "Chương trước", act("prevCh", 11))
            .addAction(android.R.drawable.ic_media_rew, "Câu trước", act("prev", 12))
            .addAction(playing ? android.R.drawable.ic_media_pause : android.R.drawable.ic_media_play, playing ? "Tạm dừng" : "Đọc", act(playing ? "pause" : "play", 13))
            .addAction(android.R.drawable.ic_media_ff, "Câu sau", act("next", 14))
            .addAction(android.R.drawable.ic_media_next, "Chương sau", act("nextCh", 15))
            .setStyle(new androidx.media.app.NotificationCompat.MediaStyle()
                .setMediaSession(session.getSessionToken())
                .setShowActionsInCompactView(1, 2, 3))
            .build();
    }

    private void lock() {
        if (wakeLock == null) {
            PowerManager pm = (PowerManager) getSystemService(POWER_SERVICE);
            if (pm != null) {
                wakeLock = pm.newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "doctruyen:reading");
                wakeLock.setReferenceCounted(false);
            }
        }
        if (wakeLock == null) return;
        if (playing) wakeLock.acquire(4L * 60 * 60 * 1000);
        else if (wakeLock.isHeld()) wakeLock.release();
    }

    @Override
    public void onDestroy() {
        if (wakeLock != null && wakeLock.isHeld()) wakeLock.release();
        wakeLock = null;
        if (session != null) { session.setActive(false); session.release(); session = null; }
        if (inst == this) inst = null;
        started = false;
        super.onDestroy();
    }

    @Override
    public IBinder onBind(Intent intent) {
        return null;
    }
}
