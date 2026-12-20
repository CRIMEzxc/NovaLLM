/* NovaLLM's own window on Linux: shows the app's page (served by NovaLLM on this computer only) in a window,
 * without a browser. Links to other websites open in the browser.
 *
 * Usage: novallm-window <local.json> [icon.png]
 *   local.json is the file NovaLLM writes when it starts ({"port":8790,"token":"..."}). The token is read from
 *   the file, so it never shows up in the list of running programs.
 * Exit codes: 0 closed (or handed over to the window already open), 2 no desktop to show a window on,
 *   3 NovaLLM's address could not be read.
 * Build: gcc -O2 novallm-window.c -o novallm-window $(pkg-config --cflags --libs webkit2gtk-4.1)
 */
#include <gtk/gtk.h>
#include <webkit2/webkit2.h>
#include <string.h>

static char *home_url;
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

static void activate(GtkApplication *app, gpointer _)
{
    GList *open = gtk_application_get_windows(app);
    if (open) { gtk_window_present(GTK_WINDOW(open->data)); return; }

    char *data = g_build_filename(g_get_user_data_dir(), "novallm-window", NULL);
    char *cache = g_build_filename(g_get_user_cache_dir(), "novallm-window", NULL);
    WebKitWebsiteDataManager *store = webkit_website_data_manager_new("base-data-directory", data, "base-cache-directory", cache, NULL);
    WebKitWebContext *ctx = webkit_web_context_new_with_website_data_manager(store);
    g_free(data); g_free(cache);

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
    webkit_web_view_load_uri(view, home_url);
    gtk_widget_show_all(win);
    gtk_widget_grab_focus(GTK_WIDGET(view));
}

int main(int argc, char **argv)
{
    if (argc < 2) { g_printerr("usage: novallm-window <local.json> [icon.png]\n"); return 3; }
    g_set_prgname("novallm");          /* matches the menu entry (StartupWMClass=novallm) */
    g_set_application_name("NovaLLM");
    if (!gtk_init_check(&argc, &argv)) { g_printerr("novallm-window: no desktop to show a window on\n"); return 2; }
    home_url = read_url(argv[1]);
    if (!home_url) { g_printerr("novallm-window: could not read %s\n", argv[1]); return 3; }
    icon_path = argc > 2 ? argv[2] : NULL;

    /* One window: starting NovaLLM again brings the open window to the front */
    GtkApplication *app = gtk_application_new("app.novallm.NovaLLM", (GApplicationFlags)0);
    g_signal_connect(app, "activate", G_CALLBACK(activate), NULL);
    char *args[] = { argv[0], NULL };
    int status = g_application_run(G_APPLICATION(app), 1, args);
    g_object_unref(app);
    return status;
}
