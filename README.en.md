# BilibiliVideoConverter

[简体中文](README.md) · **English**

Export downloaded Bilibili cache files and local media to MP4, MP3, or both in one pass. This Windows x64 desktop app has a Chinese interface. It processes media locally and needs no account or network connection at runtime.

If you cloned the [GitHub repository](https://github.com/KeitherJinn/BilibiliVideoConverter), start with [Build from source](#build-from-source). Git excludes the generated `dist` and `tools` directories.

## Quick start

1. Run `dist\BilibiliVideoConverter.exe`. The published executable includes the .NET runtime, FFmpeg, and FFprobe. The first launch extracts the bundled files to your temporary directory.
2. The app scans `Videos\bilibili` by default. Choose **添加素材 → 更改 B 站缓存目录…** to change the cache folder. You can also drag in files or folders. Drop either M4S track to include matching tracks from its folder.
3. Review the title, duration, and tracks. Click the pencil to rename an item or switch tracks.
4. Select **MP4**, **MP3**, or **同时导出** (both). By default, the app produces both formats, copies compatible streams into MP4, and encodes MP3 at 320 kbps CBR.
5. Check **保存位置** (output folder), then click **开始导出** (start). Click **打开文件夹** to see the results. The default folder is `BilibiliVideoConverter` under your Windows Videos folder.

| In-app shortcut | Action |
| --- | --- |
| Ctrl+O / Ctrl+I | Add files / add a folder |
| F5 | Rescan the cache |
| Ctrl+Enter | Start export |
| F1 | Open help |

### Quality and compatibility

| Goal | Settings |
| --- | --- |
| Preserve the original streams | Keep both MP4 tracks in their original format. Compatible streams are copied without re-encoding or an input bitrate cap. |
| Play on more devices | Choose H.264 at CRF 18 and AAC audio. |
| Reduce video size | Increase CRF or lower the target video bitrate. The resolution stays the same, but quality may decrease. |
| Use a fixed MP3 bitrate | Choose CBR. The highest standard setting is 320 kbps. |
| Favor quality over predictable size | Choose VBR. V0 offers the highest quality and V9 favors smaller files. |
| Set an average MP3 bitrate | Choose ABR and enter any whole number from 8 to 320 kbps. The actual average varies with the audio. |

**MP4.** Supported streams include H.264, HEVC, AV1, VP9, AAC, FLAC, ALAC, and Opus. Your player must support the selected codecs. The app flags incompatible tracks and converts them to H.264 or AAC. H.264 accepts CRF 0–51 or a target of 1–2,000,000 kbps. AAC accepts 1–4,608 kbps, subject to a limit based on sample rate and channel count. For 48 kHz stereo, the limit is 576 kbps.

**MP3.** The 18 CBR settings are 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 192, 224, 256, and 320 kbps. Some settings require resampling. For example, 144 kbps CBR converts a 48 kHz input to 24 kHz. Multichannel audio is mixed down to stereo. MP3 is lossy and includes speech as well as music. A higher bitrate cannot recover detail already lost in the source.

### Files and settings

- The app reads titles and part names from cache metadata such as `videoInfo.json`, `.videoInfo`, and `entry.json`. It falls back to the embedded title, then the filename or folder name.
- The title is written to MP4 metadata and MP3 ID3 tags. Filenames are shortened when necessary, and invalid Windows characters are replaced. Existing files are preserved. When a name is taken, both outputs use the same suffix, such as ` (2)`.
- Batch jobs run one at a time. The app checks temporary outputs before assigning their final names. Cancelling removes the current job's temporary files and preserves completed exports.
- Each video export uses one video track and one audio track when available. You can export audio alone as MP3 or silent video as MP4. Subtitles, scrolling comments, attachments, and alternate audio tracks are omitted.
- Preferences are stored in `%LOCALAPPDATA%\BilibiliVideoConverter\settings.json`. On first launch, the app reads older settings if present. The old default folder name changes to `BilibiliVideoConverter` for new exports. Custom locations and existing files stay in place.
- Use only media you have permission to process. The app leaves source files intact. It does not download online videos or decrypt protected media. Incomplete or damaged caches may fail to export.

## Build from source

Use Windows x64, PowerShell 7, and Windows `tar.exe` with 7z support. The projects target .NET 10. Use the .NET 10 SDK or a compatible newer SDK. With the .NET 11 SDK, also install the .NET 10 targeting packs and .NET 10 Desktop Runtime for Debug builds. Run the following commands in PowerShell.

```powershell
git clone https://github.com/KeitherJinn/BilibiliVideoConverter.git
Set-Location -LiteralPath .\BilibiliVideoConverter
pwsh -File .\scripts\Build.ps1 -ToolsOnly
```

If you already have a checkout, run only the last command from its root. It restores missing media tools and verifies the SHA-256 checksums. The first download requires network access. You can now [debug Core](#debug-core-in-visual-studio) or publish a standalone executable.

If you cannot run PowerShell scripts, extract [FFmpeg 9.1 essentials](https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.7z) manually. Place `ffmpeg.exe` and `ffprobe.exe` from the archive's `bin` folder alongside the top-level `LICENSE` and `README.txt` directly in `tools`. Check the hashes against [Build.ps1](scripts/Build.ps1).

```powershell
pwsh -File .\scripts\Build.ps1
```

The script checks the tools, builds the solution, and publishes `dist\BilibiliVideoConverter.exe`.

## Debug Core in Visual Studio

`BilibiliVideoConverter.Core` is a class library. It produces a DLL with no application entry point. Start either the WPF app or the console tests under the debugger to run Core code. Both projects reference the library directly. See Microsoft's [DLL debugging guide](https://learn.microsoft.com/en-us/visualstudio/debugger/debugging-dll-projects?view=visualstudio).

### Run through the desktop app

1. Use **Visual Studio 2026 (18.x)** with the **.NET desktop development** workload and a [compatible SDK](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs). Visual Studio 2022 does not support targeting .NET 10. Open [BilibiliVideoConverter.slnx](BilibiliVideoConverter.slnx) from the repository root.
2. In **Solution Explorer**, expand **src**, right-click **BilibiliVideoConverter**, and choose **Set as Startup Project**. Select **Debug** in the toolbar. If shared launch profiles are visible, you can also select `Desktop (WPF)`.
3. Under **BilibiliVideoConverter.Core**, open [Scanner.cs](src/BilibiliVideoConverter.Core/Scanner.cs#L68). Press **Ctrl+G**, type `68`, and press **Enter** to go to `var issues = new List<ScanIssue>();` in `ScanAsync`. Press **F9** to set a breakpoint. In [Exporter.cs](src/BilibiliVideoConverter.Core/Exporter.cs#L44), set a second breakpoint on line 44, at `options.Validate();` in `ExportAsync`.
4. Press **F5 in Visual Studio**. If the configured cache exists, the scanner breakpoint should fire at startup. Otherwise, add a local video with **Ctrl+O**. Inspect `inputs` in **Locals**. Press **F10** to step over a line, **F11** to step into a call, or **F5** to continue.
5. Select a video with audio in the app and click **开始导出**. At the export breakpoint, inspect `selection.Name`, `options.Kind`, and `options.Directory`. Press **F11** on `options.Validate();` to inspect validation, then **F5** to resume.

**F5 depends on focus.** In Visual Studio it starts or resumes debugging. In the running app it rescans the cache. **Ctrl+F5** in Visual Studio launches without the debugger. Use **Shift+F5** to stop debugging.

| What to check | Breakpoint | Values to inspect |
| --- | --- | --- |
| Cached title and episode | [Scanner.cs](src/BilibiliVideoConverter.Core/Scanner.cs) · `ReadCacheInfo` before returning the title | `folder`, `title`, `part` |
| M4S header | [Engine.cs](src/BilibiliVideoConverter.Core/Engine.cs) · `ProbeAsync` after calling `MediaFile.Open(path)` | `file.Prefix`, `file.Input` |
| Media tool arguments | [Engine.cs, line 81](src/BilibiliVideoConverter.Core/Engine.cs#L81) · `RunAsync` before `Process.Start(start)` | `start.FileName`, `start.ArgumentList` |
| Filename collisions | [Exporter.cs](src/BilibiliVideoConverter.Core/Exporter.cs) · `Commit` before moving the files | `stem`, `movie`, `audio` |

### Run without the desktop UI

Set **BilibiliVideoConverter.Tests** as the startup project or choose the `Core (Console Tests)` shared profile. Press **F5** with no arguments. This console program creates synthetic media under `work\test-*` and runs the basic regression suite. The same Core breakpoints work without a Bilibili cache or Test Explorer. Set the WPF project as the startup project again when you want the UI.

### If a breakpoint stays hollow

- Confirm that the selected startup project is the app or console tests. After a rename, open the solution from its current path and reselect the startup project.
- For NETSDK1045, check that `dotnet --list-sdks` includes .NET 10 or a compatible newer SDK and that you opened Visual Studio 2026.
- If the app fails to start, check `dotnet --list-runtimes` for both `Microsoft.NETCore.App 10.x` and `Microsoft.WindowsDesktop.App 10.x`. Use Visual Studio Installer to add the .NET 10 Desktop Runtime if needed.
- Choose **Build → Rebuild Solution** in **Debug**. Launch with **F5**. The published executable in `dist` omits debug symbols.
- While debugging, open **Debug → Windows → Modules**. Find `BilibiliVideoConverter.Core.dll`, check that its path points to the current Debug build, and verify that the matching `.pdb` symbols are loaded.
- If FFmpeg or FFprobe is missing, rerun `pwsh -File .\scripts\Build.ps1 -ToolsOnly` from the repository root and rebuild.

## Tests

Run one of these commands from the repository root.

```powershell
pwsh -File .\scripts\Build.ps1 -Test
pwsh -File .\scripts\Build.ps1 -FullTest
```

The first command runs the basic suite. The second covers bitrate and sample-rate combinations, multiple formats, and a large synthetic file. Allow at least 2 GB of free space for the full suite. See the [test report in Chinese](TESTS.md).

To check real cache entries, choose a folder containing completed audio and video pairs suitable for direct MP4 stream copying. The following command compares stream hashes, fully decodes both outputs, and writes results to a separate test folder.

```powershell
dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --cache "$env:USERPROFILE\Videos\bilibili" "$PWD\work\cache-test"
```

## Media tools

The build uses FFmpeg and FFprobe 9.1 from [Gyan's Windows builds](https://www.gyan.dev/ffmpeg/builds/), listed on the [FFmpeg download page](https://ffmpeg.org/download.html). After restoring the tools, see `tools\LICENSE` and `tools\README.txt` for the license and build details. See also the [corresponding FFmpeg source](https://github.com/FFmpeg/FFmpeg/commit/74e4393595), [libmp3lame options](https://ffmpeg.org/ffmpeg-codecs.html#libmp3lame), and [LAME encoding modes](https://timothygu.me/lame/usage.html).
