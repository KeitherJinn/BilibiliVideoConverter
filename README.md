# BilibiliVideoConverter

**简体中文** · [English](README.en.md)

适用于 Windows x64 的中文桌面应用。可以把已下载的 B 站缓存、本地视频或音频导出为 MP4、MP3，或一次生成两份。软件自动识别标题和轨道，整个转换过程在本机完成。

从 [GitHub](https://github.com/KeitherJinn/BilibiliVideoConverter) 克隆源码后，请先看[从源码构建](#从源码构建)。如果在 Visual Studio 中按 F5 提示类库无法启动，直接看[调试 Core](#在-visual-studio-中调试-core)。

## 快速开始

1. 双击 `dist\BilibiliVideoConverter.exe`。发布版已包含 .NET 运行时、FFmpeg 和 FFprobe，首次启动时会解包到当前用户的临时目录。
2. 默认扫描 Windows「视频」库中的 `bilibili` 文件夹。更改位置可选「添加素材 → 更改 B 站缓存目录」。也可以拖入本地文件、单个 M4S 文件或文件夹。
3. 查看标题、画面尺寸、音频和时长。点击每行的铅笔可改名或切换轨道。选择一个独立 M4S 时，软件也会查找同目录中属于同组的其他轨道。
4. 选择「MP4」「MP3」或「同时导出」。默认同时导出，MP4 优先保留源音视频，MP3 使用 320 kbps 固定码率。
5. 确认保存位置后点击「开始导出」。默认结果位于 Windows「视频」库下的 `BilibiliVideoConverter` 文件夹。点击「打开文件夹」查看结果，也可以点击路径更换保存位置。

| 需求 | 建议设置 |
|---|---|
| 尽可能保留画质和音质 | MP4 视频和音频都选保留。兼容轨道直接复制，不重新编码。 |
| 兼容只支持常见编码的播放器 | MP4 视频选 H.264，质量 CRF 18。音频可选 AAC。 |
| 输出小一些的视频 | 设置 H.264 目标码率，或调高 CRF。分辨率不变，画质可能下降。 |
| 需要最高标准固定码率的 MP3 | 选固定码率 CBR，320 kbps。 |
| 优先考虑音质，允许文件大小浮动 | MP3 选 VBR，V0 为最高等级。 |
| 指定非标准整数码率 | MP3 选 ABR 并输入 8–320 kbps。它是目标平均值，实际结果随内容变化。 |

### 码率和质量

- MP4 默认直接封装 H.264、HEVC、AV1、VP9 等兼容视频和 AAC、FLAC、ALAC、Opus 等兼容音轨。保留模式不会限制输入码率。播放器是否能解码取决于系统和播放器自身。
- 遇到不兼容的轨道，软件提示后采用 H.264 或 AAC。重编码视频支持 CRF 0–51 和自定义目标码率 1–2,000,000 kbps。目标码率受素材复杂度、分辨率与编码器限制，不能保证与文件报告的均值精确相等。
- AAC 目标码率输入为 1–4608 kbps，实际允许上限随音轨而变。以 48 kHz 双声道为例，最高目标为 576 kbps。超出当前音轨可用范围时，软件显示提示。
- MP3 固定码率有 8、16、24、32、40、48、56、64、80、96、112、128、144、160、192、224、256、320 kbps 共 18 档。VBR 有 V0–V9 共 10 档。ABR 支持 8–320 的所有整数。
- 为了符合 MP3 编码要求，部分档位会匹配不同的采样率。例如，48 kHz 输入选择 144 kbps 固定档时会转到 24 kHz。超过双声道的源音频导出 MP3 时会混为双声道。MP3 会保留解说和其他声音，不分离背景音乐。重新编码不能恢复源素材中已丢失的细节。

### 命名、批量和安全

- 名称优先取自缓存信息文件，包括 `videoInfo.json`、`.videoInfo`、`entry.json`。如果提供分 P 标题，会附上不同的分 P 名称。没有可用信息时使用媒体内嵌标题，最后使用原文件名或目录名。
- 标题也写入 MP4 标题和 MP3 的 ID3 标签。Windows 禁用的文件名字符会替换为相近的全角符号。文件名过长时安全截短。已有同名文件时自动追加 ` (2)`、` (3)`，双格式使用同一编号。
- 支持批量选择，逐个处理。输入和输出分别打开，不改写缓存。已识别的 ASCII 零前缀仅在读取有效 MP4 结构时跳过。未知、损坏、仍在下载或经过加密的缓存可能无法处理。软件不登录账号、不下载在线视频、不解密。
- 每项结果先写入所选目录下的临时文件夹，检查轨道、编码、时长和 MP3 固定码率后再改为最终名称。取消会清理当前任务的临时输出，并保留前面已经完成的结果。磁盘空间不足时请释放空间或改用其他目录。
- 每个视频任务选取一条视频轨和一条可用音频轨。导出不包含弹幕、字幕、附件或多个备用音轨。只有音频时可选 MP3，只有画面时可导出无声 MP4。
- 设置保存在 `%LOCALAPPDATA%\BilibiliVideoConverter\settings.json`。第一次启动新版时会沿用旧版偏好。旧的默认输出路径改用新名称，自选目录保持不变，已导出的文件留在原处。
- 请只处理自己有权使用的媒体。

| 快捷键 | 操作 |
|---|---|
| Ctrl+O / Ctrl+I | 添加文件 / 添加文件夹 |
| F5 | 重新扫描缓存 |
| Ctrl+Enter | 开始导出 |
| F1 | 使用说明 |

## 从源码构建

开发环境使用 Windows x64、PowerShell 7 和支持 7z 的 Windows `tar.exe`。项目面向 .NET 10，可以用 .NET 10 SDK，也可以用兼容的更新 SDK。若使用 .NET 11 SDK，需同时具备 .NET 10 的目标包和桌面运行时，以便直接启动 Debug 版本。Git 忽略 `tools` 和 `dist`，克隆后需要先准备媒体工具。

```powershell
git clone https://github.com/KeitherJinn/BilibiliVideoConverter.git
Set-Location -LiteralPath .\BilibiliVideoConverter
pwsh -File .\scripts\Build.ps1 -ToolsOnly
```

已有仓库时只需在根目录执行最后一行。`-ToolsOnly` 会下载缺失的文件并校验 SHA-256，已有工具通过校验时无需再次下载。此时可以直接打开解决方案调试。

若电脑上无法运行 PowerShell 脚本，可以手动解压 [FFmpeg 9.1 essentials](https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.7z)，将压缩包中 `bin` 下的 `ffmpeg.exe`、`ffprobe.exe` 和顶层的 `LICENSE`、`README.txt` **平放**在仓库根目录的 `tools` 文件夹。文件校验值见 [Build.ps1](scripts/Build.ps1)。

需要独立的单文件程序时，在仓库根目录执行 `pwsh -File .\scripts\Build.ps1`。成功后生成 `dist\BilibiliVideoConverter.exe`。

## 在 Visual Studio 中调试 Core

**启动 `BilibiliVideoConverter`，在 `BilibiliVideoConverter.Core` 里设断点。** Core 是类库，生成的 DLL 没有程序入口。桌面项目和控制台测试项目都直接引用它，调试器会跟随调用进入 Core。详见 [Microsoft 的 DLL 调试说明](https://learn.microsoft.com/zh-cn/visualstudio/debugger/debugging-dll-projects?view=visualstudio)。

| 项目 | 作用 | 能否作为启动项目 |
| --- | --- | --- |
| `BilibiliVideoConverter` | WPF 桌面界面，通过真实操作调试 | 可以，推荐 |
| `BilibiliVideoConverter.Core` | 缓存扫描、命名、媒体探测和转换 | 类库，通过另外两个项目调用 |
| `BilibiliVideoConverter.Tests` | 使用合成样本的控制台测试程序 | 可以，无需打开桌面界面 |

### 跟着界面调试一次导出

1. 使用 **Visual Studio 2026（18.x）** 打开根目录的 [BilibiliVideoConverter.slnx](BilibiliVideoConverter.slnx)。在 Visual Studio Installer 中确认已安装「.NET 桌面开发」工作负载和[与 IDE 匹配的 SDK](https://learn.microsoft.com/zh-cn/dotnet/core/porting/versioning-sdk-msbuild-vs)。Visual Studio 2022 不支持以 .NET 10 为目标框架。
2. 在「解决方案资源管理器」展开 `src`，右键 **BilibiliVideoConverter → 设为启动项目**。工具栏选择 **Debug**。如果显示共享启动配置，也可以直接选 `Desktop (WPF)`。
3. 打开 Core 下的 [Scanner.cs](src/BilibiliVideoConverter.Core/Scanner.cs#L68)，按 **Ctrl+G**，输入 `68` 并回车，在 `ScanAsync` 的 `var issues = new List<ScanIssue>();` 行按 **F9** 设置断点。再打开 [Exporter.cs](src/BilibiliVideoConverter.Core/Exporter.cs#L44)，用同样的方法在第 44 行 `options.Validate();` 设置导出断点。
4. 在 **Visual Studio** 按 **F5**。如果缓存目录存在，程序启动时就会停在扫描断点。否则在应用里按 **Ctrl+O** 添加一段带声音的视频。查看「局部变量」里的 `inputs`，按 **F5** 继续。
5. 在应用中勾选视频，点击「开始导出」。停在第二个断点时，可在「监视」中查看 `selection.Name`、`options.Kind` 和 `options.Directory`。按 **F11** 进入参数校验，**F10** 逐过程执行，**F5** 继续，**Shift+F5** 停止调试。

注意按键焦点。在应用窗口按 F5 是重新扫描缓存。在 Visual Studio 中按 F5 才是启动或继续调试。Ctrl+F5 会跳过调试器。

| 想检查什么 | 可设置断点的位置 | 建议观察的值 |
| --- | --- | --- |
| 标题与分 P | [Scanner.cs](src/BilibiliVideoConverter.Core/Scanner.cs) 的 `ReadCacheInfo`，返回 `new Info(...)` 前 | `folder`、`title`、`part` |
| M4S 文件头 | [Engine.cs](src/BilibiliVideoConverter.Core/Engine.cs) 的 `ProbeAsync`，执行 `MediaFile.Open(path)` 后 | `file.Prefix`、`file.Input` |
| FFmpeg / FFprobe 参数 | [Engine.cs 第 81 行](src/BilibiliVideoConverter.Core/Engine.cs#L81) 的 `RunAsync`，执行 `Process.Start(start)` 前 | `start.FileName`、`start.ArgumentList` |
| 最终命名与重名编号 | [Exporter.cs](src/BilibiliVideoConverter.Core/Exporter.cs) 的 `Commit`，文件移动前 | `stem`、`movie`、`audio` |

### 只调试转换逻辑

把 **BilibiliVideoConverter.Tests** 设为启动项目，或选择 `Core (Console Tests)` 共享启动配置。保留上面的断点，不加启动参数，按 **F5**。控制台会在 `work\test-*` 中生成短样本，调用 Core 并运行基础回归。无需真实缓存，也无需在「测试资源管理器」中查找用例。完成后可把启动项目切回桌面程序。

### 断点空心或无法启动

- **提示类库无法启动**　确认启动项目是桌面程序或控制台测试。若看不到共享配置，直接右键项目设为启动项目即可。
- **项目无法加载或提示 NETSDK1045**　执行 `dotnet --list-sdks`，确认存在兼容的 10.x 或更高版本 SDK。检查是否误用 Visual Studio 2022 打开了解决方案。
- **启动时提示缺少运行时**　执行 `dotnet --list-runtimes`，检查 `Microsoft.NETCore.App 10.x` 和 `Microsoft.WindowsDesktop.App 10.x`。只有 11.x 运行时时，请在 Visual Studio Installer 补装 .NET 10 桌面运行时。
- **提示找不到 FFmpeg**　在仓库根目录执行 `pwsh -File .\scripts\Build.ps1 -ToolsOnly`，再选择「生成 → 重新生成解决方案」。
- **没有命中断点**　从改名后的解决方案启动 Debug，避免打开「最近使用」中的旧路径或直接运行 `dist` 里的发布程序。调试时打开「调试 → 窗口 → 模块」，检查 `BilibiliVideoConverter.Core.dll` 是否来自当前项目的 `bin\Debug` 目录，且已加载对应的 `.pdb` 符号。若扫描已结束，在应用里点「扫描缓存」重新触发。

## 测试与验证

在仓库根目录按需运行以下命令。

```powershell
pwsh -File .\scripts\Build.ps1 -Test
pwsh -File .\scripts\Build.ps1 -FullTest
```

第一条执行基础回归，第二条覆盖完整码率、采样率、格式和大文件合成测试。两者都会在测试通过后打包 EXE。完整测试建议至少留 2 GB 空间。合成样本保存在 `work\test-*`。测试默认不读取真实缓存。

要单独验证已完成的本地 B 站缓存，可在项目根目录运行以下命令。它会写入独立的测试输出，并进行逐轨哈希比对和完整解码。此测试针对可直接封装、同时具备音视频的样本。

```powershell
dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --cache "$env:USERPROFILE\Videos\bilibili" "$PWD\work\cache-test"
```

- `src/BilibiliVideoConverter` 为 WPF 桌面界面，`src/BilibiliVideoConverter.Core` 负责扫描、命名、调用媒体引擎和结果校验。
- [验证记录](TESTS.md)列出本机实测条件和范围。
- [FFmpeg 下载页](https://ffmpeg.org/download.html)列出的 [Gyan Windows 构建](https://www.gyan.dev/ffmpeg/builds/)提供 FFmpeg 与 FFprobe 9.1。恢复工具后，可在 `tools\LICENSE` 和 `tools\README.txt` 查看引擎许可与构建清单。另见[对应的 FFmpeg 源代码](https://github.com/FFmpeg/FFmpeg/commit/74e4393595)、[FFmpeg libmp3lame 文档](https://ffmpeg.org/ffmpeg-codecs.html#libmp3lame)和 [LAME 编码模式](https://timothygu.me/lame/usage.html)。
