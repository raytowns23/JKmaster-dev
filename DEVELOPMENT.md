# JKmaster 开发说明

在工程根目录使用 Visual Studio 打开 `JKmaster.sln`，或使用 VS Code 打开整个目录。

后续功能与产品拆分方案见 [开发决策记录](docs/DEVELOPMENT-DECISIONS.md)。该记录描述规划，不代表当前版本已支持这些功能。

需要 .NET 9 SDK（当前已安装 9.0.309）。播放引擎、uosc、字体、图标和许可证已经放回工程中，日常编译不依赖原安装目录。

## 编译与运行

在工程根目录的 PowerShell 中执行：

```powershell
.\scripts\build.ps1
.\scripts\run-dev.ps1
```

`build.ps1` 会先校验 `native\libmpv-2.dll` 和 `player-config\scripts\uosc\bin\ziggy-windows.exe`。新克隆中缺少任一文件时，脚本会按照受版本控制的依赖清单自动下载压缩包，同时校验压缩包和提取文件的 SHA-256。`run-dev.ps1`、测试脚本和 `publish.ps1` 使用同一依赖检查；已有文件若校验失败则停止，不会静默覆盖。

`run-dev.ps1` 默认通过 `JKMASTER_DATA_DIR` 使用工程内 `.dev-data`，方便开发时保持正式收藏独立。当前单实例标识为 `Local\JKmaster.Desktop`。要明确使用正式收藏，可运行 `run-dev.ps1 -UseRealData`；默认本机目录为 `%LOCALAPPDATA%\JKmaster`。

应用源码在 `JKmaster\JKmaster\`，收藏和项目数据代码在 `JKmaster.Core\JKmaster.Core\`。

主程序输出为 `JKmaster.exe` / `JKmaster.dll`，核心库输出为 `JKmaster.Core.dll`。源码命名空间也统一为 `JKmaster` 和 `JKmaster.Core`。

## 验证

```powershell
.\scripts\test-core.ps1
.\scripts\test-playback.ps1
```

第一组运行数据行为检查，第二组运行播放和解码检查。测试结果放在 `artifacts` 下，每次运行创建新目录。

播放测试使用 `artifacts\media-fixtures` 中自建的 AVI、PNG 和 WAV 样例。样例缺失时，`test-playback.ps1` 会使用 `scripts\FixtureGenerator` 中的 .NET 工具自动生成，不需要 Python、Pillow 或用户媒体。

## 发布

```powershell
.\scripts\publish.ps1 -SelfContained
```

生成 `dist\JKmaster\JKmaster.exe` 及运行依赖。整个文件夹是一份可独立运行的发布版；首次发布需要 NuGet 下载对应运行环境。安装脚本为 `installer\JKmaster.iss`。

安装包使用 Inno Setup 生成，构建命令如下：

```powershell
.\scripts\build-installer.ps1 -CompilerPath '你的 Inno Setup 目录\ISCC.exe' -Version '1.1.0'
```

需要 Inno Setup 6.7 或更新版本。当前已验证应用的自包含发布；安装器编译以及安装、升级和卸载流程仍需在发布前完成验证。日常开发无需安装应用。

## 保留与备份

源码、解决方案、脚本和 `.git` 历史都属于开发资料。大型原生 DLL 不进入 Git；标准构建入口会按受版本控制的依赖清单自动获取并校验。
