package com.novalabs.novallm;

import android.app.ActivityManager;
import android.content.Context;
import android.os.Handler;
import android.os.Looper;
import android.webkit.JavascriptInterface;
import android.webkit.WebView;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.BufferedReader;
import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.util.Iterator;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.atomic.AtomicBoolean;

/**
 * What the page can ask Android to do (window.NovaNative):
 *  - http: talk to your own AI server directly (no browser limits on http addresses or other sites),
 *  - download / models / remove: model files for the on-phone AI,
 *  - chat: an answer from the on-phone AI.
 * Results come back through window.novaNative(id, kind, data).
 * Only the app's own page is ever loaded in this WebView, so only it can call these.
 */
final class Bridge {
    private final Context context;
    private final WebView web;
    private final Handler ui = new Handler(Looper.getMainLooper());
    private final ExecutorService net = Executors.newCachedThreadPool();
    private final ExecutorService brain = Executors.newSingleThreadExecutor(); // one answer at a time
    private final Map<String, AtomicBoolean> stops = new ConcurrentHashMap<>();
    private final Map<String, HttpURLConnection> open = new ConcurrentHashMap<>();
    private final Runnable checkUpdate;

    Bridge(Context context, WebView web, Runnable checkUpdate) {
        this.context = context;
        this.web = web;
        this.checkUpdate = checkUpdate;
    }

    /** "Check for updates" in the settings: asks GitHub for a newer NovaLLM. */
    @JavascriptInterface
    public void checkUpdate() { checkUpdate.run(); }

    @JavascriptInterface
    public String version() {
        try { return context.getPackageManager().getPackageInfo(context.getPackageName(), 0).versionName; } catch (Exception e) { return ""; }
    }

    private File folder() {
        File f = new File(context.getFilesDir(), "models");
        //noinspection ResultOfMethodCallIgnored
        f.mkdirs();
        return f;
    }

    /** Only plain file names, so nothing outside the models folder can be touched. */
    private File model(String name) {
        if (name == null || !name.matches("[A-Za-z0-9._-]{1,120}") || !name.toLowerCase().endsWith(".gguf")) throw new IllegalArgumentException("Bad file name");
        return new File(folder(), name);
    }

    private void send(String id, String kind, String data) {
        String js = "window.novaNative&&novaNative(" + JSONObject.quote(id) + "," + JSONObject.quote(kind) + "," + JSONObject.quote(data == null ? "" : data) + ")";
        ui.post(() -> web.evaluateJavascript(js, null));
    }

    @JavascriptInterface
    public long ram() {
        ActivityManager.MemoryInfo m = new ActivityManager.MemoryInfo();
        ((ActivityManager) context.getSystemService(Context.ACTIVITY_SERVICE)).getMemoryInfo(m);
        return m.totalMem;
    }

    @JavascriptInterface
    public void cancel(String id) {
        AtomicBoolean s = stops.get(id);
        if (s != null) s.set(true);
        HttpURLConnection c = open.remove(id);
        if (c != null) net.execute(c::disconnect);
    }

    // ==================== your own server ====================

    @JavascriptInterface
    public void http(String id, String method, String address, String headers, String body) {
        net.execute(() -> {
            HttpURLConnection c = null;
            try {
                URL url = new URL(address);
                if (!"http".equals(url.getProtocol()) && !"https".equals(url.getProtocol())) throw new IllegalArgumentException("Only http and https addresses work.");
                c = (HttpURLConnection) url.openConnection();
                open.put(id, c);
                c.setConnectTimeout(10000);
                c.setReadTimeout(300000);
                c.setRequestMethod(method);
                JSONObject h = new JSONObject(headers);
                for (Iterator<String> it = h.keys(); it.hasNext(); ) { String k = it.next(); c.setRequestProperty(k, h.getString(k)); }
                if (body != null && !body.isEmpty()) {
                    c.setDoOutput(true);
                    try (OutputStream o = c.getOutputStream()) { o.write(body.getBytes(StandardCharsets.UTF_8)); }
                }
                int status = c.getResponseCode();
                send(id, "status", String.valueOf(status));
                InputStream in = status >= 400 ? c.getErrorStream() : c.getInputStream();
                if (in != null) {
                    try (BufferedReader r = new BufferedReader(new InputStreamReader(in, StandardCharsets.UTF_8))) {
                        String line;
                        while ((line = r.readLine()) != null) send(id, "line", line);
                    }
                }
                send(id, "end", "");
            } catch (Exception e) {
                send(id, "error", e.getMessage() == null ? e.toString() : e.getMessage());
            } finally {
                open.remove(id);
                if (c != null) c.disconnect();
            }
        });
    }

