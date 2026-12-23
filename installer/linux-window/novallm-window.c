/* NovaLLM's own window on Linux: shows the app's page (served by NovaLLM on this computer only) in a window,
 * without a browser. Links to other websites open in the browser.
 *
 * Usage: novallm-window <local.json> [icon.png] [--wait <file>]
 *   --wait: show a loading screen until the launcher writes "ok" (or "FAIL: why") into the file.
 *   local.json is the file NovaLLM writes when it starts ({"port":8790,"token":"..."}). The token is read from
 *   the file, so it never shows up in the list of running programs.
 * Exit codes: 0 closed (or handed over to the window already open), 2 no desktop to show a window on,
 *   3 NovaLLM's address could not be read.
 * Build: gcc -O2 novallm-window.c -o novallm-window $(pkg-config --cflags --libs webkit2gtk-4.1)
 */
#include <gtk/gtk.h>
#include <webkit2/webkit2.h>
#include <string.h>
#include <glib/gstdio.h>

static char *home_url;
static const char *saved_file, *wait_file;
static WebKitWebView *the_view;
static int waited;

/* The loading screen while NovaLLM starts (the same star as the app's startup animation) */
static const char *SPLASH = "<!doctype html><html><head><meta charset=\"utf-8\"><style>html,body{margin:0;height:100%;background:radial-gradient(60% 50% at 50% 45%,#2a1640 0,#120d1e 70%);color:#a99ebc;font:14px -apple-system,system-ui,sans-serif;-webkit-user-select:none;user-select:none;cursor:default;overflow:hidden}body{display:flex;flex-direction:column;align-items:center;justify-content:center}svg{width:96px;height:96px;filter:drop-shadow(0 0 22px rgba(255,140,90,.55));animation:p 2.4s ease-in-out infinite}#t{margin-top:30px;letter-spacing:.04em}.b{width:120px;height:2px;margin-top:16px;border-radius:2px;background:rgba(255,255,255,.08);overflow:hidden}.b i{display:block;width:40%;height:100%;background:linear-gradient(90deg,#ffae57,#ff5277);animation:b 1.3s ease-in-out infinite}#t.err{color:#ff7b8e;max-width:420px;text-align:center;line-height:1.5}@keyframes p{50%{transform:scale(1.06) rotate(6deg)}}@keyframes b{0%{transform:translateX(-110%)}100%{transform:translateX(260%)}}</style></head><body><svg viewBox=\"0 0 100 100\"><defs><linearGradient id=\"g\" x1=\"0\" y1=\"0\" x2=\"1\" y2=\"1\"><stop offset=\".1\" stop-color=\"#ffae57\"/><stop offset=\"1\" stop-color=\"#ff5277\"/></linearGradient></defs><path d=\"M50 3C54 38 62 46 97 50C62 54 54 62 50 97C46 62 38 54 3 50C38 46 46 38 50 3Z\" fill=\"url(#g)\"/></svg><div id=\"t\">Starting NovaLLM…</div><div class=\"b\"><i></i></div></body></html>";
static const char *icon_path;

static char *read_url(const char *file)
{
    char *text = NULL;
    if (!g_file_get_contents(file, &text, NULL, NULL)) return NULL;
    char *url = NULL;
    GMatchInfo *m = NULL;
    GRegex *port = g_regex_new("\"port\"\\s*:\\s*([0-9]{2,5})", 0, 0, NULL);
    GRegex *token = g_regex_new("\"token\"\\s*:\\s*\"([0-9a-f]{64})\"", 0, 0, NULL);
    char *p = NULL, *t = NULL;
    if (g_regex_match(port, text, 0, &m)) p = g_match_info_fetch(m, 1);
    g_match_info_free(m); m = NULL;
    if (g_regex_match(token, text, 0, &m)) t = g_match_info_fetch(m, 1);
    g_match_info_free(m);
    if (p && t) url = g_strdup_printf("http://127.0.0.1:%s/#t=%s", p, t);
    g_free(p); g_free(t); g_regex_unref(port); g_regex_unref(token);
    memset(text, 0, strlen(text));
    g_free(text);
    return url;
}

