package com.novalabs.novallm;

import android.annotation.SuppressLint;
import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.view.View;
import android.webkit.ValueCallback;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;

import androidx.webkit.WebViewAssetLoader;

/**
 * NovaLLM's phone interface. The page is built into the app and loads from an https address
 * (appassets.androidplatform.net), because the encryption (WebCrypto) needs a secure context.
 * It talks to your computer the same way as the web page, encrypted end to end.
 */
public class MainActivity extends Activity {
    private static final String HOME = "https://appassets.androidplatform.net/assets/index.html";
    private static final int PICK = 1;
    private WebView web;
    private ValueCallback<Uri[]> picked;
    private final Updater updater = new Updater(this);

    @SuppressLint("SetJavaScriptEnabled")
    @Override
    protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        web = new WebView(this);
        web.setBackgroundColor(0xFF120D1E);
        setContentView(web);

        WebSettings s = web.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);          // this is where it remembers your computer
        s.setMediaPlaybackRequiresUserGesture(false);
        s.setAllowFileAccess(false);
        s.setAllowContentAccess(false);
        s.setTextZoom(100);

        // Your own server and the on-phone AI (see Bridge.java). Only this app's own page is ever loaded here.
        web.addJavascriptInterface(new Bridge(this, web, () -> runOnUiThread(() -> updater.check(false))), "NovaNative");

        final WebViewAssetLoader assets = new WebViewAssetLoader.Builder()
                .addPathHandler("/assets/", new WebViewAssetLoader.AssetsPathHandler(this))
                .build();

        web.setWebViewClient(new WebViewClient() {
            @Override
            public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest request) {
                return assets.shouldInterceptRequest(request.getUrl());
            }

            @Override
            public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
                Uri u = request.getUrl();
                if ("appassets.androidplatform.net".equals(u.getHost())) return false;
                // Every other link (e.g. an address in an answer) opens in the phone's browser.
                try { startActivity(new Intent(Intent.ACTION_VIEW, u)); } catch (ActivityNotFoundException ignored) { }
                return true;
            }
        });

        web.setWebChromeClient(new WebChromeClient() {
            // Attaching a picture to the message: the phone's own file picker
            @Override
            public boolean onShowFileChooser(WebView view, ValueCallback<Uri[]> callback, FileChooserParams params) {
                if (picked != null) picked.onReceiveValue(null);
                picked = callback;
                try { startActivityForResult(params.createIntent(), PICK); }
                catch (ActivityNotFoundException e) { picked = null; return false; }
                return true;
            }
        });

        if (saved != null) web.restoreState(saved);
        else {
            web.loadUrl(withCode(getIntent()));
            updater.check(true); // a newer NovaLLM? then it asks whether to update
        }
    }

    /** A novallm://code/ABCD2345 link or a shared code is filled in right away. */
    private String withCode(Intent intent) {
        Uri data = intent != null ? intent.getData() : null;
        String code = data != null ? data.getLastPathSegment() : null;
        return code != null && code.matches("[A-Za-z0-9]{8}") ? HOME + "#code=" + code : HOME;
    }

    @Override
    protected void onActivityResult(int request, int result, Intent data) {
        if (request == PICK && picked != null) {
            picked.onReceiveValue(WebChromeClient.FileChooserParams.parseResult(result, data));
            picked = null;
            return;
        }
        super.onActivityResult(request, result, data);
    }

    @Override
    protected void onResume() {
        super.onResume();
        if (updater.waiting()) updater.install(); // back from allowing NovaLLM to install updates
    }

    @Override
    protected void onSaveInstanceState(Bundle out) {
        super.onSaveInstanceState(out);
        web.saveState(out);
    }

    @Override
    public void onBackPressed() {
        // First the page closes whatever is open (sidebar, panel); if there is nothing, the app exits.
        web.evaluateJavascript("window.novaBack?window.novaBack():false", v -> {
            if (!"true".equals(v)) MainActivity.super.onBackPressed();
        });
    }

    @Override
    protected void onDestroy() {
        if (web != null) { web.setVisibility(View.GONE); web.destroy(); }
        super.onDestroy();
    }
}
