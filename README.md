# NovaLLM

Made by **NOVALabs**. Downloads and release notes: the [Releases](../../releases) page, or the website.

A local AI chat on your own computer: works with Ollama, LM Studio or any OpenAI-compatible server.
Your phone can join with a code, encrypted end to end.

## Downloads

| File | What it is |
|---|---|
| `NovaLLM-Setup.msi` | Windows 10 and 11, 64-bit. Double-click and it installs itself, puts a shortcut on the desktop and starts. No administrator rights and no .NET needed. To uninstall: Settings, Apps. Your chats are kept. |
| `NovaLLM-Mac.dmg` | macOS 14 or newer, Apple silicon and Intel. Open it and drag `NovaLLM.app` into Applications. It opens in its own window, like any app. (`NovaLLM-Mac.zip` is the same app as a zip.) |
| `NovaLLM-Linux-x64.tar.gz`, `NovaLLM-Linux-arm64.tar.gz` | Linux, 64-bit. Opens in its own window (uses WebKitGTK, `libwebkit2gtk-4.1`, which most desktops have). Easiest: `curl -fsSL https://raw.githubusercontent.com/CRIMEzxc/NovaLLM/main/installer/install-linux.sh \| bash` (no root needed). |
| `NovaLLM-Android.apk` | Android 7 or newer. Turns your phone into a remote for NovaLLM on your computer. |

**Warning on first start.** The installers are not digitally signed yet, because that needs a paid certificate.

- **Windows:** SmartScreen may warn you: press **More info**, then **Run anyway**.
- **Mac:** easiest is one command in Terminal, which macOS doesn't block: `curl -fsSL https://raw.githubusercontent.com/CRIMEzxc/NovaLLM/main/installer/install-mac.sh | bash`. With the disk image, macOS blocks the first start. Click the **?** on the message, then the link to **Privacy & Security**, press **Open Anyway** and confirm with your password. If NovaLLM can't start, it tells you why in a window, and the details are in `~/Library/Logs/NovaLLM.log`.
- **Android:** allow installs from your browser when Android asks (Settings → Allow from this source). The current APK is signed with a temporary key, so to install a newer one you may have to uninstall the old one first.

## Getting started (development)

1. Open `NovaLLM.sln` in Visual Studio.
2. **Ctrl+Shift+B** (build), then **F5** (run).
3. On first start, pick the engine: Ollama, LM Studio or your own server. If Ollama is missing, NovaLLM can install it for you, or show one command to paste into PowerShell or Terminal.

Chats from the earlier NOVA app show up here too (`%APPDATA%\NOVA`). On first start a copy is saved as `state.before-novallm.json`. Don't run the old NOVA at the same time.

## Memory, system monitor, read aloud

- **Memory:** write "Remember that..." in the chat, and it will know it in every chat. You can see and delete what it remembered on the Settings page. It is stored only on your computer.
- **This PC** (Ctrl+P): processor, memory, storage and NVIDIA graphics card, live. One button asks the model about it. (Not on Mac.)
- **Read aloud:** the speaker button under the answers. Uses the voices installed in Windows.

## Tools and plugins (from 3.2.0)