static gboolean is_local(const char *uri)
{
    return g_str_has_prefix(uri, "http://127.0.0.1:") || g_str_has_prefix(uri, "http://localhost:")
        || g_str_has_prefix(uri, "about:") || g_str_has_prefix(uri, "data:") || g_str_has_prefix(uri, "blob:");
}

static void open_outside(GtkWidget *w, const char *uri)
{
    GError *e = NULL;
    if (!gtk_show_uri_on_window(GTK_WINDOW(gtk_widget_get_toplevel(w)), uri, GDK_CURRENT_TIME, &e)) {
        g_warning("could not open %s: %s", uri, e->message);
        g_error_free(e);
    }
}

static gboolean on_policy(WebKitWebView *view, WebKitPolicyDecision *d, WebKitPolicyDecisionType type, gpointer _)
{
    if (type == WEBKIT_POLICY_DECISION_TYPE_RESPONSE) {
        if (!webkit_response_policy_decision_is_mime_type_supported(WEBKIT_RESPONSE_POLICY_DECISION(d))) {
            webkit_policy_decision_download(d); /* goes to the Downloads folder */
            return TRUE;
        }
        return FALSE;
    }
    WebKitNavigationAction *a = webkit_navigation_policy_decision_get_navigation_action(WEBKIT_NAVIGATION_POLICY_DECISION(d));
    const char *uri = webkit_uri_request_get_uri(webkit_navigation_action_get_request(a));
    if (type == WEBKIT_POLICY_DECISION_TYPE_NEW_WINDOW_ACTION || !is_local(uri)) {
        open_outside(GTK_WIDGET(view), uri); /* other websites, and links that want a new window: the browser */
        webkit_policy_decision_ignore(d);
        return TRUE;
    }
    return FALSE;
}

/* Right-click menu only where you type (cut, copy, paste); nowhere else, like an app */
static gboolean on_menu(WebKitWebView *v, WebKitContextMenu *menu, GdkEvent *e, WebKitHitTestResult *hit, gpointer _)
{
    return !webkit_hit_test_result_context_is_editable(hit);
}

/* If the page's process crashed, load it again */
static void on_crash(WebKitWebView *v, WebKitWebProcessTerminationReason r, gpointer _)
{
    webkit_web_view_load_uri(v, home_url);
}

/* The launcher writes the wait file when NovaLLM is ready ("ok") or couldn't start ("FAIL: why") */
static gboolean poll_ready(gpointer _)
{
    char *text = NULL;
    if (g_file_get_contents(wait_file, &text, NULL, NULL)) {
        if (g_str_has_prefix(text, "FAIL")) {
            char *msg = g_strescape(text + (text[4] == ':' ? 5 : 4), NULL);
            char *js = g_strdup_printf("var t=document.getElementById('t');t.className='err';t.textContent=\"NovaLLM couldn't start:\" + ' ' + \"%s\";document.querySelector('.b').remove()", g_strstrip(msg));
            webkit_web_view_evaluate_javascript(the_view, js, -1, NULL, NULL, NULL, NULL, NULL);
            g_free(js); g_free(msg);
        } else {
            g_free(home_url);
            home_url = read_url(saved_file);
            if (home_url) webkit_web_view_load_uri(the_view, home_url);
        }
        g_free(text);
        g_remove(wait_file);
        return G_SOURCE_REMOVE;
    }
    if (++waited > 4 * 90) { /* 90 seconds */
        webkit_web_view_evaluate_javascript(the_view, "var t=document.getElementById('t');t.className='err';t.textContent='NovaLLM is taking too long to start. Its log: ~/.local/state/novallm/NovaLLM.log'", -1, NULL, NULL, NULL, NULL, NULL);
        return G_SOURCE_REMOVE;
    }
    return G_SOURCE_CONTINUE;
}

