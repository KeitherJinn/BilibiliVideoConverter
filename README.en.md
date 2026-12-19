# BilibiliVideoConverter

[简体中文](README.md) · **English**

**[Download v1.1.0 · Windows x64 standalone EXE](https://github.com/KeitherJinn/BilibiliVideoConverter/releases/download/v1.1.0/BilibiliVideoConverter.exe)** · [Release notes and SHA-256](https://github.com/KeitherJinn/BilibiliVideoConverter/releases/tag/v1.1.0)

**Windows x64 desktop app · 1.1**   Export downloaded Bilibili cache files or local media to MP4, MKV, original audio, M4A, FLAC, WAV, ALAC, or MP3. You can export a video and a separate audio file together. The app supports [strict lossless mode](#strict-lossless), [per-track SHA-256 checks](#read-a-verification-report), Simplified Chinese and English. It processes media locally and needs no account or network connection at runtime.

If you cloned the [GitHub repository](https://github.com/KeitherJinn/BilibiliVideoConverter), start with [Build from source](#build-from-source). Git excludes the generated `dist` and `tools` directories.

## Quick start

1. Run the downloaded `BilibiliVideoConverter.exe`. If you built the app yourself, find it in `dist`. The published executable includes the .NET runtime, FFmpeg, and FFprobe. The first launch extracts the bundled files to your temporary directory. To switch to English, choose **English** from the **简体中文** menu in the top bar.
2. Above the queue on the left, click the path or **Change** under **Bilibili source**. Use the Windows folder picker to select any folder containing downloaded videos or M4S files. The default is `bilibili` under your Windows Videos folder.
3. Review the title, duration, and tracks. Click the pencil to rename an item or switch tracks. You can also drag in files or folders. Drop either M4S track to include matching tracks from its folder.
4. Select **Video**, **Audio**, or **Both**, then choose the formats. The initial settings are MP4 and MP3 at 320 kbps CBR, verification on and strict mode off. Choose **Original audio** to preserve the source soundtrack.
5. Under **Save to** on the right, click the path or folder icon to choose an output folder. The default is `BilibiliVideoConverter` under your Windows Videos folder. Click **Export**, then **Open folder** to see the files or **Report** on an item to review its checks.

### Source and output folders

The app remembers the two locations independently. Changing the source affects only the converter's scan. Your Bilibili client's download settings stay the same.

- **Automatic scan.** The app scans the source folder and its subfolders at startup. After downloading another video, press **F5** in the app to rescan.
- **Switching folders.** You can also change the source from **Add media**. The queue updates to reflect the new source and keeps other items you added manually.
- **One-time additions.** To convert a few extra files, use **Add media** or drag them into the queue. You can leave the source folder unchanged.

### Theme and language

The two menus in the top bar let you choose **Blossom pink** or **Sky blue** and **简体中文** or **English**. The defaults are Blossom pink and Simplified Chinese. Changes take effect immediately and persist across launches. Switching languages leaves media titles unchanged. Both menus are temporarily disabled during scans and exports.

### In-app shortcuts

| Shortcut | Action |
| --- | --- |
| Ctrl+O / Ctrl+I | Add files / add a folder |
| F5 | Rescan the source folder and its subfolders |
| Ctrl+Enter | Start export |
| F1 | Open help |

## Strict lossless

**For a video and a separate copy of its soundtrack, choose Both, MP4, and Original audio. Turn on Strict lossless.** An H.264 video with AAC audio produces a matching `.mp4` and `.m4a` pair. Choose **Audio** and **Original audio** if you only need the soundtrack.

- Strict mode permits stream copying only. It hides encoder controls and requires **Verify SHA-256**. Enabling it switches an MP3 selection to Original audio. You can still pick a specific format if it matches the source codec.
- If any selected item requires encoding, the entire batch waits for you to change the format, pick different tracks with the pencil, or deselect that item. Try MKV for a track incompatible with MP4. H.264 CRF 0 and converting AAC to FLAC both involve encoding.
- Before saving an item, the app compares the SHA-256 of each copied output stream with its selected source. If muxing fails, a digest is missing, or the hashes differ, the app discards that item's temporary outputs. Strict mode also stops the remaining queue. Earlier exports stay in place. Changes in packet framing between containers can trigger a mismatch.
- Lossless here means preserving the encoded data in the downloaded tracks. It cannot recover quality lost before download. The comparison excludes filenames, cover art, container headers, timestamps, and file metadata.

### Choose a format

| Goal | Setting and behavior |
| --- | --- |
| Everyday playback | MP4 prefers stream copy. In normal mode, the app flags incompatible tracks and converts them to H.264 or AAC. Expand **MP4 settings** to adjust encoding. |
| More codec combinations | MKV copies tracks without re-encoding. It supports common MP4 codecs plus FFV1, PCM, VP8, Vorbis, DTS, and others. It stops if muxing fails. |
| Extract the soundtrack | **Original audio** copies the selected track. AAC and ALAC use `.m4a`, FLAC uses `.flac`, and MP3 uses `.mp3`. Opus, Vorbis, AC-3 and E-AC-3 use `.opus`, `.ogg`, `.ac3` and `.eac3` respectively. Compatible PCM uses `.wav`. Other supported Matroska audio tracks may use `.mka`. |
| Require M4A | **M4A · Copy** accepts AAC or ALAC only. AAC in an M4A container is still lossy. |
| Lossless audio compression | **FLAC** writes `.flac`. **ALAC** writes `.m4a`. Matching streams are copied. For other inputs, turn off strict mode. The encoder takes 16- or 24-bit integer samples. Decoded floating-point AAC is converted to 24-bit integers, which can change sample values. |
| Uncompressed audio | WAV copies compatible PCM. In normal mode it can also convert other sources to PCM at a suitable precision, typically 32-bit float for AAC. Large files switch to RF64 automatically. |
| MP3 playback | In normal mode choose CBR 320 kbps or VBR V0. In strict mode MP3 requires an existing MP3 track and bypasses bitrate settings. |

The app checks sample rate, channel count, and known surround layouts for stream copies and conversions to FLAC, ALAC or WAV. FLAC and ALAC encoding accepts up to 8 channels and a 24-bit source depth. The app blocks ALAC conversion if it would move 5.1 side speakers to the rear. Try Original audio or WAV when a limit applies. Compatibility also depends on the container and player.

### Read a verification report

**Verify SHA-256** is on by default. In normal mode, you can turn it off to save time. Basic checks still cover codecs, track count, duration and other properties. Select **Report** on a completed item to see the reference and output digests. You can select the hashes or use **Copy report**.

| Report | What was checked |
| --- | --- |
| Stream copy · Matched | The selected source and output have identical encoded stream data. A standalone audio file is checked separately from the soundtrack in the video. |
| Converted · Matched | For FLAC, ALAC and WAV conversions the source and result are decoded to the same target PCM precision, such as `pcm_s24le`, and those hashes are compared. |
| Encoded · Decoded | Newly encoded MP3, H.264 and AAC streams are decoded in full. The output stream hash is recorded for future checks. This does not establish source equality. |
| Unchecked | No hashes were generated. Select **Check files** to run verification. The original files must still be available for stream or PCM comparisons. |

**Verify again** reads the saved files and compares them with the hashes recorded in the current session. Existing references work even if the source cache is gone. A failed recheck leaves files untouched. Reports live in the current queue. Copy a report before exporting the item again, rescanning, removing it, or closing the app. Reports contain local paths, so review them before sharing.

### Quality and compatibility

| Goal | Settings |
| --- | --- |
| Play on more devices | In normal mode choose H.264 at CRF 18 and AAC audio. |
| Reduce video size | Increase CRF or lower the target video bitrate. The resolution stays the same, but quality may decrease. |
| Use a fixed MP3 bitrate | Choose CBR. The highest standard setting is 320 kbps. |
| Favor quality over predictable size | Choose VBR. V0 offers the highest quality and V9 favors smaller files. |
| Set an average MP3 bitrate | Choose ABR and enter any whole number from 8 to 320 kbps. The actual average varies with the audio. |

**MP4.** Supported streams include H.264, HEVC, AV1, VP9, AAC, FLAC, ALAC, and Opus. Your player must support the selected codecs. Stream copy imposes no input bitrate limit. In normal mode the app flags incompatible tracks and converts them to H.264 or AAC. H.264 accepts CRF 0–51 or a target of 1–2,000,000 kbps. AAC accepts 1–4,608 kbps, subject to a limit based on sample rate and channel count. For 48 kHz stereo, the limit is 576 kbps.

**MP3.** The 18 CBR settings are 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 192, 224, 256, and 320 kbps. Some settings require resampling. For example, 144 kbps CBR converts a 48 kHz input to 24 kHz. Multichannel audio is mixed down to stereo. MP3 is lossy and includes speech as well as music. A higher bitrate cannot recover detail already lost in the source.

### Files and settings

- The app reads titles and part names from cache metadata such as `videoInfo.json`, `.videoInfo`, and `entry.json`. It falls back to the embedded title, then the filename or folder name.
- The app writes the title where supported, including MP4 metadata and MP3 ID3 tags. Filenames are shortened when necessary, and invalid Windows characters are replaced. Existing files are preserved. When a name is taken, both outputs use the same suffix, such as ` (2)`.
- Batch jobs run one at a time. The app checks temporary outputs before assigning their final names. Cancelling removes the current job's temporary files and preserves completed exports.
- Each video export uses one video track and one audio track when available. Choose **Audio** for an audio-only source or **Video** to export a silent MP4 or MKV. Subtitles, scrolling comments, attachments, and alternate audio tracks are omitted.
- Preferences are stored in `%LOCALAPPDATA%\BilibiliVideoConverter\settings.json`. On first launch, the app reads older settings if present. The old default folder name changes to `BilibiliVideoConverter` for new exports. Custom locations and existing files stay in place.
- Use only media you have permission to process. The app leaves source files intact. It does not download online videos or decrypt protected media. Incomplete or damaged caches may fail to export.

## Build from source

The app uses C# 14, .NET 10, WPF and XAML. The core library calls FFprobe for media analysis and FFmpeg for muxing, encoding, and hashing. PowerShell handles building and publishing.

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
3. Under **BilibiliVideoConverter.Core**, open [Scanner.cs](src/BilibiliVideoConverter.Core/Scanner.cs#L68). Press **Ctrl+G**, type `68`, and press **Enter** to go to `var issues = new List<ScanIssue>();` in `ScanAsync`. Press **F9** to set a breakpoint. In [Exporter.cs](src/BilibiliVideoConverter.Core/Exporter.cs#L20), set a second breakpoint on line 20, at `options.Validate();` in `ExportAsync`.
4. Press **F5 in Visual Studio**. If the configured source folder exists, the scanner breakpoint should fire at startup. Otherwise, add a local video with **Ctrl+O**. Inspect `inputs` in **Locals**. Press **F10** to step over a line, **F11** to step into a call, or **F5** to continue.
5. Select a video with audio in the app and click **Export**. At the export breakpoint, inspect `selection.Name`, `options.Kind`, and `options.Directory`. Press **F11** on `options.Validate();` to inspect validation, then **F5** to resume.

**F5 depends on focus.** In Visual Studio it starts or resumes debugging. In the running app it rescans the source folder. **Ctrl+F5** in Visual Studio launches without the debugger. Use **Shift+F5** to stop debugging.

| What to check | Breakpoint | Values to inspect |
| --- | --- | --- |
| Cached title and episode | [Scanner.cs](src/BilibiliVideoConverter.Core/Scanner.cs) · `ReadCacheInfo` before returning the title | `folder`, `title`, `part` |
| M4S header | [Engine.cs](src/BilibiliVideoConverter.Core/Engine.cs) · `ProbeAsync` after calling `MediaFile.Open(path)` | `file.Prefix`, `file.Input` |
| Media tool arguments | [Engine.cs](src/BilibiliVideoConverter.Core/Engine.cs) · `RunAsync` before `Process.Start(start)` | `start.FileName`, `start.ArgumentList` |
| Filename collisions | [Exporter.cs](src/BilibiliVideoConverter.Core/Exporter.cs) · `Commit` before moving the files | `stem`, `final`, `moved` |
| Strict preflight | [ExportPlan.cs](src/BilibiliVideoConverter.Core/ExportPlan.cs) · `Create` | `options.StrictLossless`, `videoCopy`, `audioCopy` |
| Track checks | [Verification.cs](src/BilibiliVideoConverter.Core/Verification.cs) · `CheckAsync` | `plan.Method`, `reference`, `digest` |

### Run without the desktop UI

Set **BilibiliVideoConverter.Tests** as the startup project or choose the `Core (Console Tests)` shared profile. Press **F5** with no arguments. This console program creates synthetic media under `work\test-*` and runs the basic regression suite. The same Core breakpoints work without a Bilibili cache or Test Explorer. Set the WPF project as the startup project again when you want the UI.

### If a breakpoint stays hollow

- Confirm that the selected startup project is the app or console tests. After a rename, open the solution from its current path and reselect the startup project.
- For NETSDK1045, check that `dotnet --list-sdks` includes .NET 10 or a compatible newer SDK and that you opened Visual Studio 2026.
- If the app fails to start, check `dotnet --list-runtimes` for both `Microsoft.NETCore.App 10.x` and `Microsoft.WindowsDesktop.App 10.x`. Use Visual Studio Installer to add the .NET 10 Desktop Runtime if needed.
- Choose **Build → Rebuild Solution** in **Debug**. Launch with **F5** from the solution so that the debugger uses the matching Debug build and symbols.
- While debugging, open **Debug → Windows → Modules**. Find `BilibiliVideoConverter.Core.dll`, check that its path points to the current Debug build, and verify that the matching `.pdb` symbols are loaded.
- If FFmpeg or FFprobe is missing, rerun `pwsh -File .\scripts\Build.ps1 -ToolsOnly` from the repository root and rebuild.

## Tests

Run one of these commands from the repository root.

```powershell
pwsh -File .\scripts\Build.ps1 -Test
pwsh -File .\scripts\Build.ps1 -FullTest
```

The first command runs the basic and lossless suites. The second also covers bitrate and sample-rate combinations, multiple formats, and a large synthetic file. Allow at least 2 GB of free space for the full suite. See the [test report in Chinese](TESTS.md).

Run just the lossless suite with `dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --lossless`. It tests preflight, track selection, PCM comparisons, file replacement, cancellation and read-only rechecks.

For a real-cache test, choose completed pairs that support stream copy into MP4 and MKV, such as H.264 with AAC. The command generates MP4 + MP3, strict MP4 and MKV each paired with the original audio, plus FLAC, WAV and ALAC. It compares hashes and decodes the results. Allow space for these extra audio files.

```powershell
dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --cache "$env:USERPROFILE\Videos\bilibili" "$PWD\work\cache-test"
```

## Media tools

The build uses FFmpeg and FFprobe 9.1 from [Gyan's Windows builds](https://www.gyan.dev/ffmpeg/builds/), listed on the [FFmpeg download page](https://ffmpeg.org/download.html). After restoring the tools, see `tools\LICENSE` and `tools\README.txt` for the license and build details. See also the [corresponding FFmpeg source](https://github.com/FFmpeg/FFmpeg/commit/74e4393595), [libmp3lame options](https://ffmpeg.org/ffmpeg-codecs.html#libmp3lame), and [LAME encoding modes](https://timothygu.me/lame/usage.html).