    // ==================== models for the on-phone AI ====================

    @JavascriptInterface
    public String models() {
        JSONArray a = new JSONArray();
        File[] files = folder().listFiles();
        if (files != null) for (File f : files) {
            if (!f.getName().endsWith(".gguf")) continue;
            try { a.put(new JSONObject().put("file", f.getName()).put("size", f.length())); } catch (Exception ignored) { }
        }
        return a.toString();
    }

    @JavascriptInterface
    public void remove(String file) {
        try { //noinspection ResultOfMethodCallIgnored
            model(file).delete();
        } catch (Exception ignored) { }
    }

    @JavascriptInterface
    public void download(String id, String address, String file) {
        AtomicBoolean stop = new AtomicBoolean(false);
        stops.put(id, stop);
        net.execute(() -> {
            File target, part;
            try {
                target = model(file);
                part = new File(folder(), file + ".part");
            } catch (Exception e) { send(id, "error", "Bad file name."); return; }
            HttpURLConnection c = null;
            try {
                URL url = new URL(address);
                if (!"https".equals(url.getProtocol())) throw new IllegalArgumentException("Only https links work.");
                c = (HttpURLConnection) url.openConnection();
                c.setInstanceFollowRedirects(true);
                c.setConnectTimeout(15000);
                c.setReadTimeout(60000);
                if (c.getResponseCode() != 200) throw new IllegalStateException("The download failed (" + c.getResponseCode() + ").");
                long total = c.getContentLengthLong(), done = 0, last = 0;
                if (total > 0 && folder().getUsableSpace() < total + 200_000_000L) throw new IllegalStateException("Not enough free space on the phone.");
                try (InputStream in = c.getInputStream(); OutputStream out = new FileOutputStream(part)) {
                    byte[] buf = new byte[1 << 16];
                    int n;
                    while ((n = in.read(buf)) > 0) {
                        if (stop.get()) throw new InterruptedException("Stopped.");
                        out.write(buf, 0, n);
                        done += n;
                        if (done - last > 4_000_000) { last = done; send(id, "progress", done + "/" + Math.max(total, 0)); }
                    }
                }
                if (!part.renameTo(target)) throw new IllegalStateException("Could not save the model.");
                send(id, "end", target.getName());
            } catch (Exception e) {
                //noinspection ResultOfMethodCallIgnored
                part.delete();
                send(id, "error", e.getMessage() == null ? e.toString() : e.getMessage());
            } finally {
                stops.remove(id);
                if (c != null) c.disconnect();
            }
        });
    }

    // ==================== an answer from the on-phone AI ====================

    @JavascriptInterface
    public void chat(String id, String file, String messages, double temperature) {
        AtomicBoolean stop = new AtomicBoolean(false);
        stops.put(id, stop);
        brain.execute(() -> {
            try {
                if (!Llm.ready) throw new IllegalStateException("The on-phone AI doesn't work on this phone's processor.");
                File f = model(file);
                if (!f.exists()) throw new IllegalStateException("This model is no longer on the phone.");
                String problem = Llm.load(f.getAbsolutePath());
                if (problem != null) throw new IllegalStateException(problem);
                JSONArray a = new JSONArray(messages);
                String[] roles = new String[a.length()], texts = new String[a.length()];
                for (int i = 0; i < a.length(); i++) { roles[i] = a.getJSONObject(i).getString("role"); texts[i] = a.getJSONObject(i).getString("content"); }
                problem = Llm.generate(roles, texts, (float) temperature, 4096, piece -> {
                    send(id, "tok", new String(piece, StandardCharsets.UTF_8));
                    return !stop.get();
                });
                if (problem != null) throw new IllegalStateException(problem);
                send(id, "end", "");
            } catch (Exception e) {
                send(id, "error", e.getMessage() == null ? e.toString() : e.getMessage());
            } finally {
                stops.remove(id);
            }
        });
    }
}
