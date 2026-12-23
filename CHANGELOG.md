# NovaLLM changes

A new version: write its section at the top, set the same version in both .csproj files, then push a tag (for example `v3.2.0`).
The first line is the summary. Every change is one line that starts with `- New:`, `- Improved:` or `- Fixed:`.
The website reads these from GitHub by itself.

## 3.7.2
Updates that just work, with their progress.
- New: NovaLLM updates itself on Windows, Mac and Linux: when there is a new version it asks, then shows the download (version, MB downloaded, percent and a bar), installs it and starts again by itself. Your chats and settings stay. "Check for updates" is in Settings too
- Improved: Android shows the same update window with the app's icon, MB, percent and a bar, and it can be cancelled
- Fixed: Android updates didn't install, because every version was signed with a different temporary key. Now the app recognizes this and explains the one-time reinstall (and keeps the new version in Downloads)

## 3.7.1
A startup animation.
- New: The apps open with an animation: the NovaLLM star comes in with a glow, rings and sparks, and the name writes itself (Mac, Linux, Android). A click skips it; with "reduce motion" it is a short fade
- New: Mac and Linux show the star while NovaLLM starts, so the window is there at once. On Linux the window opens right away too, and if NovaLLM can't start, it says why in the window

## 3.7.0
Work mode, and a morning briefing.
- New: Work mode (Settings): nothing leaves your computer and its network. Your phone connects on the same Wi-Fi only (no relay), plugins that use the internet are off, and only engines on this computer or network answer. For workplaces that don't allow outside AI
- New: Morning briefing (Settings): every day at the time you set, NovaLLM looks at today's calendar and your unread e-mail (Outlook) and writes what your day looks like into a new chat. It only reads, it sends nothing. "Make one now" too
- Improved: Plugins say whether they use the internet

## 3.6.0
NovaLLM can take care of your e-mail, and reads aloud better.
- New: E-mail assistant (Settings): it looks at your new e-mail every few minutes and answers it by itself, with Outlook. The reply goes into Drafts, or, if you allow it and it is sure, it is sent, with a line saying NovaLLM wrote it. It only ever answers the e-mail itself, so an e-mail can't make it do anything else
- New: Outlook plugin: write to people by name ("send an e-mail to Nagy József"): it finds them in your contacts, the address book and your recent e-mails, and asks you if it isn't sure who you mean. New tool: find someone's e-mail address
- New: Reading aloud on Windows: pick the Hungarian and English voice, set the speed, try them
- New: Read answers aloud by itself, when they are finished (Windows, Mac, Linux, phone)
- Improved: The website's real AI: Smart is now a bigger model that speaks every language well

## 3.5.0
Every plugin comes installed, and the settings stay still while you use them.
- New: Every plugin comes installed and switched on. The ones that need an account (Gmail, Telegram, Discord, Home Assistant) switch on as soon as you fill it in. A plugin you remove stays removed
- Fixed: The settings panel no longer redraws while you type, pick from a list or press a button: boxes stopped closing and losing what you typed every few seconds
- New: On the website, every plugin can be downloaded by itself, or all of them in one .zip, and a short video shows how plugins work
- New: The website's chatbot can turn on a real AI that runs in your browser (Chrome, Edge, Safari 26), free and private

## 3.4.2
The Outlook plugin answers e-mail and knows your calendar.
- New: Outlook plugin: reply to an e-mail (reply or reply all), as a draft or sent right away. The original stays quoted under it, like when you press Reply
- New: Outlook plugin: your calendar, today, tomorrow, a given day or a whole week, repeating meetings included
- Improved: Reading aloud sounds much better: it picks the nicest voice on your device (Premium, Enhanced, Natural), reads sentence by sentence without stopping halfway, and skips code, links, tables, list marks and emoji
- New: Settings, Reading aloud: choose the Hungarian and English voice, set the speed, and try them

## 3.4.1
The Outlook plugin can read your e-mail now.
- New: Outlook plugin: look at your newest e-mails (inbox, sent or drafts; only unread ones, or from someone), and read one in full. It stays unread in Outlook
- New: It works from your phone too, through your PC's Outlook, and it asks before it looks
- Improved: Installed plugins from the gallery update themselves when NovaLLM brings a newer version, and their new tools are switched on