static void activate(GtkApplication *app, gpointer _)
{
    GList *open = gtk_application_get_windows(app);
    if (open) { gtk_window_present(GTK_WINDOW(open->data)); return; }

    char *data = g_build_filename(g_get_user_data_dir(), "novallm-window", NULL);
    char *cache = g_build_filename(g_get_user_cache_dir(), "novallm-window", NULL);
    WebKitWebsiteDataManager *store = webkit_website_data_manager_new("base-data-directory", data, "base-cache-directory", cache, NULL);
    WebKitWebContext *ctx = webkit_web_context_new_with_website_data_manager(store);
    g_free(data); g_free(cache);

    /* dark from the first moment, no white flash before the page paints */
    GtkCssProvider *css = gtk_css_provider_new();
    gtk_css_provider_load_from_data(css, "window, window * { background-color: #120d1e; }", -1, NULL);
    gtk_style_context_add_provider_for_screen(gdk_screen_get_default(), GTK_STYLE_PROVIDER(css), GTK_STYLE_PROVIDER_PRIORITY_APPLICATION);
    g_object_unref(css);

    GtkWidget *win = gtk_application_window_new(app);
    gtk_window_set_title(GTK_WINDOW(win), "NovaLLM");
    gtk_window_set_default_size(GTK_WINDOW(win), 1200, 800);
    if (icon_path) gtk_window_set_icon_from_file(GTK_WINDOW(win), icon_path, NULL);

    WebKitWebView *view = WEBKIT_WEB_VIEW(webkit_web_view_new_with_context(ctx));
    WebKitSettings *s = webkit_web_view_get_settings(view);
    webkit_settings_set_enable_developer_extras(s, FALSE);
    webkit_settings_set_javascript_can_open_windows_automatically(s, FALSE);
    webkit_settings_set_enable_back_forward_navigation_gestures(s, FALSE);
    GdkRGBA bg = { 0.07, 0.06, 0.10, 1 };
    webkit_web_view_set_background_color(view, &bg);
    g_signal_connect(view, "decide-policy", G_CALLBACK(on_policy), NULL);
    g_signal_connect(view, "context-menu", G_CALLBACK(on_menu), NULL);
    g_signal_connect(view, "web-process-terminated", G_CALLBACK(on_crash), NULL);

    gtk_container_add(GTK_CONTAINER(win), GTK_WIDGET(view));
    the_view = view;
    if (wait_file) {
        webkit_web_view_load_html(view, SPLASH, NULL);
        g_timeout_add(250, poll_ready, NULL);
    } else {
        webkit_web_view_load_uri(view, home_url);
    }
    gtk_widget_show_all(win);
    gtk_widget_grab_focus(GTK_WIDGET(view));
}

int main(int argc, char **argv)
{
    if (argc < 2) { g_printerr("usage: novallm-window <local.json> [icon.png] [--wait <file>]\n"); return 3; }
    /* --wait <file>: show the loading screen until the launcher says NovaLLM is ready */
    for (int i = 1; i + 1 < argc; i++) if (strcmp(argv[i], "--wait") == 0) { wait_file = argv[i + 1]; argv[i] = NULL; argc = i; break; }
    g_set_prgname("novallm");          /* matches the menu entry (StartupWMClass=novallm) */
    g_set_application_name("NovaLLM");
    if (!gtk_init_check(&argc, &argv)) { g_printerr("novallm-window: no desktop to show a window on\n"); return 2; }
    saved_file = argv[1];
    home_url = wait_file ? NULL : read_url(argv[1]);
    if (!wait_file && !home_url) { g_printerr("novallm-window: could not read %s\n", argv[1]); return 3; }
    icon_path = argc > 2 ? argv[2] : NULL;

    /* One window: starting NovaLLM again brings the open window to the front */
    GtkApplication *app = gtk_application_new("app.novallm.NovaLLM", (GApplicationFlags)0);
    g_signal_connect(app, "activate", G_CALLBACK(activate), NULL);
    char *args[] = { argv[0], NULL };
    int status = g_application_run(G_APPLICATION(app), 1, args);
    g_object_unref(app);
    return status;
}
