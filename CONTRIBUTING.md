# 一起升级芽团 · Contributing

欢迎帮芽团学会新动作、适配更多播放器，或改进提醒、翻译和文档。即使不会编程，也可以在 [Issues](https://github.com/lancseszkele-png/SprigBun/issues) 分享想法或测试结果。

- 报告问题时，请写明芽团版本、Windows 版本、复现步骤、预期和实际结果。反馈音乐控制时，附上播放器名称和版本，以及哪些操作能用。
- 提交代码或美术改进时，请从 `main` 新建分支，尽量让每个 Pull Request 只解决一个问题。说明改动和测试方法，涉及动作时附上只展示角色的截图或短视频。
- 请用虚构的数据做测试。公开前检查截图和日志，移除个人信息、聊天、提醒、凭据与本机路径。安全问题请按 [安全政策](SECURITY.md) 私下报告。

## English

Feature ideas and compatibility reports are welcome in [Issues](https://github.com/lancseszkele-png/SprigBun/issues). Include app and Windows versions, steps to reproduce and expected versus observed behavior. For a pull request, branch from `main`, focus on one change and describe how you tested it.

Use an isolated checkout and synthetic test data. Start with the Windows build instructions in README.md. Run the default test suite before submitting changes. For media changes, run the silent fixture test and record the playback component and supported actions. For motion changes, inspect the game viewport at three sizes, including a left and right profile. Submit only original or redistributable assets, with attribution and license notes.

Never commit local credentials, databases, private application paths, screenshots of personal desktops, model weights or generated Godot caches. Report security concerns privately as described in SECURITY.md.