The model can use tools by itself when it needs them: a **clock** (today's date and time) and a **calculator** (exact math). You can turn them on and off in Settings under **Tools and plugins**. This only works with models that support tools (e.g. Llama 3.1, Qwen 2.5, Qwen 3, Mistral). Other models answer the same way as before.

**Plugin gallery:** NovaLLM comes with ready plugins: Gmail, Outlook, Telegram, Discord, News, Web (search and read pages), Notes, Files, Python, Currency, This computer, Weather, Wikipedia, Home Assistant, Word count. Install them in Settings > Tools and plugins > Plugin gallery. Some need a key or an address first (Settings button next to them); NovaLLM stores these encrypted. Most of them need Python 3. Their source is in `NovaLLM/Plugins`.

**Your own tool (plugin):** every subfolder of `%APPDATA%\NOVA\plugins` is a plugin with a `plugin.json` in it. A tool either calls a web address (`http`) or runs a program (`command`, e.g. a Python script). A detailed guide and 4 examples (weather, Wikipedia, word count, Home Assistant) are put there on first start: `plugins\README.txt` and `plugins\_examples`. To try an example: copy its folder one level up, press **Reload** in Settings, and turn it on.

Safety:
- New plugins are off by default.
- It always asks before a tool runs a program (there is also "Always allow", which you can undo in Settings).
- A web tool asks when it does more than read (POST etc.), or when the plugin asks for it.
- Values from the model can't "sneak in" a new command: every argument is passed separately, without a shell.
- Don't put secrets (e.g. API tokens) in plugin.json. Use an environment variable and refer to it as `{env_NAME}`.

The code: `Services/Tools/` (Tool.cs is the base, BuiltInTools.cs, PluginTool.cs, ToolRegistry.cs, PluginExamples.cs). For a new built-in tool, write a new `Tool` class and add it to the `ToolRegistry.BuiltIn()` list.

## Making a release (automatic)

GitHub builds the installers by itself for every new version:

1. Write the changes at the top of `CHANGELOG.md` (first line: a short summary, then `- New:`, `- Improved:`, `- Fixed:` lines).
2. Change the version in `NovaLLM/NovaLLM.csproj` and `NovaLLM.Mac/NovaLLM.Mac.csproj`.
3. Commit and push, then either push a tag (`git tag v3.2.3` and `git push origin v3.2.3`), or run the **Release** workflow from the Actions tab with the version number.

About 10 minutes later GitHub Releases has `NovaLLM-Setup.msi` (Windows), `NovaLLM-Mac.dmg` (Mac) and `NovaLLM-Android.apk` (Android), with the CHANGELOG text and the SHA-256 of every file.
The website reads them by itself: the new version appears on the Releases page, and the download buttons always fetch the newest installer, directly.
How it works: `.github/workflows/release.yml`.

## Website

The source is in `website-src` (the page built into the apps) and `site/` (the public website):

| Path | What it is |
|---|---|
| `site/web/` | the website for any static host, e.g. **Netlify**: drag the folder (or its zip) onto app.netlify.com/drop, or onto your site's Deploys page to update it |
| `site/neocities/` | the same site for Neocities (upload these files, or add a `NEOCITIES_API_KEY` repository secret and the Website workflow uploads them) |
| `site/novallm-google-sites.html` | the same site as embed code for Google Sites |
| `site/releases.js` | the release list, refreshed by GitHub after every release |

Short addresses work too: `/blog`, `/download`, `/releases`, `/help` and so on.

After changing `website-src`, run `python website-src/build.py`. It updates the `website` folder and the page built into the Windows, Mac and Android apps.

## Connecting from another device

1. In NovaLLM, press **Connect** and turn on **Allow connections**. An 8-character code appears.
2. On the other device, open the website (or the Android app) and type the code.
3. Press **Allow** on your computer. Done.

The code works once and lasts 10 minutes. The website can be opened in two ways:

- **On the same Wi-Fi:** at the address shown on the Connect page (for example `http://192.168.1.20:8765`). No internet needed. If the Windows firewall asks, allow "Private networks".
- **From anywhere:** on the public website (`site/web`).

### How safe is it?

- Messages over the internet pass through free public relays (EMQX, HiveMQ), but encrypted end to end (ECDH P-256, AES-256-GCM). The relay can't read them. It can see when, and from which IP addresses, two devices talk.
- The Wi-Fi connection is plain http, not encrypted. Fine on a home network; don't use it on public Wi-Fi.
- A connected device sees all your chats. You can remove it on the Connect page at any time.
- These relays are meant for testing and come with no guarantee. If one ever shuts down, the address can be changed in two places: `NovaLLM/Remote/RemoteHub.cs` (Brokers) and `website-src/page.js` (RELAYS).

## Editing in the Visual Studio designer

Build the project first (Ctrl+Shift+B), then double-click a `.xaml` file.

| File | What it is |
|---|---|
| `MainWindow.xaml` | the main window |
| `Views/BootView.xaml` | boot animation. Step through it with the `Progress` value (0..1) of the `Scene` element. Its length is set in the `Boot` storyboard |
| `Views/SetupView.xaml` | engine picker and install assistant |
| `Views/ModelsView.xaml`, `Views/ModelRow.xaml` | model library |
| `Views/DevicesView.xaml` | connecting with a code |
| `Views/SettingsView.xaml` | settings |
| `Views/WelcomeView.xaml` | start screen and its cards |
| `Views/BotMessage.xaml`, `Views/UserMessage.xaml` | messages |
| `Themes/Colors.xaml` | the base colors and fonts shown in the designer |
| `Themes/ThemeManager.cs` | **the six color themes**. One new line is enough for a new theme |
| `Themes/Styles.xaml` | the shape of buttons, boxes and switches |

Don't rename the elements' `x:Name`, because the code looks them up by that name.

## The code

| Path | What it is |
|---|---|
| `Services/ChatEngine.cs` | the chat |
| `Services/OllamaProvider.cs`, `Services/OpenAiProvider.cs` | the engines |
| `Services/EngineInstaller.cs` | the Ollama install assistant |
| `Assets/models-ollama.txt`, `Assets/models-lmstudio.txt` | the built-in model list, can be extended by hand |
| `Models/AppState.cs` | settings and roles (Persona) |
| `Remote/` | remote connection and encryption |
| `Services/Memory.cs`, `Services/Speaker.cs`, `Services/SystemInfo.cs` | memory, read aloud, system monitor |
| `NovaLLM.Mac/` | the Mac version. It uses the same engine; its interface is the web page |
| `android/` | the Android app (a WebView around the same web page) |
| `installer/` | scripts that build the MSI, the Mac app and DMG, and the release notes |
| `Controls/` | star, background, animations, formatted text |

## Building an exe

Double-click `build.bat`; the result is `dist\NovaLLM.exe`. Another computer needs the .NET 11 Desktop Runtime and the ASP.NET Core Runtime for it. If it has to work without them, change it to `--self-contained true` in `build.bat`.

## Licences

The installers include the Microsoft .NET runtime (MIT licence; its text is in the `runtime` folder).

The fonts (Onest, Unbounded) are used under the SIL Open Font License; their text is in the `Assets/Fonts` folder.
