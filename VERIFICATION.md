# JKmaster 工程验证记录

当前工程使用 `JKmaster.sln`，主程序、核心库、检查项目、命名空间、图标资源和安装脚本均使用 JKmaster 命名。

## 验证入口

```powershell
.\scripts\build.ps1
.\scripts\test-core.ps1
.\scripts\test-playback.ps1
.\scripts\publish.ps1 -SelfContained
```

`test-core.ps1` 检查媒体资料、项目数据、标签、播放进度、备份与冲突保护。`test-playback.ps1` 检查视频、图片和音频加载，跳转、旋转、音量、缩放、错误回调和封面解码。

检查使用 `artifacts\media-fixtures` 中的自建样例，不读写用户媒体。样例缺失时由 .NET 工具自动生成。每次运行的结果保存到 `artifacts` 下的独立目录。

## 发布边界

自包含发布输出为 `dist\JKmaster\JKmaster.exe`。播放需要 `native\libmpv-2.dll`，uosc 的剪贴板、打开链接和更新功能需要 `player-config\scripts\uosc\bin\ziggy-windows.exe`。标准构建会自动下载并校验缺失的两个依赖。

安装器使用 `installer\JKmaster.iss`，需要 Inno Setup 6.7 或更新版本。
