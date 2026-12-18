# NovaLLM changes

A new version: write its section at the top, set the same version in both .csproj files, then push a tag (for example `v3.2.0`).
The first line is the summary. Every change is one line that starts with `- New:`, `- Improved:` or `- Fixed:`.
The website reads these from GitHub by itself.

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
