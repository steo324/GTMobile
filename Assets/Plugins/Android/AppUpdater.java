package com.ballistikstudios.gtmobile;

import android.app.Activity;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.pm.PackageInstaller;
import android.net.Uri;
import android.os.Build;
import android.provider.Settings;

import java.io.File;
import java.io.FileInputStream;
import java.io.InputStream;
import java.io.OutputStream;

/** Installiert eine bereits geladene und gepruefte APK ueber den Paketinstallierer von Android (der Nutzer bestaetigt dort). */
public class AppUpdater {
    private static final String ACTION = "com.ballistikstudios.gtmobile.INSTALL_STATUS";
    private static volatile String state = "";      // "", busy, confirm, ok, error:<Text>
    private static BroadcastReceiver receiver;

    public static String state() { return state; }

    public static boolean canInstall(Activity a) { return a.getPackageManager().canRequestPackageInstalls(); }

    public static void openPermission(Activity a) {
        a.startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + a.getPackageName())));
    }

    public static void install(final Activity a, final String path) {
        state = "busy";
        register(a);
        new Thread(new Runnable() {
            @Override public void run() {
                PackageInstaller.Session s = null;
                try {
                    File f = new File(path);
                    PackageInstaller pi = a.getPackageManager().getPackageInstaller();
                    for (PackageInstaller.SessionInfo old : pi.getMySessions()) {
                        try { pi.abandonSession(old.getSessionId()); } catch (Exception ignored) { }
                    }
                    PackageInstaller.SessionParams p = new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
                    p.setAppPackageName(a.getPackageName());   // nur ein Update dieses Spiels
                    p.setSize(f.length());
                    int id = pi.createSession(p);
                    s = pi.openSession(id);
                    try (InputStream in = new FileInputStream(f); OutputStream out = s.openWrite("update", 0, f.length())) {
                        byte[] buf = new byte[1 << 16];
                        int n;
                        while ((n = in.read(buf)) > 0) out.write(buf, 0, n);
                        s.fsync(out);
                    }
                    int flags = PendingIntent.FLAG_UPDATE_CURRENT;
                    if (Build.VERSION.SDK_INT >= 31) flags |= PendingIntent.FLAG_MUTABLE;   // Android traegt den Status ein
                    Intent i = new Intent(ACTION).setPackage(a.getPackageName());
                    s.commit(PendingIntent.getBroadcast(a, id, i, flags).getIntentSender());
                } catch (Exception e) {
                    if (s != null) s.abandon();
                    state = "error:" + e.getMessage();
                } finally {
                    if (s != null) s.close();
                }
            }
        }).start();
    }

    private static void register(final Activity a) {
        if (receiver != null) return;
        receiver = new BroadcastReceiver() {
            @Override public void onReceive(Context c, Intent i) {
                int st = i.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE);
                if (st == PackageInstaller.STATUS_PENDING_USER_ACTION) {
                    state = "confirm";
                    Intent ask = i.getParcelableExtra(Intent.EXTRA_INTENT);
                    try { a.startActivity(ask); } catch (Exception e) { state = "error:" + e.getMessage(); }
                } else if (st == PackageInstaller.STATUS_SUCCESS) {
                    state = "ok";
                } else if (st == PackageInstaller.STATUS_FAILURE_ABORTED) {
                    state = "error:abgebrochen";
                } else if (st == PackageInstaller.STATUS_FAILURE_STORAGE) {
                    state = "error:zu wenig Speicherplatz";
                } else if (st == PackageInstaller.STATUS_FAILURE_CONFLICT || st == PackageInstaller.STATUS_FAILURE_INCOMPATIBLE) {
                    state = "error:passt nicht zur installierten Version";
                } else if (st == PackageInstaller.STATUS_FAILURE_BLOCKED) {
                    state = "error:vom Handy blockiert";
                } else {
                    state = "error:" + i.getStringExtra(PackageInstaller.EXTRA_STATUS_MESSAGE);
                }
            }
        };
        IntentFilter f = new IntentFilter(ACTION);
        Context app = a.getApplicationContext();
        if (Build.VERSION.SDK_INT >= 33) app.registerReceiver(receiver, f, Context.RECEIVER_NOT_EXPORTED);
        else app.registerReceiver(receiver, f);
    }
}
