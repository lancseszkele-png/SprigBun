# SprigBun · 芽团 2.0 Preview

![SprigBun cover](docs/Cover.png)

**[下载 Windows 预览版 · Download for Windows](https://github.com/lancseszkele-png/SprigBun/releases/tag/v2.0.0-preview.1)**　·　[演示视频 · Watch the demo](https://github.com/lancseszkele-png/SprigBun/releases/download/v2.0.0-preview.1/SprigBun-Demo.mp4)

芽团是一只住在 Windows 11 桌面上的 3D 森林兔。开始专注时，它会坐下翻书。音乐响起时，它会戴上耳机。你也可以告诉它「每隔一小时提醒我喝水」，核对时间后让它来提醒你。

**默认离线，无需账号。** 提醒、便签、待办和专注计时保存在本机。想多聊几句，可以另装本地模型，或在设置中选择云端服务。

Meet SprigBun, a small 3D forest rabbit for Windows 11. Start a focus session and it opens a book. Play music through a compatible player and it puts on headphones. Right-click to set a reminder, save an idea or check off a task.

The companion works offline without an account. Streaming AI chat is optional. Choose a local model or configure a cloud provider in Settings.

**欢迎一起升级芽团！** 想看它学会新动作、支持更多播放器，或发现了小问题？欢迎在 [Issues](https://github.com/lancseszkele-png/SprigBun/issues) 留言，也可以[提交改进](CONTRIBUTING.md)。

**Help SprigBun grow!** [Suggest a feature or share a test result](https://github.com/lancseszkele-png/SprigBun/issues), or [open a pull request](CONTRIBUTING.md) with a new animation, a fix or a translation.

[中文使用说明](README.zh-CN.md) · [Test evidence and known gaps](docs/TESTS.md) · [Security](SECURITY.md)

![Recorded Godot motion](docs/Demo.gif)

## 先试试 · Try it out

| 你想做什么 | 从哪里开始 |
| --- | --- |
| 陪我学习 | 右键打开「学习」，开始 25 分钟专注。计时结束后点「完成」，芽团会庆祝并记下时长。 |
| 帮我记件事 | 在「提醒」输入「明天早上七点叫我起床」，确认日期和时间。也可以使用日期选择器。 |
| 听点音乐 | 打开「音乐」，选择本地音频，或控制已在 Windows 中开始播放的兼容播放器。 |
| 看看兔子的动作 | 打开「背包」预览动作，在「装扮」里调整大小、围巾和叶片颜色。 |

[动作总览 · Motions](docs/Motions.png) · [提醒 · Reminders](docs/Reminders.png) · [音乐 · Music](docs/Music.png) · [学习 · Study](docs/Study.png) · [设置 · Settings](docs/Settings.png)

Windows 11 x64 · MIT · Preview. The installer is unsigned. Alerts require the app to be running and the computer awake.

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
