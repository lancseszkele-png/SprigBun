# SprigBun · 芽团 2.0 Preview

![SprigBun cover](docs/Cover.png)

A Windows 11 x64 desktop companion with an original rigged rabbit, local reminders, player controls, focus sessions and optional streaming chat. [中文使用说明](README.zh-CN.md) · [Test evidence and known gaps](docs/TESTS.md) · [Security](SECURITY.md)

![Recorded Godot motion](docs/Demo.gif)

## Run

Extract the entire portable archive or use the per-user installer. Launch **SprigBun.exe** with Grove.exe and Grove.pck beside it. No Python, Blender or Godot editor is needed. The installer is unsigned. Check the SHA-256 values before use.

Drag the rabbit to reposition it. Right-click it or the tray icon to access the menu. Double-click for chat. Closing the panel leaves the companion running. Choose Quit to end the session. Double-click the tray icon to restore a hidden pet. Choose English in Settings. The natural-language reminder parser uses Chinese, with a date picker for manual entry.

Start a compatible Windows media session or select licensed local audio files in Music. Available commands follow reported session capabilities. Local playback requires the Windows Media Player COM component. Confirmations apply to master volume and app launches. Reminders require an awake, running app. Quiet hours and detected fullscreen apps defer alerts.

Offline rules are the default. For streaming chat, configure a model name and provider. The adapters use the documented [OpenAI](https://developers.openai.com/api/reference/resources/chat), [DeepSeek](https://api-docs.deepseek.com/api/create-chat-completion/) and [Ollama](https://docs.ollama.com/api/openai-compatibility) Chat Completions protocol. Custom servers must expose the complete endpoint and support text deltas over SSE. The optional LocalAI pack starts a checked Qwen model on loopback. It is separate from the public Windows binaries. Local data is unencrypted under %LOCALAPPDATA%\SprigBun2. Review the privacy notes before enabling a provider.

## Build on Windows

Use PowerShell 7, the 64-bit .NET Framework 4.x compiler and WPF assemblies shipped with Windows, WinMetadata, and a matching pair of Godot 4.5.1 stable x64 editor and export template from the [official release](https://github.com/godotengine/godot-builds/releases/tag/4.5.1-stable). Extract the editor archive and templates/windows_release_x86_64.exe from the TPZ into a tools folder. Use the console editor executable so the build waits for it. Run from the repository root.

~~~powershell
./build.ps1 -Tests -OutDir ./test-bin
./build.ps1 -Godot "$PWD/tools/Godot_v4.5.1-stable_win64_console.exe" -Template "$PWD/tools/windows_release_x86_64.exe" -OutDir "$PWD/dist"
./package.ps1 -BinDir ./dist -Destination ./release
~~~

For optional local inference, run **./installer/GetLocalAI.ps1 -BinDir ./dist** and select Qwen 0.5B in Settings. This downloads pinned model, runtime and license files. They are excluded by the release allowlist.

- Open **game/project.godot** for live editing. The Windows host sends small state snapshots to the renderer and reads interaction events. The renderer has no chat or API key access. The Godot scene can run alone for animation work.
- Edit **blender/SprigBun.blend** in Blender 5.0.1. **assets/SprigBun.glb** is the clean display export. The game GLB contains additional skinned props that the script hides by default. **blender/forest.py** procedurally rebuilds both from scratch and overwrites the generated blend, textures, previews and exports. Commit any manual edits before running the following command in a separate checkout.
- Test with a fresh empty directory using **SprigBun.exe --verify "absolute-empty-folder"**. This briefly shows real windows, captures only app views, measures both processes, and exits. QA data stays in the chosen directory. Do not publish that directory.

~~~powershell
blender -b --factory-startup --python-exit-code 1 -P blender/forest.py
~~~

See [.github/workflows/ci.yml](.github/workflows/ci.yml) for the complete Windows build job. Source and original character artwork are MIT. See [third-party notices](NOTICE.md).