## 3.4.0
NovaLLM on Mac and Linux is now a real app with its own window, not a page in the browser.
- New: Mac: NovaLLM opens in its own window, with its icon in the Dock and the usual menus (Cmd+Q quits, Cmd+W closes the window)
- New: Linux: NovaLLM opens in its own window too, and starting it again brings that window to the front
- Improved: Links to other websites still open in your browser; downloads go to the Downloads folder
- Improved: Linux without the WebKitGTK library: NovaLLM opens in a Chrome or Chromium app window, or in the browser, and the installer says what to install
- Improved: The secret key of the page is no longer written into the log file

## 3.3.1
NovaLLM on Linux, and an easier way to install it on a Mac.
- New: Linux version (64-bit Intel/AMD and ARM). One command installs it, with an app menu entry, no root needed
- New: Mac: one command in Terminal installs or updates NovaLLM, and macOS doesn't block it. The disk image is still there too
- New: Install videos on the website for the Terminal way on Mac, and for Linux
- Improved: On Linux the Ollama assistant shows the install command and opens a terminal

## 3.3.0
Much more from your phone, and the app can run AI by itself.
- New: Android app: AI on the phone itself, with no computer and no internet (llama.cpp). Download a small model from the settings
- New: Android app: connect straight to your own server (Ollama, LM Studio, llama.cpp or any OpenAI-compatible server)
- New: Android app: it checks for a newer version and asks whether to update, instead of downloading it again from the website
- New: Settings from your phone: model, thinking, creativity, roles, memory, tools and plugins, and connected devices
- New: Run any tool or plugin by hand from the settings, and allow a tool the model wants to use from your phone
- New: Plugin gallery with one-click install: Gmail (search, read, draft, send), Outlook, Telegram, Discord, News, Web search and reading, Notes, Files, Python, Currency, This computer (open a link, copy text), Weather, Wikipedia, Home Assistant
- New: Plugins can ask for settings (an address, a key) that you fill in once in NovaLLM. They are stored encrypted
- Improved: Typing the code shown on your computer is enough to connect a new device. If you want, NovaLLM can still ask first (Connect, "Ask me before a new device joins")
- Improved: Text in the app and on the website can't be selected by accident any more

## 3.2.2
Mac: if NovaLLM can't start, it now tells you why.
- Fixed: On Mac, NovaLLM no longer fails silently. If it can't start, a window says why, and every start is written to the log
- Fixed: On Mac, if the browser doesn't open by itself, NovaLLM tries a second way
- Improved: Opening NovaLLM straight from the disk image now tells you to drag it into Applications first
- Improved: New install videos on the website for Android, and the Mac video shows the ? button and Open Anyway step by step

## 3.2.1
Easier start, and NovaLLM is now on Android.
- New: Android app: your phone becomes a remote for NovaLLM on your PC, with the same chats, encrypted, from anywhere
- New: Install assistant: if Ollama is missing, NovaLLM installs it with one click, or shows one command to paste into PowerShell or Terminal
- New: NovaLLM notices by itself when Ollama is ready, you don't have to click anything
- Improved: The Mac version shows the same install help in its settings

## 3.2.0
Plugins: the model can now use tools, and you can add your own.
- New: Tools: the model checks the date and time, and calculates exactly instead of guessing
- New: Plugins: add your own tools with one small plugin.json file. A tool can call a web address or run a program, such as a Python script
- New: Ready-made examples: weather, Wikipedia, word counter and Home Assistant
- New: NovaLLM asks you before a tool runs a program or changes something, with an Always allow option
- New: Mac version comes as a .dmg: open it and drag NovaLLM into Applications
- Improved: Every tool the model used shows under its answer, with the result when you point at it
- Improved: Models that cannot use tools simply answer as before
- Improved: The installers show NOVALabs as the maker

## 3.1.0
It remembers you, it speaks, and it comes with a real installer.
- New: Memory: start a message with "Remember that" and NovaLLM knows it in every chat
- New: This PC: live processor, memory, storage and NVIDIA readings (Windows)
- New: Read aloud button under every answer
- New: Windows installer that brings everything it needs, with a desktop shortcut and clean uninstall
- New: A version for Mac
- Fixed: The used connection code is replaced by itself
