# Bilibili Video Converter

Windows x64 中文桌面应用。把已下载的 B 站缓存、本地视频或音频导出为 MP4、MP3，或一次生成两份。所有媒体处理都在本机完成。

## 快速开始

1. 双击 **[Bilibili Video Converter.exe](dist/Bilibili%20Video%20Converter.exe)**。运行时和两项媒体工具已打包，第一次启动需解包到当前用户的临时目录。
2. 默认扫描 Windows「视频」库中的 `bilibili` 文件夹。更改位置可选「添加素材 → 更改 B 站缓存目录」。也可以拖入本地文件、单个 M4S 文件或文件夹。
3. 查看标题、画面尺寸、音频和时长。点击每行的铅笔可改名或切换轨道。选择一个独立 M4S 时，软件也会查找同目录中属于同组的其他轨道。
4. 选择「MP4」「MP3」或「同时导出」。默认同时导出，MP4 优先保留源音视频，MP3 使用 320 kbps 固定码率。
5. 点击「开始导出」。默认结果位于 Windows「视频」库下的 `Bilibili Video Converter` 文件夹。按「打开文件夹」查看，也可以点击路径更换保存位置。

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
- 扫描位置和导出偏好保存在 `%LOCALAPPDATA%\Bilibili Video Converter\settings.json`。只处理自己有权使用的媒体。

| 快捷键 | 操作 |
|---|---|
| Ctrl+O / Ctrl+I | 添加文件 / 添加文件夹 |
| F5 | 重新扫描缓存 |
| Ctrl+Enter | 开始导出 |
| F1 | 使用说明 |

## 源码与复测

使用 .NET 10 SDK、Windows x64、PowerShell 7 和支持 7z 的 Windows tar。交付的 `tools` 已包含校验过的引擎。若缺少引擎，构建脚本会从指定的 Gyan 发布版本恢复并检查 SHA-256。应用运行时不需要联网。

```powershell
.\scripts\Build.ps1
.\scripts\Build.ps1 -Test
.\scripts\Build.ps1 -FullTest
```

第一条生成 EXE。第二条还会执行基本回归。第三条覆盖完整码率、采样率、格式和大文件合成测试，建议至少留 2 GB 空间。合成样本保存在 `work\test-*`。测试默认不读取真实缓存。

要单独验证已完成的本地 B 站缓存，可在项目根目录运行以下命令。它会写入独立的测试输出，并进行逐轨哈希比对和完整解码。此测试针对可直接封装、同时具备音视频的样本。

```powershell
dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --cache "$env:USERPROFILE\Videos\bilibili" "$PWD\work\cache-test"
```

- `src/BilibiliVideoConverter` 为 WPF 桌面界面，`src/BilibiliVideoConverter.Core` 负责扫描、命名、调用媒体引擎和结果校验。
- [验证记录](TESTS.md)列出本机实测条件和范围。
- [FFmpeg 下载页](https://ffmpeg.org/download.html)列出的 [Gyan Windows 构建](https://www.gyan.dev/ffmpeg/builds/)提供 FFmpeg 与 FFprobe 9.1。随附[引擎许可](tools/LICENSE)、[构建清单](tools/README.txt)和[对应的 FFmpeg 源代码](https://github.com/FFmpeg/FFmpeg/commit/74e4393595)。音频参数可参考 [FFmpeg libmp3lame 文档](https://ffmpeg.org/ffmpeg-codecs.html#libmp3lame)和 [LAME 编码模式](https://timothygu.me/lame/usage.html)。
