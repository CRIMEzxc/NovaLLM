// NovaLLM's own window on a Mac. This is the app's main program (NovaLLM.app/Contents/MacOS/NovaLLM):
// it starts NovaLLM in the background with Contents/Resources/start.sh (or finds the one already running),
// then shows its page in a window, without a browser. Links to other websites open in the browser.
// Closing the window keeps the app in the Dock; NovaLLM itself keeps running in the background only while
// something needs it (your phone, a download), as before.
// Build: swiftc -O -swift-version 5 -target arm64-apple-macos14 main.swift -o NovaLLM (and x86_64, then lipo)
import Cocoa
import WebKit

final class AppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate, WKNavigationDelegate, WKUIDelegate, WKDownloadDelegate {
    private var window: NSWindow!
    private var web: WKWebView!
    private var home: URL?
    private var starting = false
    private var retries = 0

    func applicationDidFinishLaunching(_ note: Notification) {
        buildMenu()
        let config = WKWebViewConfiguration()
        config.websiteDataStore = .default()
        web = WKWebView(frame: NSRect(x: 0, y: 0, width: 1200, height: 800), configuration: config)
        web.navigationDelegate = self
        web.uiDelegate = self
        web.allowsBackForwardNavigationGestures = false
        web.allowsMagnification = false
        web.setValue(false, forKey: "drawsBackground") // the window's dark color shows while the page loads
        web.autoresizingMask = [.width, .height]

        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1200, height: 800),
                          styleMask: [.titled, .closable, .miniaturizable, .resizable],
                          backing: .buffered, defer: false)
        window.title = "NovaLLM"
        window.appearance = NSAppearance(named: .darkAqua)
        window.backgroundColor = NSColor(red: 0.07, green: 0.06, blue: 0.10, alpha: 1)
        window.minSize = NSSize(width: 420, height: 480)
        window.isReleasedWhenClosed = false
        window.delegate = self
        window.contentView = web
        window.center()
        window.setFrameAutosaveName("NovaLLM")
        window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
        showWaiting()
        start()
    }

    // Clicking the Dock icon brings the window back (and starts NovaLLM again if it stopped meanwhile)
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if !flag { window.makeKeyAndOrderFront(nil); retries = 0; start() }
        return true
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { false }

    // MARK: Starting NovaLLM

    /// The loading screen while NovaLLM starts: the same star as the app's startup animation, so one flows into the other
    private func showWaiting() {
        web.loadHTMLString(#"""
        <!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;height:100%;background:radial-gradient(60% 50% at 50% 45%,#2a1640 0,#120d1e 70%);color:#a99ebc;font:14px -apple-system,system-ui,sans-serif;-webkit-user-select:none;user-select:none;cursor:default;overflow:hidden}body{display:flex;flex-direction:column;align-items:center;justify-content:center}svg{width:96px;height:96px;filter:drop-shadow(0 0 22px rgba(255,140,90,.55));animation:p 2.4s ease-in-out infinite}#t{margin-top:30px;letter-spacing:.04em}.b{width:120px;height:2px;margin-top:16px;border-radius:2px;background:rgba(255,255,255,.08);overflow:hidden}.b i{display:block;width:40%;height:100%;background:linear-gradient(90deg,#ffae57,#ff5277);animation:b 1.3s ease-in-out infinite}#t.err{color:#ff7b8e;max-width:420px;text-align:center;line-height:1.5}@keyframes p{50%{transform:scale(1.06) rotate(6deg)}}@keyframes b{0%{transform:translateX(-110%)}100%{transform:translateX(260%)}}</style></head><body><svg viewBox="0 0 100 100"><defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset=".1" stop-color="#ffae57"/><stop offset="1" stop-color="#ff5277"/></linearGradient></defs><path d="M50 3C54 38 62 46 97 50C62 54 54 62 50 97C46 62 38 54 3 50C38 46 46 38 50 3Z" fill="url(#g)"/></svg><div id="t">Starting NovaLLM…</div><div class="b"><i></i></div></body></html>
        """#, baseURL: nil)
    }

    private func start() {
        if starting { return }
        starting = true
        let script = Bundle.main.resourceURL!.appendingPathComponent("start.sh").path
        DispatchQueue.global(qos: .userInitiated).async {
            let p = Process()
            p.executableURL = URL(fileURLWithPath: "/bin/bash")
            p.arguments = [script, "--no-browser"]
            p.standardInput = FileHandle.nullDevice
            p.standardOutput = FileHandle.nullDevice
            p.standardError = FileHandle.nullDevice
            var ok = false
            do { try p.run(); p.waitUntilExit(); ok = p.terminationStatus == 0 } catch { ok = false }
            let url = ok ? AppDelegate.savedURL() : nil
            DispatchQueue.main.async {
                self.starting = false
                if let url = url {
                    self.home = url
                    self.web.load(URLRequest(url: url))
                } else if ok {
                    self.fail("NovaLLM started, but its address could not be read. Details are in ~/Library/Logs/NovaLLM.log")
                } else {
                    NSApp.terminate(nil) // start.sh already said what is wrong
                }
            }
        }
    }

    /// The address and key NovaLLM writes when it starts (local.json in its settings folder, only you can read it).
    /// Where .NET puts that folder depends on its version, so look in each place and take the newest file.
    nonisolated private static func savedURL() -> URL? {
        let home = FileManager.default.homeDirectoryForCurrentUser
        var folders = [home.appendingPathComponent(".config"), home.appendingPathComponent("Library/Application Support")]
        if let x = ProcessInfo.processInfo.environment["XDG_CONFIG_HOME"], !x.isEmpty { folders.insert(URL(fileURLWithPath: x), at: 0) }
        let files = folders.map { $0.appendingPathComponent("NOVA/local.json") }
            .compactMap { f -> (URL, Date)? in
                guard let d = (try? FileManager.default.attributesOfItem(atPath: f.path))?[.modificationDate] as? Date else { return nil }
                return (f, d)
            }
            .sorted { $0.1 > $1.1 }
        for (file, _) in files {
            guard let data = try? Data(contentsOf: file),
                  let o = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
                  let port = (o["port"] as? NSNumber)?.intValue, let token = o["token"] as? String, token.count == 64 else { continue }
            return URL(string: "http://127.0.0.1:\(port)/#t=\(token)")
        }
        return nil
    }

    private func fail(_ text: String) {
        let a = NSAlert()
        a.alertStyle = .critical
        a.messageText = "NovaLLM could not start"
        a.informativeText = text
        a.runModal()
        NSApp.terminate(nil)
    }

    // If the page doesn't answer (NovaLLM stopped while the window was closed), start it again
    func webView(_ webView: WKWebView, didFailProvisionalNavigation navigation: WKNavigation!, withError error: Error) {
        guard home != nil else { return }
        if retries < 2 { retries += 1; showWaiting(); start() }
        else { fail("Its page doesn't answer: \(error.localizedDescription)\n\nDetails are in ~/Library/Logs/NovaLLM.log") }
    }

    func webView(_ webView: WKWebView, didFinish navigation: WKNavigation!) {
        if webView.url?.host == "127.0.0.1" { retries = 0 }
    }

    func webViewWebContentProcessDidTerminate(_ webView: WKWebView) {
        if let home = home { webView.load(URLRequest(url: home)) }
    }

    // MARK: Links, dialogs, files

    private static func isLocal(_ u: URL) -> Bool {
        switch u.scheme {
        case "about", "data", "blob": return true
        case "http": return u.host == "127.0.0.1" || u.host == "localhost"
        default: return false
        }
    }

    func webView(_ webView: WKWebView, decidePolicyFor action: WKNavigationAction,
                 decisionHandler: @escaping (WKNavigationActionPolicy) -> Void) {
        if action.shouldPerformDownload { decisionHandler(.download); return }
        if let u = action.request.url, !AppDelegate.isLocal(u) {
            NSWorkspace.shared.open(u) // other websites: in the browser
            decisionHandler(.cancel)
            return
        }
        decisionHandler(.allow)
    }

    func webView(_ webView: WKWebView, decidePolicyFor response: WKNavigationResponse,
                 decisionHandler: @escaping (WKNavigationResponsePolicy) -> Void) {
        decisionHandler(response.canShowMIMEType ? .allow : .download)
    }

    // Links that want a new window
    func webView(_ webView: WKWebView, createWebViewWith configuration: WKWebViewConfiguration,
                 for action: WKNavigationAction, windowFeatures: WKWindowFeatures) -> WKWebView? {
        if let u = action.request.url { NSWorkspace.shared.open(u) }
        return nil
    }

    func webView(_ webView: WKWebView, runJavaScriptAlertPanelWithMessage message: String,
                 initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping () -> Void) {
        let a = NSAlert(); a.messageText = message; a.addButton(withTitle: "OK")
        a.beginSheetModal(for: window) { _ in completionHandler() }
    }

    func webView(_ webView: WKWebView, runJavaScriptConfirmPanelWithMessage message: String,
                 initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping (Bool) -> Void) {
        let a = NSAlert(); a.messageText = message; a.addButton(withTitle: "OK"); a.addButton(withTitle: "Cancel")
        a.beginSheetModal(for: window) { r in completionHandler(r == .alertFirstButtonReturn) }
    }

    func webView(_ webView: WKWebView, runJavaScriptTextInputPanelWithPrompt prompt: String, defaultText: String?,
                 initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping (String?) -> Void) {
        let a = NSAlert(); a.messageText = prompt; a.addButton(withTitle: "OK"); a.addButton(withTitle: "Cancel")
        let field = NSTextField(frame: NSRect(x: 0, y: 0, width: 280, height: 24))
        field.stringValue = defaultText ?? ""
        a.accessoryView = field
        a.beginSheetModal(for: window) { r in completionHandler(r == .alertFirstButtonReturn ? field.stringValue : nil) }
    }

    // Choosing a file (for example a picture for the chat)
    func webView(_ webView: WKWebView, runOpenPanelWith parameters: WKOpenPanelParameters,
                 initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping ([URL]?) -> Void) {
        let o = NSOpenPanel()
        o.canChooseFiles = true
        o.canChooseDirectories = parameters.allowsDirectories
        o.allowsMultipleSelection = parameters.allowsMultipleSelection
        o.beginSheetModal(for: window) { r in completionHandler(r == .OK ? o.urls : nil) }
    }

    // Downloads go into the Downloads folder
    func webView(_ webView: WKWebView, navigationAction: WKNavigationAction, didBecome download: WKDownload) { download.delegate = self }
    func webView(_ webView: WKWebView, navigationResponse: WKNavigationResponse, didBecome download: WKDownload) { download.delegate = self }

    func download(_ download: WKDownload, decideDestinationUsing response: URLResponse, suggestedFilename: String,
                  completionHandler: @escaping (URL?) -> Void) {
        let folder = FileManager.default.urls(for: .downloadsDirectory, in: .userDomainMask)[0]
        let name = (suggestedFilename as NSString).lastPathComponent
        let base = (name as NSString).deletingPathExtension, ext = (name as NSString).pathExtension
        var target = folder.appendingPathComponent(name)
        var n = 2
        while FileManager.default.fileExists(atPath: target.path) {
            target = folder.appendingPathComponent(ext.isEmpty ? "\(base) \(n)" : "\(base) \(n).\(ext)")
            n += 1
        }
        completionHandler(target)
    }

    func downloadDidFinish(_ download: WKDownload) {}
    func download(_ download: WKDownload, didFailWithError error: Error, resumeData: Data?) {}

    // MARK: Menu

    @objc private func reloadPage(_ sender: Any?) {
        if let home = home { web.load(URLRequest(url: home)) }
    }

    private func buildMenu() {
        let main = NSMenu()

        let app = NSMenu()
        app.addItem(withTitle: "About NovaLLM", action: #selector(NSApplication.orderFrontStandardAboutPanel(_:)), keyEquivalent: "")
        app.addItem(.separator())
        app.addItem(withTitle: "Hide NovaLLM", action: #selector(NSApplication.hide(_:)), keyEquivalent: "h")
        let others = app.addItem(withTitle: "Hide Others", action: #selector(NSApplication.hideOtherApplications(_:)), keyEquivalent: "h")
        others.keyEquivalentModifierMask = [.command, .option]
        app.addItem(withTitle: "Show All", action: #selector(NSApplication.unhideAllApplications(_:)), keyEquivalent: "")
        app.addItem(.separator())
        app.addItem(withTitle: "Quit NovaLLM", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        main.addItem(withTitle: "NovaLLM", action: nil, keyEquivalent: "").submenu = app

        let edit = NSMenu(title: "Edit")
        edit.addItem(withTitle: "Undo", action: Selector(("undo:")), keyEquivalent: "z")
        let redo = edit.addItem(withTitle: "Redo", action: Selector(("redo:")), keyEquivalent: "z")
        redo.keyEquivalentModifierMask = [.command, .shift]
        edit.addItem(.separator())
        edit.addItem(withTitle: "Cut", action: #selector(NSText.cut(_:)), keyEquivalent: "x")
        edit.addItem(withTitle: "Copy", action: #selector(NSText.copy(_:)), keyEquivalent: "c")
        edit.addItem(withTitle: "Paste", action: #selector(NSText.paste(_:)), keyEquivalent: "v")
        edit.addItem(withTitle: "Select All", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
        main.addItem(withTitle: "Edit", action: nil, keyEquivalent: "").submenu = edit

        let view = NSMenu(title: "View")
        view.addItem(withTitle: "Reload", action: #selector(reloadPage(_:)), keyEquivalent: "r").target = self
        let full = view.addItem(withTitle: "Enter Full Screen", action: #selector(NSWindow.toggleFullScreen(_:)), keyEquivalent: "f")
        full.keyEquivalentModifierMask = [.command, .control]
        main.addItem(withTitle: "View", action: nil, keyEquivalent: "").submenu = view

        let win = NSMenu(title: "Window")
        win.addItem(withTitle: "Minimize", action: #selector(NSWindow.performMiniaturize(_:)), keyEquivalent: "m")
        win.addItem(withTitle: "Zoom", action: #selector(NSWindow.performZoom(_:)), keyEquivalent: "")
        win.addItem(withTitle: "Close", action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w")
        main.addItem(withTitle: "Window", action: nil, keyEquivalent: "").submenu = win

        NSApp.mainMenu = main
        NSApp.windowsMenu = win
    }
}

let app = NSApplication.shared
let delegate = AppDelegate()
app.delegate = delegate
app.setActivationPolicy(.regular)
app.run()
