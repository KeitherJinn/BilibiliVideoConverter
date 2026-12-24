# BilibiliVideoConverter

[简体中文](README.md) · **English**

[User guide](#user-guide) · [Export MP4](#quick-start) · [Export audio](#export-audio-alone-or-alongside-video) · [Troubleshooting](#troubleshooting)

**[Download v1.3.0 · Windows x64 standalone EXE](https://github.com/KeitherJinn/BilibiliVideoConverter/releases/download/v1.3.0/BilibiliVideoConverter.exe)** · [Release notes and SHA-256](https://github.com/KeitherJinn/BilibiliVideoConverter/releases/tag/v1.3.0)

**Windows x64 desktop app · 1.3.0**   Export downloaded Bilibili cache files or local media to MP4, MKV, original audio, M4A, FLAC, WAV, ALAC, or MP3. You can export a video and a separate audio file together. The app supports [finding exports by title](#find-exports-by-title), [strict lossless mode](#strict-lossless), [per-track SHA-256 checks](#read-a-verification-report), Simplified Chinese and English. It processes media locally and needs no account or network connection at runtime.

**New in v1.3.0**  Press **Ctrl+D** to [check for duplicates](#deep-check-and-fill-missing-files). Enable **Fill missing only** to reuse verified files. Press **Ctrl+H** to open [export history](#export-history-and-privacy). This version also adds naming templates, hardware encoding, queue filters and dark mode.

If you cloned the [GitHub repository](https://github.com/KeitherJinn/BilibiliVideoConverter), start with [Build from source](#build-from-source). Git excludes the generated `dist` and `tools` directories.

## User guide

Cache the video in the Bilibili app for Windows, then export it with BilibiliVideoConverter. The converter reads the local cache without asking you to sign in or paste a video URL. If you already know where Bilibili saves your downloads, skip to [choosing folders](#source-and-output-folders).

### Cache a video in the Bilibili app

1. Open the video in the Bilibili Windows app and click **缓存** (Cache) on the playback page.
2. In **离线缓存** (Offline cache), choose the resolution you want to keep under **当前画质** (Video quality). Select the episodes or parts you want, then click **下载** (Download).
3. Go to **我的** (My library) → **离线缓存** and wait for the video to appear under **已缓存视频** (Cached videos).
4. Click the settings icon at the bottom left. Under **下载设置** (Download settings), note the path shown for **视频离线缓存目录** (Offline video folder). Menu locations may vary by client version.

### Source and output folders

Run `BilibiliVideoConverter.exe`. It includes the .NET runtime, FFmpeg and FFprobe, which it extracts to a local temporary folder on first launch. To switch the converter to English, open the **简体中文** menu in the top bar and choose **English**.

| Where to click in the converter | Which folder to choose | Default location |
| --- | --- | --- |
| **Bilibili source** on the left | Click **Change** and select the **offline video folder** from the Bilibili settings. The converter scans its subfolders automatically. | `bilibili` under Windows Videos |
| **Save to** on the right | Click the path or folder icon and choose a folder for your **finished exports**. A separate folder keeps exports apart from the cache. | `BilibiliVideoConverter` under Windows Videos |

The converter remembers both folders and scans the source at startup. Changing the source leaves Bilibili's download settings unchanged. If the converter is already open when a download finishes, click **Rescan** or press **F5** in the main window. You can also use **Add media** or drag local videos into the queue.

### Quick start

**Try exporting one MP4 with sound.**

1. In the **Queue** on the left, select **All** and check only the video you want. The converter detects the title and pairs the video and audio tracks. Check the title, duration and audio details. To rename the export or switch soundtracks, click the pencil on that row, change **Export name** or **Audio track**, then click **OK**.
2. Under **Export settings** on the right, choose **Video** → **MP4**. The MP4 includes the selected audio track. The first-run default, **Both**, also creates a separate MP3.
3. Review the filename preview under **Save to**, then click **Export** or press **Ctrl+Enter**. For a batch, the converter processes only checked items in the current filtered view.
4. When you see **Export complete**, click **Open folder** to find the result. Click **Report** on the row to [check each track](#read-a-verification-report).

### Export audio alone or alongside video

Choose one of these options in step 2 of the [quick start](#quick-start), then preview the filenames and click **Export**. These examples use an H.264 video titled “City Lights” with AAC audio and the default filename template.

| What you want | Export settings | Files you get |
| --- | --- | --- |
| One video with sound | **Video** → MP4 | `City Lights.mp4` |
| MP3 only | Turn off **Strict lossless**. Choose **Audio** → MP3. Under **MP3 quality**, try **Fixed (CBR)** → 320 kbps. | `City Lights.mp3` |
| The original soundtrack only | **Audio** → **Original audio** | `City Lights.m4a` |
| Video and a separate MP3 | Turn off **Strict lossless**. Choose **Both** → MP4 + MP3. | `City Lights.mp4` and `City Lights.mp3` |
| Video and separate audio without re-encoding | **Both** → MP4 + **Original audio**. Enable [Strict lossless](#strict-lossless). | `City Lights.mp4` and `City Lights.m4a` |

**Encoding to MP3 loses some audio detail.** To keep the original soundtrack, choose **Original audio**. The converter picks the [file format](#choose-a-format) based on the source audio codec.

### Troubleshooting

- **New video missing from the queue?** Confirm the download has finished in Bilibili. Check that **Bilibili source** matches **视频离线缓存目录**, then select **All** and press **F5** in the converter.
- **Button says “Check export settings”?** Read the message on the right. If MP4 cannot hold a selected track in strict mode, try MKV. To convert AAC to MP3, turn off **Strict lossless** and select MP3.
- **Already have the audio and need just the missing video?** Under **Save to**, choose the folder containing the audio. Select **Both** and the matching formats. Press **Ctrl+D** for a [deep check](#deep-check-and-fill-missing-files), enable **Fill missing only**, then click **Check and fill**. If the audio passes verification, the converter creates just the video.
- **Can't find an earlier export?** Press **Ctrl+F** to [search the current output folder by title](#find-exports-by-title). If you changed folders, press **Ctrl+H** to open [export history](#export-history-and-privacy), find the record and click **Show in folder**.

## Manage the queue and exports

### Find exports by title

Check **Save to** first. After scanning, editing a title, changing the output folder or finishing an export, the queue flags possible matches for video and standalone audio separately. Click a hint to review file names, match types, sizes and modification times. **Show in folder** selects the file in Explorer. **Deselect this item** unchecks the queue item and preserves the files and verification report.

| Hint | Meaning |
| --- | --- |
| Same name | Matches the expected output name, including Windows character substitutions and shortening for long paths. Editing a title keeps the original title as an alternate search term. |
| Numbered | The name ends with a suffix such as ` (2)`. These digits may also be part of a title. |
| Similar | Allows differences in spacing, character width, punctuation, common quality tags and minor typos. Distinct numbers such as P1 and P2 and common Chinese episode markers are kept separate. |

Click **Find exports** or press **Ctrl+F**, even with an empty queue. Enter a partial title or space-separated keywords in any order, then filter by video or audio. Clear the field to browse all candidates. Click **Refresh** or press **F5** in the search window after adding or removing files outside the app.

The search checks MP4, MKV and standalone audio files directly inside the current output folder. It skips subfolders, hidden files, temporary exports, empty files and links. Queue hints exclude each item's own inputs. Embedded soundtracks do not count as separate audio files. Quick search uses filenames and extensions and does not store queries. The queue can also suggest template names and historical matches. Only a track check confirms the content.

### Deep check and fill missing files

**Choose the output folder and target formats, then press Ctrl+D.** Deep check examines the entire queue without writing media. It tries matching names first, then other files with the requested extensions in the same folder. This can find renamed exports. A large folder may take time. You can cancel the check.

| Result | Meaning | What Fill missing only does |
| --- | --- | --- |
| Orange name or history hint | A possible match needs a content check. | Check the file again before deciding. |
| Audio verified, video missing | The standalone audio meets the request. | Create only the video. |
| Video verified, audio missing | The video and its selected soundtrack meet the request. | Create only the separate audio. |
| Green Verified · Complete | All requested files passed the check. | Reuse them and create no files. |
| No verified match or damaged file | The media properties, fingerprints or encoding history do not match. | Preserve the existing file and number the new one if necessary. |

**Fill missing only** is off by default. Turn it on to lock SHA-256 verification and change the export button to **Check and fill**. You can go directly to this step without pressing Ctrl+D first. With only Video or Audio selected, the app checks just that output. Turn off Fill missing only to export another copy. Name collisions always preserve existing files.

The check considers the actual container, track count, codec, duration, resolution and applicable sample properties. It compares encoded stream SHA-256 values for copies and target-precision PCM for FLAC, ALAC and WAV conversions. For new MP3, H.264 and AAC encodes the app requires a verified record for the current output folder with matching source and output fingerprints and encoding settings. External encodes and files checked only after export may lack that association. The app exports again in that case. In-memory digest caching lasts for one batch.

**Example**  For nine caches and five existing original M4A files, choose **Both**, **MP4** and **Original audio**, then enable **Strict lossless** and **Fill missing only**. If all five pass, the first run adds nine MP4 and four M4A files. A repeat run adds none. Selecting MP3 instead requires separate MP3 files.

### Export history and privacy

- Press **Ctrl+H** to search by title, original title, BV ID, uploader or path. Separate keywords with spaces. Filter by media type, missing or changed files, or unchecked records. Use **Show in folder**, **Report** and **Verify again** to inspect results. F5 refreshes file status.
- The local SQLite database at `%LOCALAPPDATA%\BilibiliVideoConverter\history.db` stores a record for each exported file, including its title, source, BV ID, part, uploader, output path, settings, size, timestamps and available track fingerprints. Fill missing only also records verified files it discovers. **Verified on record** refers to a previous check. A matching size and modification time alone cannot confirm that the contents still match.
- Recording is on by default. Clear **Save local history** to stop new records and automatic history matching. Previously saved entries remain available for review. Forgetting one record or clearing all records requires confirmation and keeps your media. A history error does not discard completed outputs. Keep the database, preferences and test media private.
- **Copy report** includes filenames by default and omits folders and error details that might contain paths. Select **Include full paths** if needed. Review filenames and fingerprints before sharing.

### Queue, appearance and language

- Select **All**, **Pending**, **Existing**, **Partial** or **Failed** in the counter bar. The filter menu also offers **Video missing**, **Audio missing**, **Possible match** and **No matches**. Before a deep check these counts are estimates for the target formats. **Select all** affects visible items only. Export processes only checked items in the current view. Hidden items keep their selection.
- F5 keeps your edited titles, selection and track choices when the same tracks are still available. Reports remain attached when the selected source files are unchanged. A missing track deselects the item and prompts you to review it. The queue renders items near the viewport and loads artwork on demand. **Compact** hides covers and technical details.
- Choose **Light**, **Dark** or **System**, then **Blossom pink** or **Sky blue** and **简体中文** or **English**. The defaults are Light, Blossom pink and Simplified Chinese. Choices persist across launches. Switching languages keeps media titles intact.

### File name templates and excluded folders

Expand **Naming and folders**, insert fields and check the preview. The default is `{title}`. Try `{uploader} - {title} [{bv}] {part}`.

| Field | Value |
| --- | --- |
| `{title}` | Detected or edited title |
| `{uploader}`, `{bv}` | Uploader and BV ID |
| `{part}`, `{partTitle}` | Part number such as P2 and part title |
| `{date}` | Local export date in YYYY-MM-DD format |

Use at least one valid field and up to 200 characters. Missing fields are blank. Empty results fall back to the title. The template changes filenames only. Embedded titles retain the selected title. Scans skip a nested output folder by default. If both folders are identical, the app scans M4S files at the root and continues into subfolders. You can still add individual files explicitly. Press F5 after changing **Exclude output folder from scans**.

### In-app shortcuts

| Shortcut | Action |
| --- | --- |
| Ctrl+O / Ctrl+I | Add files / add a folder |
| Ctrl+F | Find exports or select the search text in a search or history window |
| Ctrl+D | Deep check the whole queue |
| Ctrl+H | Open Export history |
| F5 | Rescan sources or refresh Find exports or Export history |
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

**Verify SHA-256** is on by default. You can turn it off when Strict lossless and Fill missing only are both off. Basic checks still cover codecs, track count, duration and other properties. Select **Report** on a completed item to see the reference and output digests. You can select the hashes or use **Copy report**.

| Report | What was checked |
| --- | --- |
| Stream copy · Matched | The selected source and output have identical encoded stream data. A standalone audio file is checked separately from the soundtrack in the video. |
| Converted · Matched | For FLAC, ALAC and WAV conversions the source and result are decoded to the same target PCM precision, such as `pcm_s24le`, and those hashes are compared. |
| Encoded · Decoded | Newly encoded MP3, H.264 and AAC streams are decoded in full. The output stream hash is recorded for future checks. This does not establish source equality. |
| Unchecked | No hashes were generated. Select **Check files** to run verification. The original files must still be available for stream or PCM comparisons. |

**Verify again** reads the saved files and compares them with the hashes in the report. Stored reference hashes work even if the source cache is gone. A failed recheck preserves the original files and previous results. History lets you reopen reports across sessions.

### Quality and compatibility

| Goal | Settings |
| --- | --- |
| Play on more devices | In normal mode choose H.264 at CRF 18 and AAC audio. |
| Reduce video size | Increase CRF or lower the target video bitrate. The resolution stays the same, but quality may decrease. |
| Use a fixed MP3 bitrate | Choose CBR. The highest standard setting is 320 kbps. |
| Favor quality over predictable size | Choose VBR. V0 offers the highest quality and V9 favors smaller files. |
| Set an average MP3 bitrate | Choose ABR and enter any whole number from 8 to 320 kbps. The actual average varies with the audio. |

**Hardware encoding**  Expand MP4 settings and choose H.264 quality or target bitrate. The default is CPU (libx264). NVIDIA NVENC, Intel Quick Sync and AMD AMF are available as options. **Test** attempts to encode a few black frames. Support depends on the device, driver and input. If the encoder is unavailable, select CPU. Stream copy, MKV and Strict lossless bypass hardware encoding. Hardware quality values range from 1 to 51. Lower values generally raise quality, but numeric values differ across encoders.

**MP4.** Supported streams include H.264, HEVC, AV1, VP9, AAC, FLAC, ALAC, and Opus. Your player must support the selected codecs. Stream copy imposes no input bitrate limit. In normal mode the app flags incompatible tracks and converts them to H.264 or AAC. CPU H.264 accepts CRF 0–51 or a target of 1–2,000,000 kbps. AAC accepts 1–4,608 kbps, subject to a limit based on sample rate and channel count. For 48 kHz stereo, the limit is 576 kbps.

**MP3.** The 18 CBR settings are 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 192, 224, 256, and 320 kbps. Some settings require resampling. For example, 144 kbps CBR converts a 48 kHz input to 24 kHz. Multichannel audio is mixed down to stereo. MP3 is lossy and includes speech as well as music. A higher bitrate cannot recover detail already lost in the source.

### Files and settings

- The app reads titles and part names from cache metadata such as `videoInfo.json`, `.videoInfo`, and `entry.json`. It falls back to the embedded title, then the filename or folder name.
- The app writes the title where supported, including MP4 metadata and MP3 ID3 tags. Filenames are shortened when necessary, and invalid Windows characters are replaced. Existing files are preserved. When a name is taken, both outputs use the same suffix, such as ` (2)`.
- Batch jobs run one at a time. The app checks temporary outputs before assigning their final names. Cancelling removes the current job's temporary files and preserves completed exports.
- Each video export uses one video track and one audio track when available. Choose **Audio** for an audio-only source or **Video** to export a silent MP4 or MKV. Subtitles, scrolling comments, attachments, and alternate audio tracks are omitted.
- Preferences are stored in `%LOCALAPPDATA%\BilibiliVideoConverter\settings.json`. On first launch, the app reads older settings if present. The old default folder name changes to `BilibiliVideoConverter` for new exports. Custom locations and existing files stay in place.
- Use only media you have permission to process. The app leaves source files intact. It does not download online videos or decrypt protected media. Incomplete or damaged caches may fail to export.

## Build from source

The app uses C# 14, .NET 10, WPF and XAML. The core library calls FFprobe for media analysis and FFmpeg for muxing, encoding, and hashing. Local history uses `Microsoft.Data.Sqlite`. The first build restores dependencies from NuGet. PowerShell handles building and publishing.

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
3. In [Scanner.cs](src/BilibiliVideoConverter.Core/Scanner.cs), find `var issues = new List<ScanIssue>();` inside `ScanAsync` and press **F9**. Set another breakpoint at `options.Validate();` inside `ExportAsync` in [Exporter.cs](src/BilibiliVideoConverter.Core/Exporter.cs). To inspect reuse decisions, step through `InspectAsync` and `Compare` in [ExportSession.cs](src/BilibiliVideoConverter.Core/ExportSession.cs).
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

The first command runs the basic, lossless and 1.3 feature suites. The second also covers bitrate and sample-rate combinations, multiple formats, and a large synthetic file. Allow at least 2 GB of free space for the full suite. See the [test report in Chinese](TESTS.md).

Use `--upgrade` for the database, duplicate detection, smart fill, naming, excluded folders and local hardware encoders. For `--library`, supply a cache folder and a folder containing matching original audio files. The test copies the audio to an isolated workspace, fills the missing files in Strict lossless mode, then verifies a repeat run creates nothing. Replace both sample paths as needed.

```powershell
dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --upgrade
dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --library "D:\Samples\Cache" "D:\Samples\Audio"
```

Run just the lossless suite with `dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --lossless`. It tests preflight, track selection, PCM comparisons, file replacement, cancellation and read-only rechecks.

Run the title matching suite with `dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --titles`. It creates small fixtures inside the test folder only.

For a real-cache test, choose completed pairs that support stream copy into MP4 and MKV, such as H.264 with AAC. The command generates MP4 + MP3, strict MP4 and MKV each paired with the original audio, plus FLAC, WAV and ALAC. It compares hashes and decodes the results. Allow space for these extra audio files.

```powershell
dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --cache "$env:USERPROFILE\Videos\bilibili" "$PWD\work\cache-test"
```

## Media tools

The build uses FFmpeg and FFprobe 9.1 from [Gyan's Windows builds](https://www.gyan.dev/ffmpeg/builds/), listed on the [FFmpeg download page](https://ffmpeg.org/download.html). After restoring the tools, see `tools\LICENSE` and `tools\README.txt` for the license and build details. See also the [corresponding FFmpeg source](https://github.com/FFmpeg/FFmpeg/commit/74e4393595), [libmp3lame options](https://ffmpeg.org/ffmpeg-codecs.html#libmp3lame), and [LAME encoding modes](https://timothygu.me/lame/usage.html).
