# JKplayer 开发说明

工程位置：`E:\JKplayer-dev`。使用 Visual Studio 打开 `JKplayer.sln`，或使用 VS Code 打开整个目录。

需要 .NET 9 SDK（当前已安装 9.0.309）。播放引擎、uosc、字体、图标和许可证已经放回工程中，日常编译不依赖原安装目录。

## 编译与运行

在工程根目录的 PowerShell 中执行：

```powershell
.\scripts\build.ps1
.\scripts\run-dev.ps1
```

`run-dev.ps1` 默认使用工程内 `.dev-data`，方便开发时保持正式收藏独立。程序仍然使用原来的单实例互斥锁，请先退出已运行的 JKplayer。要明确使用正式收藏，可运行 `run-dev.ps1 -UseRealData`；建议先备份正式数据。

应用源码在 `JKplayer\JKplayer\`，收藏和项目数据代码在 `JKplayer.Core\JKplayer.Core\`。保留了恢复时的目录结构，以便与 `.recovery\raw` 对照。

## 验证

```powershell
.\scripts\test-recovery.ps1
.\scripts\test-playback.ps1
```

第一组对原版和恢复版分别运行 50 项数据行为检查。第二组对两版运行播放和解码检查（19 项观察，包括两个封面像素哈希）。测试结果放在 `artifacts` 下，每次运行创建新目录。

播放测试使用 `artifacts\media-fixtures` 中自建的 AVI、PNG 和 WAV 样例。它们不是用户媒体。生成工具保存在 `scripts\make-media-fixtures.py`，需要 Python 和 Pillow；已生成的样例也随源码备份保留。

## 发布

```powershell
.\scripts\publish.ps1 -SelfContained
```

生成 `dist\JKplayer\JKplayer.exe` 及运行依赖。整个文件夹是一份可独立运行的发布版；首次发布需要 NuGet 下载对应运行环境。

安装包脚本从旧聊天记录恢复，并按当前路径调整：

```powershell
.\scripts\build-installer.ps1 -CompilerPath '你的 Inno Setup 目录\ISCC.exe' -Version '1.1.0'
```

需要 Inno Setup 6.7 或更新版本。安装器编译和安装/升级/卸载流程本次尚未重新验证；原 Setup 保留原样，当前无需重新安装软件即可继续开发。

如果将来播放引擎文件误删，可从原安装目录运行 `scripts\restore-dependencies.ps1` 恢复。该脚本会核对 libmpv 的恢复基准哈希。

## 保留与备份

源码、解决方案、脚本、`.git` 历史和 `backups` 都属于开发资料。不要因为已有安装包而删除它们。`backups` 中的源码归档与外部输出归档提供额外副本；大型原生 DLL 不进入 Git，仍随工程保留，且可从原安装包找回。
