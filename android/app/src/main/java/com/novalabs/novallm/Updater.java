package com.novalabs.novallm;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.ContentValues;
import android.content.pm.PackageInfo;
import android.content.pm.PackageManager;
import android.content.pm.Signature;
import android.graphics.Typeface;
import android.provider.MediaStore;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.View;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ProgressBar;
import android.widget.ScrollView;
import android.widget.TextView;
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
        Card card = new Card(t("Új verzió: NovaLLM " + tag, "New version: NovaLLM " + tag),
                t("Most ez van fent: " + mine + ". A beszélgetéseid és a mentett géped megmaradnak.",
                  "You have " + mine + ". Your chats and saved computer stay."));
        if (!notes.isEmpty()) card.notes(notes);
        new AlertDialog.Builder(activity).setView(card.root)
                .setPositiveButton(t("Frissítés", "Update"), (d, w) -> download(url, tag))
                .setNegativeButton(t("Később", "Later"), (d, w) -> activity.getSharedPreferences("update", 0).edit()
                        .putString("later", tag).putLong("at", System.currentTimeMillis()).apply())
                .show();
    }

    /** The window while it downloads: the app's icon, "NovaLLM 3.7.2 downloading… 12.3 MB / 58.1 MB (21%)" and a bar. */
    private final class Card {
        final LinearLayout root;
        final TextView line;
        final ProgressBar bar;

        Card(String title, String text) {
            float dp = activity.getResources().getDisplayMetrics().density;
            root = new LinearLayout(activity);
            root.setOrientation(LinearLayout.VERTICAL);
            int pad = (int) (22 * dp);
            root.setPadding(pad, pad, pad, (int) (6 * dp));
            LinearLayout head = new LinearLayout(activity);
            head.setGravity(Gravity.CENTER_VERTICAL);
            ImageView icon = new ImageView(activity);
            icon.setImageDrawable(activity.getApplicationInfo().loadIcon(activity.getPackageManager()));
            head.addView(icon, new LinearLayout.LayoutParams((int) (48 * dp), (int) (48 * dp)));
            TextView name = new TextView(activity);
            name.setText(title);
            name.setTextSize(TypedValue.COMPLEX_UNIT_SP, 18);
            name.setTypeface(Typeface.DEFAULT_BOLD);
            name.setPadding((int) (14 * dp), 0, 0, 0);
            head.addView(name);
            root.addView(head);
            line = new TextView(activity);
            line.setText(text);
            line.setPadding(0, (int) (14 * dp), 0, (int) (10 * dp));
            root.addView(line);
            bar = new ProgressBar(activity, null, android.R.attr.progressBarStyleHorizontal);
            bar.setMax(1000);
            bar.setVisibility(View.GONE);
            root.addView(bar, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, (int) (10 * dp)));
        }

        void notes(String text) {
            TextView v = new TextView(activity);
            v.setText(text);
            v.setAlpha(0.8f);
            ScrollView scroll = new ScrollView(activity);
            scroll.addView(v);
            root.addView(scroll, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT,
                    (int) (Math.min(220, 18 * (1 + text.split("\n").length)) * activity.getResources().getDisplayMetrics().density)));
        }

        void progress(String tag, long done, long total) {
            bar.setVisibility(View.VISIBLE);
            bar.setIndeterminate(total <= 0);
            if (total > 0) bar.setProgress((int) (done * 1000 / total));
            String mb = total > 0 ? String.format(Locale.US, "%.2fMB/%.2fMB (%d%%)", done / 1048576.0, total / 1048576.0, done * 100 / total)
                    : String.format(Locale.US, "%.2fMB", done / 1048576.0);
            line.setText(t(tag + " letöltése folyamatban…\n", "Downloading " + tag + "…\n") + mb);
        }
    }

    private volatile boolean stop;

    private void download(String url, String tag) {
        Card card = new Card("NovaLLM " + tag, t("Kapcsolódás…", "Connecting…"));
        card.progress(tag, 0, 0);
        stop = false;
        AlertDialog progress = new AlertDialog.Builder(activity).setView(card.root).setCancelable(false)
                .setNegativeButton(t("Mégse", "Cancel"), (d, w) -> stop = true).create();
        progress.show();
        new Thread(() -> {
            File dir = new File(activity.getCacheDir(), "updates");
            File apk = new File(dir, "NovaLLM-" + tag + ".apk");
            try {
                // old downloads go
                File[] old = dir.listFiles();
                if (old != null) for (File f : old) //noinspection ResultOfMethodCallIgnored
                    f.delete();
                //noinspection ResultOfMethodCallIgnored
                dir.mkdirs();
                HttpURLConnection c = (HttpURLConnection) new URL(url).openConnection();
                c.setInstanceFollowRedirects(true);
                c.setConnectTimeout(15000);
                c.setReadTimeout(60000);
                long total = c.getContentLengthLong(), done = 0, shown = 0;
                try (InputStream in = c.getInputStream(); OutputStream out = new FileOutputStream(apk)) {
                    byte[] buf = new byte[1 << 16];
                    int n;
                    while ((n = in.read(buf)) > 0) {
                        if (stop) throw new InterruptedException();
                        out.write(buf, 0, n);
                        done += n;
                        long now = System.currentTimeMillis();
                        if (now - shown > 150) { shown = now; final long d = done; ui.post(() -> card.progress(tag, d, total)); }
                    }
                } finally { c.disconnect(); }
                if (total > 0 && done != total) throw new java.io.IOException(t("megszakadt a letöltés", "the download was cut off"));
                final long d = done;
                ui.post(() -> { card.progress(tag, d, d); progress.dismiss(); pending = apk; pendingTag = tag; install(); });
            } catch (InterruptedException e) {
                //noinspection ResultOfMethodCallIgnored
                apk.delete();
                ui.post(progress::dismiss);
            } catch (Exception e) {
                //noinspection ResultOfMethodCallIgnored
                apk.delete();
                ui.post(() -> { progress.dismiss(); say(t("A letöltés nem sikerült: ", "The download failed: ") + e.getMessage()); });
            }
        }).start();
    }

    private String pendingTag = "";

    /** Opens Android's installer. The first time Android asks you to allow NovaLLM to install updates. */
    void install() {
        if (pending == null || !pending.exists()) return;
        if (!sameKey(pending)) { otherKey(pending, pendingTag); pending = null; return; }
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

    /** Android installs an update only if it is signed with the same key as the app you have. */
    @SuppressWarnings("deprecation")
    private boolean sameKey(File apk) {
        try {
            PackageManager pm = activity.getPackageManager();
            if (Build.VERSION.SDK_INT >= 28) {
                PackageInfo mine = pm.getPackageInfo(activity.getPackageName(), PackageManager.GET_SIGNING_CERTIFICATES);
                PackageInfo next = pm.getPackageArchiveInfo(apk.getPath(), PackageManager.GET_SIGNING_CERTIFICATES);
                if (next == null || next.signingInfo == null || mine.signingInfo == null) return true; // can't tell: let Android decide
                for (Signature a : next.signingInfo.getApkContentsSigners())
                    for (Signature b : mine.signingInfo.getApkContentsSigners()) if (a.equals(b)) return true;
                return false;
            }
            PackageInfo mine = pm.getPackageInfo(activity.getPackageName(), PackageManager.GET_SIGNATURES);
            PackageInfo next = pm.getPackageArchiveInfo(apk.getPath(), PackageManager.GET_SIGNATURES);
            if (next == null || next.signatures == null || mine.signatures == null) return true;
            for (Signature a : next.signatures) for (Signature b : mine.signatures) if (a.equals(b)) return true;
            return false;
        } catch (Exception e) {
            return true;
        }
    }

    /** The new version has another key than this one (older versions were built with a temporary key):
     *  Android can't install it over this one, so it has to be removed once and the new one installed. */
    private void otherKey(File apk, String tag) {
        Uri saved = keep(apk, tag);
        String where = saved != null
                ? t("Az új verziót elmentettem a Letöltések mappába (NovaLLM-" + tag + ".apk).", "The new version is saved in Downloads (NovaLLM-" + tag + ".apk).")
                : t("Az új verziót a weboldalról töltheted le.", "Get the new version from the website.");
        new AlertDialog.Builder(activity)
                .setTitle(t("Egyszer újra kell telepíteni", "Reinstall once"))
                .setMessage(t("Ez a NovaLLM még régi, ideiglenes kulccsal készült, ezért az Android nem tudja rátelepíteni az újat. "
                                + "Egyszer töröld a mostanit, és telepítsd az újat – utána a frissítések maguktól mennek.\n\n",
                        "This NovaLLM was built with an old, temporary key, so Android can't install the new one over it. "
                                + "Remove this one once and install the new one – after that, updates just work.\n\n")
                        + where + t("\n\nA telefonon a gép párosítását újra meg kell adni (a beszélgetések a gépen vannak, megmaradnak).",
                        "\n\nYou'll pair your computer again on the phone (your chats are on the computer and stay)."))
                .setPositiveButton(t("Régi eltávolítása", "Remove the old one"), (d, w) ->
                        activity.startActivity(new Intent(Intent.ACTION_DELETE, Uri.parse("package:" + activity.getPackageName()))))
                .setNeutralButton(t("Weboldal", "Website"), (d, w) -> activity.startActivity(new Intent(Intent.ACTION_VIEW,
                        Uri.parse("https://github.com/CRIMEzxc/NovaLLM/releases/latest/download/NovaLLM-Android.apk"))))
                .setNegativeButton(t("Később", "Later"), null)
                .show();
    }

    /** Copies the .apk into Downloads (Android 10+), so it is still there after this app is removed. */
    private Uri keep(File apk, String tag) {
        if (Build.VERSION.SDK_INT < 29) return null;
        try {
            ContentValues v = new ContentValues();
            v.put(MediaStore.Downloads.DISPLAY_NAME, "NovaLLM-" + tag + ".apk");
            v.put(MediaStore.Downloads.MIME_TYPE, "application/vnd.android.package-archive");
            Uri uri = activity.getContentResolver().insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, v);
            if (uri == null) return null;
            try (InputStream in = new java.io.FileInputStream(apk); OutputStream out = activity.getContentResolver().openOutputStream(uri)) {
                if (out == null) return null;
                byte[] buf = new byte[1 << 16];
                int n;
                while ((n = in.read(buf)) > 0) out.write(buf, 0, n);
            }
            return uri;
        } catch (Exception e) {
            return null;
        }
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
