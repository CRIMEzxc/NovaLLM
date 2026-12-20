package com.novalabs.novallm;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Intent;
import android.content.SharedPreferences;
import android.net.Uri;
import android.os.Build;
import android.os.Handler;
import android.os.Looper;
import android.provider.Settings;

import androidx.core.content.FileProvider;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.util.Locale;

/**
 * Updates the app itself: looks at the newest NovaLLM release on GitHub, and if it is newer than this app,
 * asks whether to update. Then it downloads the new .apk and opens Android's installer, which installs it
 * over this one (your chats and saved computer stay). Nothing is installed without your OK in Android's own window.
 */
final class Updater {
    private static final String LATEST = "https://api.github.com/repos/CRIMEzxc/NovaLLM/releases/latest";
    private static final String APK = "NovaLLM-Android.apk";
    private final Activity activity;
    private final Handler ui = new Handler(Looper.getMainLooper());
    private final boolean hu = Locale.getDefault().getLanguage().equals("hu");
    private File pending;

    Updater(Activity activity) { this.activity = activity; }

    private String t(String hungarian, String english) { return hu ? hungarian : english; }

    /** quiet: at start, it only speaks up if there is something new, and at most once a day per version. */
    void check(boolean quiet) {
        new Thread(() -> {
            try {
                JSONObject release = new JSONObject(get(LATEST));
                String tag = release.getString("tag_name").replaceFirst("^v", "");
                String url = null;
                JSONArray assets = release.getJSONArray("assets");
                for (int i = 0; i < assets.length(); i++)
                    if (APK.equals(assets.getJSONObject(i).getString("name"))) url = assets.getJSONObject(i).getString("browser_download_url");
                String mine = activity.getPackageManager().getPackageInfo(activity.getPackageName(), 0).versionName;
                if (url == null || compare(tag, mine) <= 0) {
                    if (!quiet) ui.post(() -> say(t("A NovaLLM naprakész (" + mine + ").", "NovaLLM is up to date (" + mine + ").")));
                    return;
                }
                SharedPreferences p = activity.getSharedPreferences("update", 0);
                if (quiet && tag.equals(p.getString("later", "")) && System.currentTimeMillis() - p.getLong("at", 0) < 86_400_000L) return;
                String body = release.optString("body", "");
                int cut = body.indexOf("### ");
                String notes = (cut > 0 ? body.substring(0, cut) : body).trim();
                if (notes.length() > 600) notes = notes.substring(0, 600) + "…";
                final String link = url, whatsNew = notes;
                ui.post(() -> ask(tag, mine, whatsNew, link));
            } catch (Exception e) {
                if (!quiet) ui.post(() -> say(t("Nem sikerült megnézni, van-e újabb verzió.", "Couldn't check for a new version.")));
            }
        }).start();
    }

    private void ask(String tag, String mine, String notes, String url) {
        if (activity.isFinishing()) return;
        new AlertDialog.Builder(activity)
                .setTitle(t("Frissíted a NovaLLM-et?", "Update NovaLLM?"))
                .setMessage(t("Elérhető az új verzió: " + tag + " (most: " + mine + ").", "A new version is ready: " + tag + " (you have " + mine + ").")
                        + (notes.isEmpty() ? "" : "\n\n" + notes)
                        + t("\n\nA beszélgetéseid és a mentett géped megmaradnak.", "\n\nYour chats and saved computer stay."))
                .setPositiveButton(t("Frissítés", "Update"), (d, w) -> download(url, tag))
                .setNegativeButton(t("Később", "Later"), (d, w) -> activity.getSharedPreferences("update", 0).edit()
                        .putString("later", tag).putLong("at", System.currentTimeMillis()).apply())
                .show();
    }

    private void download(String url, String tag) {
        AlertDialog progress = new AlertDialog.Builder(activity).setTitle(t("Letöltés…", "Downloading…")).setMessage("0%").setCancelable(false).create();
        progress.show();
        new Thread(() -> {
            try {
                File dir = new File(activity.getCacheDir(), "updates");
                //noinspection ResultOfMethodCallIgnored
                dir.mkdirs();
                File apk = new File(dir, "NovaLLM-" + tag + ".apk");
                HttpURLConnection c = (HttpURLConnection) new URL(url).openConnection();
                c.setInstanceFollowRedirects(true);
                c.setConnectTimeout(15000);
                c.setReadTimeout(60000);
                long total = c.getContentLengthLong(), done = 0;
                try (InputStream in = c.getInputStream(); OutputStream out = new FileOutputStream(apk)) {
                    byte[] buf = new byte[1 << 16];
                    int n, shown = -1;
                    while ((n = in.read(buf)) > 0) {
                        out.write(buf, 0, n);
                        done += n;
                        int pct = total > 0 ? (int) (done * 100 / total) : -1;
                        if (pct != shown) { shown = pct; final int p = pct; ui.post(() -> progress.setMessage(p >= 0 ? p + "%" : "…")); }
                    }
                } finally { c.disconnect(); }
                ui.post(() -> { progress.dismiss(); pending = apk; install(); });
            } catch (Exception e) {
                ui.post(() -> { progress.dismiss(); say(t("A letöltés nem sikerült: ", "The download failed: ") + e.getMessage()); });
            }
        }).start();
    }

    /** Opens Android's installer. The first time Android asks you to allow NovaLLM to install updates. */
    void install() {
        if (pending == null || !pending.exists()) return;
        if (Build.VERSION.SDK_INT >= 26 && !activity.getPackageManager().canRequestPackageInstalls()) {
            say(t("Engedélyezd, hogy a NovaLLM frissíthesse magát, aztán lépj vissza.", "Allow NovaLLM to install updates, then come back."));
            activity.startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + activity.getPackageName())));
            return; // MainActivity.onResume calls install() again
        }
        Uri uri = FileProvider.getUriForFile(activity, activity.getPackageName() + ".files", pending);
        Intent i = new Intent(Intent.ACTION_VIEW).setDataAndType(uri, "application/vnd.android.package-archive")
                .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_ACTIVITY_NEW_TASK);
        pending = null;
        activity.startActivity(i);
    }

    boolean waiting() { return pending != null; }

    private void say(String text) {
        if (!activity.isFinishing()) new AlertDialog.Builder(activity).setMessage(text).setPositiveButton("OK", null).show();
    }

    private static String get(String address) throws Exception {
        HttpURLConnection c = (HttpURLConnection) new URL(address).openConnection();
        c.setRequestProperty("Accept", "application/vnd.github+json");
        c.setConnectTimeout(10000);
        c.setReadTimeout(15000);
        try (InputStream in = c.getInputStream()) {
            ByteArrayOutputStream b = new ByteArrayOutputStream();
            byte[] buf = new byte[8192];
            int n;
            while ((n = in.read(buf)) > 0) b.write(buf, 0, n);
            return b.toString(StandardCharsets.UTF_8.name());
        } finally { c.disconnect(); }
    }

    /** 3.10.0 > 3.9.2 */
    static int compare(String a, String b) {
        String[] x = a.split("\\."), y = b.split("\\.");
        for (int i = 0; i < Math.max(x.length, y.length); i++) {
            int p = i < x.length ? num(x[i]) : 0, q = i < y.length ? num(y[i]) : 0;
            if (p != q) return Integer.compare(p, q);
        }
        return 0;
    }

    private static int num(String s) {
        try { return Integer.parseInt(s.replaceAll("[^0-9].*$", "")); } catch (NumberFormatException e) { return 0; }
    }
}
