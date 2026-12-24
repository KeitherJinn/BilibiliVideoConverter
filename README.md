# BilibiliVideoConverter

**简体中文** · [English](README.en.md)

[使用说明](#使用说明) · [导出 MP4](#快速开始) · [导出音频](#单独或同时导出音频) · [常见问题](#常见问题)

**[下载 v1.3.0 · Windows x64 单文件 EXE](https://github.com/KeitherJinn/BilibiliVideoConverter/releases/download/v1.3.0/BilibiliVideoConverter.exe)** · [版本说明与 SHA-256](https://github.com/KeitherJinn/BilibiliVideoConverter/releases/tag/v1.3.0)

**Windows x64 桌面版 · 1.3.0**　将已下载的 B 站缓存或本地媒体导出为 MP4、MKV、原始音轨、M4A、FLAC、WAV、ALAC 或 MP3。支持双格式同时导出、[按标题查找成品](#按标题查找成品)、[严格无损模式](#严格无损模式)和[逐轨 SHA-256 校验](#查看校验报告)。软件自动识别标题与轨道，整个过程在本机完成。

**v1.3.0 新功能**　按 **Ctrl+D** [深度查重](#深度查重与智能补全)，勾选「只补缺失文件」即可复用核验通过的成品。按 **Ctrl+H** 查看[导出历史](#导出历史与隐私)。本版还支持批量命名、硬件编码、队列筛选和深色模式。

从 [GitHub](https://github.com/KeitherJinn/BilibiliVideoConverter) 克隆源码后，请先看[从源码构建](#从源码构建)。如果在 Visual Studio 中按 F5 提示类库无法启动，直接看[调试 Core](#在-visual-studio-中调试-core)。

## 使用说明

先在 B 站 Windows 客户端缓存视频，再用 BilibiliVideoConverter 导出。转换器直接读取本机缓存，无需在转换器中登录或粘贴视频链接。已经知道缓存位置的读者可以直接[选择目录](#源目录和保存位置)。

### 在 B 站客户端缓存视频

1. 在哔哩哔哩 Windows 客户端打开要保存的视频，点击播放页的「缓存」。
2. 在「离线缓存」窗口的「当前画质」中选择想保留的清晰度，选中需要的集数或分 P，点击「下载」。
3. 回到「我的」→「离线缓存」，等目标视频出现在「已缓存视频」中。
4. 点击客户端左下角的设置图标，在「下载设置」里查看「视频离线缓存目录」。记下这个路径，下一步要用它。不同版本的客户端菜单位置可能略有不同。

### 源目录和保存位置

双击 `BilibiliVideoConverter.exe`。发布版已包含 .NET 运行时、FFmpeg 和 FFprobe，首次启动时会解包到本机临时目录。

| 转换器中的位置 | 选择哪个文件夹 | 默认位置 |
| --- | --- | --- |
| 左侧「B 站源目录」 | 点击「更改」，选择客户端显示的**视频离线缓存目录**。软件会自动扫描子文件夹。 | Windows「视频」下的 `bilibili` |
| 右侧「保存位置」 | 点击路径或文件夹图标，选择用来存放**导出成品**的文件夹，建议与缓存目录分开。 | Windows「视频」下的 `BilibiliVideoConverter` |

转换器会分别记住这两个位置，启动时自动扫描源目录。更改源目录不会改变 B 站客户端的下载设置。如果转换器已打开，等新视频缓存完成后，点击「扫描缓存」或按 **F5**。也可以用「添加素材」或直接拖入本地视频。

### 快速开始

**先试着导出一条带声音的 MP4。**

1. 在左侧「转换队列」切到「全部」，只勾选想导出的视频。软件会自动识别标题并匹配画面和声音。核对标题、时长和音频信息。需要改名或选择其他音轨时，点该行的铅笔，调整「导出名称」或「音频轨道」，再点「确定」。
2. 在右侧「导出设置」选择 **「视频文件」→「MP4」**。MP4 会包含所选的音轨。首次运行默认选中「同时导出」，会额外生成一份 MP3。
3. 核对「保存位置」下的文件名预览，点击「开始导出」或按 **Ctrl+Enter**。批量导出时，只有当前筛选结果中已勾选的项目会被处理。
4. 看到「导出完成」后，点击「打开文件夹」查看成品。点击该行的「校验报告」可分别查看视频和音频的[校验结果](#查看校验报告)。

### 单独或同时导出音频

在[快速开始](#快速开始)的第 2 步，按下表选择导出设置，再预览文件名并开始导出。示例视频名为「城市夜景」，采用 H.264 画面和 AAC 音轨，沿用默认命名。

| 想要的成品 | 右侧「导出设置」 | 导出结果 |
| --- | --- | --- |
| 只要带声音的视频 | 「视频文件」→ MP4 | `城市夜景.mp4` |
| 只要 MP3 | 关闭「严格无损模式」，选「音频文件」→ MP3。可在「MP3 音质」选「固定码率 CBR」→ 320 kbps | `城市夜景.mp3` |
| 只保留原音轨 | 「音频文件」→「原始音轨」 | `城市夜景.m4a` |
| 一份视频和一份 MP3 | 关闭「严格无损模式」，选「同时导出」→ MP4 + MP3 | `城市夜景.mp4` 和 `城市夜景.mp3` |
| 视频和独立音频都保留原始编码 | 「同时导出」→ MP4 +「原始音轨」，开启[严格无损模式](#严格无损模式) | `城市夜景.mp4` 和 `城市夜景.m4a` |

**转成 MP3 会损失部分音质。** 如果只想单独保存原来的声音，选择「原始音轨」。软件会按源音频的编码选择[文件格式](#格式怎么选)。

### 常见问题

- **刚缓存的视频没有出现？** 在客户端确认下载已完成，核对「视频离线缓存目录」和「B 站源目录」是否一致。回到转换器选择「全部」并按 **F5**。
- **按钮显示「需调整导出设置」？** 按右侧提示检查所选项目。严格模式下，如果视频与 MP4 不兼容，可试用 MKV。如果要把 AAC 转成 MP3，先关闭严格模式，再选择 MP3。
- **已经有音频，怎样只补视频？** 把「保存位置」指向已有成品的文件夹，选择「同时导出」和相应格式。按 **Ctrl+D** [深度查重](#深度查重与智能补全)，勾选「只补缺失文件」并点击「检查并补全」。音频核验通过后只生成缺少的视频。
- **找不到之前导出的文件？** 按 **Ctrl+F** 在当前保存目录[按标题查找成品](#按标题查找成品)。如果换过保存位置，按 **Ctrl+H** 查看[导出历史](#导出历史与隐私)，找到记录后点击「定位文件」。

## 队列与导出管理

### 按标题查找成品

先确认右侧「保存位置」。扫描素材、修改标题、切换保存目录或完成导出后，队列会自动提示可能已有的视频和独立音频。点击提示可以查看文件名、匹配依据、大小和修改时间，再点「定位文件」在资源管理器中选中它。若已满足需要，可点「取消勾选此项」，保留队列、文件和已有校验报告。

| 队列提示 | 含义 |
| --- | --- |
| 同名 | 与预计的导出文件名一致，包括 Windows 字符替换和长标题截短。修改标题后也检查原标题。 |
| 带编号 | 文件名多了类似 ` (2)` 的重名编号。编号也可能是标题本身的一部分。 |
| 相似 | 可能存在全半角、空格、标点、画质标签或少量文字差异。会区分 P1、P2 等不同数字和常见的中文集数。 |

点击「查找成品」或按 **Ctrl+F**，即使队列为空也能搜索。输入部分标题或空格分隔的多个关键词，例如 `夜景 城市`。可切换视频或音频筛选，清空搜索框可浏览全部候选文件。在资源管理器中增删文件后，在查找窗口点「刷新」或按 **F5**。

**范围和限制**　只检查当前保存目录的第一层，包含 MP4、MKV 与独立音频文件。跳过隐藏、临时、空文件和链接，队列提示会排除该项源文件。视频内嵌的音轨不算独立音频。快速查找只按文件名和扩展名检索，不保存搜索词。队列也会显示模板名和历史记录提供的线索。只有逐轨核验后才能确认内容。

### 深度查重与智能补全

**先在右侧选好保存位置和目标格式，再按 Ctrl+D。** 深度查重检查整个队列，不创建媒体文件。它先查同名、编号和相似标题，再查保存目录第一层中扩展名符合目标的其他文件，因此文件改名后仍有机会识别。文件越多，首次核对用时越长，可以随时取消。

| 结果 | 判断依据 | 勾选「只补缺失文件」后的行为 |
| --- | --- | --- |
| 橙色同名、相似或历史提示 | 仅有文件名、来源或历史线索 | 写入前重新检查，不能仅凭这些提示跳过 |
| 音频已核验，缺视频 | 独立音频符合要求 | 仅生成视频 |
| 视频已核验，缺音频 | 包括内嵌音轨在内的视频符合要求 | 仅生成独立音频 |
| 绿色「已核验 · 成品齐全」 | 当前要求的每个文件都核验通过 | 复用已有文件，新增 0 个文件 |
| 未确认重复或文件损坏 | 规格、哈希或历史证据不符合要求 | 保留原文件，同名时给新成品编号 |

「只补缺失文件」默认关闭。开启后，按钮变为「检查并补全」，并强制逐轨校验。无需先按 Ctrl+D。想保留另一份副本时，关闭补全后正常导出即可。只选「音频文件」或「视频文件」时，只检查该类目标。普通重名保护始终有效。

程序会检查实际封装格式、轨道数、编码、时长、分辨率和适用的采样参数。复制的轨道按编码数据 SHA-256 比对，FLAC、ALAC 和 WAV 转换按目标精度 PCM 比对。重新编码的 MP3、H.264、AAC 需要当前保存目录对应的已校验历史，源指纹、输出指纹和编码参数都必须匹配。外部转码文件或仅在事后补做解码检查的文件，缺少来源证据时会重新生成。哈希缓存只在本批处理中使用。

**示例**　有 9 条缓存，已有其中 5 条的原始 M4A。选「同时导出」、MP4 和「原始音轨」，开启「严格无损模式」和「只补缺失文件」。如果 5 个音频都核验通过，首次只写入 9 个 MP4 和 4 个 M4A。再次执行时新增文件为 0。若改选 MP3，原来的 M4A 不能满足这个目标。

### 导出历史与隐私

- **Ctrl+H** 打开「历史记录」。输入标题、原标题、BV 号、UP 主或路径，多个词用空格分隔。可按视频、音频、缺失或已变化、未校验筛选。点「定位文件」进入资源管理器，点「校验报告」查看或重新校验。F5 刷新磁盘状态。
- 默认在本机保存一份 SQLite 数据库，每个文件一条记录。位置为 `%LOCALAPPDATA%\BilibiliVideoConverter\history.db`。记录包括标题、来源、BV 号、分 P、UP 主、导出路径、参数、大小、时间和可用的逐轨指纹。补全时通过核验的旧文件也会记入历史。历史页中的「曾核验通过」表示上次结果，文件存在及大小和修改时间一致并不能证明当前内容相同。
- 取消「在本机保存导出历史」可暂停新记录和自动利用历史匹配。已有记录仍可手动查看。单条移除及清空历史都需要确认，仅处理记录。历史库不可用时会提示，已完成的成品保留。数据库包含个人路径，应和设置、测试素材一起留在本机。
- 「复制报告」默认只保留文件名，隐藏源目录、输出目录和可能含路径的错误详情。需要完整路径时在报告窗口勾选「复制时含完整路径」。分享前仍请检查文件名和指纹。

### 队列、主题和语言

- 点击「全部」「待导出」「已存在」「部分导出」「失败」切换队列，也可筛选「仅缺视频」「仅缺音频」「疑似重复」「未导出」。查重前统计是按当前目标格式和文件名等线索得到的估计。「全选」只影响当前筛选结果。导出时只处理其中已勾选的项目，隐藏项目保留原勾选状态。
- F5 重扫会保留仍可定位的选轨、编辑后的标题和勾选状态。所选源文件未变化时也保留本次报告。选中的轨道消失时会取消勾选并提示重新选轨。长队列只绘制可见区域附近的条目，按需读封面。「紧凑」隐藏封面和详细参数。
- 顶栏可选「浅色」「深色」「跟随系统」，搭配「樱花粉」或「天空蓝」和「简体中文」或「English」。默认浅色、樱花粉、简体中文，选择自动保存。切换语言保留原素材标题。

### 文件名模板和目录排除

展开「文件命名与目录」，点击字段插入模板，预览会随选择更新。默认模板为 `{title}`。例如 `{uploader} - {title} [{bv}] {part}`。可用字段如下。

| 字段 | 内容 |
| --- | --- |
| `{title}` | 自动识别或手动编辑的标题 |
| `{uploader}`、`{bv}` | UP 主、BV 号 |
| `{part}`、`{partTitle}` | 分 P 编号（如 P2）与分 P 标题 |
| `{date}` | 本机导出日期，格式为 YYYY-MM-DD |

模板最多 200 个字符，至少包含一个有效字段。缺失字段留空，无有效内容时回退到标题。模板仅用于文件名，媒体中写入的标题仍为素材标题。默认排除位于源目录内的保存目录。如果两者相同，只检查根目录的 M4S 及子目录，防止重复导入成品。仍可单独拖入指定文件。调整「扫描时排除保存目录」后按 F5 生效。

## 严格无损模式

**想同时保留视频和独立音频，选「同时导出」→「MP4」+「原始音轨」，再勾选「严格无损模式」。** 例如，H.264 视频与 AAC 音轨会生成同名的 `.mp4` 和 `.m4a`。只想听原音轨时，选「音频文件」+「原始音轨」即可。

- 严格模式只允许直接复制所选轨道。它会隐藏转码设置，锁定「逐轨校验 SHA-256」。开启时若原先选的是 MP3，软件会切到「原始音轨」。随后仍可手动选择格式，前提是与源编码兼容。
- 如果所选任务中有一项需要转码，整批会停在预检界面。可换用 MKV、选择原始音轨、点击铅笔切换轨道，或取消勾选不兼容的项目。即便是 H.264 CRF 0，或 AAC 转为 FLAC，也属于重新编码。
- 保存前，软件对每个成品中的每条选定轨道分别比对源流和输出流的 SHA-256。封装失败、读不到哈希或结果不一致时，当前项目的成品均不提交，严格模式还会停止后续任务。已完成的文件保留。某些容器转换会改变数据包格式，严格模式也会拒绝这种差异。
- 「无损」以本地素材中已存在的编码数据为准。不会提升原分辨率，也无法恢复平台压缩前的细节。哈希范围是选定轨道的编码数据，不包含文件名、封面、容器头、时间戳或整文件元数据。

### 格式怎么选

| 目标 | 选择和行为 |
| --- | --- |
| 日常播放 | MP4 优先直接封装。普通模式对不兼容轨道提示后转为 H.264 或 AAC。展开「MP4 编码设置」可调参数。 |
| 保留更多编码组合 | MKV 只直接封装，支持常见 MP4 编码和 FFV1、PCM、VP8、Vorbis、DTS 等。封装失败会报错。 |
| 自动提取原音轨 | 「原始音轨」直接复制。AAC、ALAC 保存为 `.m4a`，FLAC、MP3 保存为 `.flac`、`.mp3`。Opus、Vorbis、AC-3、E-AC-3 分别使用 `.opus`、`.ogg`、`.ac3`、`.eac3`。兼容的 PCM 使用 `.wav`，其他受支持的 Matroska 音轨可使用 `.mka`。 |
| 指定 M4A 原音轨 | 「M4A · 直封」只复制 AAC 或 ALAC。M4A 是容器，里面的 AAC 仍是有损音频。 |
| 无损压缩音频 | 「FLAC」输出 `.flac`，「ALAC」输出 `.m4a`。同编码直接复制。其他音轨需关闭严格模式，转换为 16 或 24 位整数采样后编码。浮点解码的 AAC 使用 24 位，转换精度会影响采样值。 |
| 未压缩音频 | WAV 直接复制兼容的 PCM。其他音轨需关闭严格模式，按源解码精度输出 PCM。常见 AAC 输出 32 位浮点 WAV。大文件自动使用 RF64。 |
| 兼容 MP3 播放器 | 普通模式选 MP3，推荐 CBR 320 kbps 或 VBR V0。严格模式下只能复制已有 MP3 音轨，不应用码率设置。 |

直接复制和 FLAC、WAV、ALAC 转码都会检查采样率、声道数和已知的多声道布局。FLAC、ALAC 的编码路径最多处理 8 声道和 24 位源位深。例如，若 ALAC 会把 5.1 侧置音箱改成后置，软件会阻止转换。遇到限制可优先选择「原始音轨」或 WAV。实际兼容性还取决于容器与播放器。

### 查看校验报告

普通模式默认开启逐轨校验。关闭严格模式和智能补全后，可取消勾选以减少读取和解码时间。关闭后仍会检查编码、轨道数量、时长等基本信息。点击已完成任务的「校验报告」，可选中哈希文本或「复制报告」。参考值和输出值都采用 SHA-256。

| 报告中的结果 | 实际检查内容 |
| --- | --- |
| 直接复制 · 一致 | 源和输出的该轨道编码数据相同。视频文件和独立音频文件中的同一音轨分别检查。 |
| 转码 · 目标精度采样一致 | FLAC、ALAC、WAV 转码时，将源和成品分别解码为相同目标精度的 PCM 后进行比对。报告会标明精度，如 `pcm_s24le`。 |
| 转码 · 解码通过 | 对新编码的 MP3、H.264、AAC 完整解码，记录成品编码流哈希，可用于日后复核。该结果不能证明与源流相同。 |
| 未校验 | 未生成哈希。可在报告中点击「校验成品」补查。比较原始编码或 PCM 时仍需原文件。 |

「重新校验」会重读已保存的文件，和报告中的哈希比较。已有参考值时无需保留缓存。复核失败会提示异常，原文件和上次结果保留。开启历史记录后可跨会话复核。

### 码率和质量

- MP4 优先直接封装 H.264、HEVC、AV1、VP9 等兼容视频和 AAC、FLAC、ALAC、Opus 等兼容音轨。直接复制不限制输入码率。
- 需要转码时，展开「MP4 编码设置」选择 H.264 恒定质量或目标码率。编码器默认为 CPU（libx264），可选择 NVIDIA NVENC、Intel Quick Sync 或 AMD AMF。点「检测」会尝试编码短黑帧。显卡、驱动和具体输入规格决定能否使用。不可用时请改选 CPU。直接封装、MKV 与严格模式不使用硬件转码。
- CPU 使用 CRF，硬件质量参数范围为 1–51，数值越低通常质量越高。不同编码器同一数值的质量不能直接比较。
- 普通模式下 CPU H.264 支持 CRF 0–51 和目标码率 1–2,000,000 kbps。CRF 越低画质通常越高，推荐从 18 开始。目标码率受内容、分辨率与编码器限制，实际平均码率可能不同。
- AAC 目标码率输入范围为 1–4608 kbps。上限随采样率和声道数变化，48 kHz 双声道最高为 576 kbps。超出范围时软件会提示并限制目标值。
- MP3 固定码率有 8、16、24、32、40、48、56、64、80、96、112、128、144、160、192、224、256、320 kbps 共 18 档。VBR 有 V0–V9 共 10 档。ABR 支持 8–320 的所有整数，实际平均值随内容而变。
- 部分 MP3 档位需要调整采样率。例如，48 kHz 输入在 144 kbps 固定档时会转为 24 kHz。多声道音频转 MP3 时会混为双声道。音频输出包含解说和其他声音，不分离背景音乐。

### 命名、批量和安全

- 名称优先取自缓存信息文件，包括 `videoInfo.json`、`.videoInfo`、`entry.json`。如果提供分 P 标题，会附上不同的分 P 名称。没有可用信息时使用媒体内嵌标题，最后使用原文件名或目录名。
- 在格式允许时将标题写入文件，例如 MP4 标题和 MP3 的 ID3 标签。Windows 禁用的文件名字符会替换为相近的全角符号。文件名过长时安全截短。已有同名文件时自动追加 ` (2)`、` (3)`，双格式使用同一编号。
- 支持批量选择，逐个处理。输入和输出分别打开，不改写缓存。未知、损坏、仍在下载或经过加密的缓存可能无法处理。软件不登录账号、不下载在线视频、不解密。
- 每项结果先写入所选目录下的临时文件夹，检查通过后改为最终名称。普通模式可跳过不兼容项目，并继续处理其他项目。取消会清理当前任务的临时输出，并保留前面已经完成的结果。磁盘空间不足时请释放空间或改用其他目录。
- 每个视频任务选取一条视频轨和一条可用音频轨。导出不包含弹幕、字幕、附件或多个备用音轨。只有音频时可选「音频文件」，只有画面时可导出无声 MP4 或 MKV。
- 设置保存在 `%LOCALAPPDATA%\BilibiliVideoConverter\settings.json`。第一次启动新版时会沿用旧版偏好。旧的默认输出路径改用新名称，自选目录保持不变，已导出的文件留在原处。
- 请只处理自己有权使用的媒体。

### 应用快捷键

| 快捷键 | 操作 |
|---|---|
| Ctrl+O / Ctrl+I | 添加文件 / 添加文件夹 |
| Ctrl+F | 查找成品，或选中查找和历史窗口中的搜索词 |
| Ctrl+D | 深度查重整个队列 |
| Ctrl+H | 打开导出历史 |
| F5 | 主窗口重扫源目录，查找窗口或历史窗口刷新记录 |
| Ctrl+Enter | 开始导出 |
| F1 | 使用说明 |

## 从源码构建

主程序使用 C# 14、.NET 10、WPF 和 XAML。核心类库调用 FFprobe 检测轨道，通过 FFmpeg 封装、编码及计算哈希。导出历史使用 `Microsoft.Data.Sqlite`，首次构建需从 NuGet 还原依赖。PowerShell 脚本负责构建和发布。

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
3. 打开 Core 下的 [Scanner.cs](src/BilibiliVideoConverter.Core/Scanner.cs)，在 `ScanAsync` 内的 `var issues = new List<ScanIssue>();` 行按 **F9** 设置断点。再在 [Exporter.cs](src/BilibiliVideoConverter.Core/Exporter.cs) 的 `ExportAsync` 方法内给 `options.Validate();` 设置断点。排查复用问题时，可在 [ExportSession.cs](src/BilibiliVideoConverter.Core/ExportSession.cs) 的 `InspectAsync` 和 `Compare` 查看候选文件和逐轨结果。
4. 在 **Visual Studio** 按 **F5**。如果 B 站源目录存在，程序启动时就会停在扫描断点。否则在应用里按 **Ctrl+O** 添加一段带声音的视频。查看「局部变量」里的 `inputs`，按 **F5** 继续。
5. 在应用中勾选视频，点击「开始导出」。停在第二个断点时，可在「监视」中查看 `selection.Name`、`options.Kind` 和 `options.Directory`。按 **F11** 进入参数校验，**F10** 逐过程执行，**F5** 继续，**Shift+F5** 停止调试。

注意按键焦点。在应用窗口按 F5 是重新扫描源目录。在 Visual Studio 中按 F5 才是启动或继续调试。Ctrl+F5 会跳过调试器。

| 想检查什么 | 可设置断点的位置 | 建议观察的值 |
| --- | --- | --- |
| 标题与分 P | [Scanner.cs](src/BilibiliVideoConverter.Core/Scanner.cs) 的 `ReadCacheInfo`，返回 `new Info(...)` 前 | `folder`、`title`、`part` |
| M4S 文件头 | [Engine.cs](src/BilibiliVideoConverter.Core/Engine.cs) 的 `ProbeAsync`，执行 `MediaFile.Open(path)` 后 | `file.Prefix`、`file.Input` |
| FFmpeg / FFprobe 参数 | [Engine.cs](src/BilibiliVideoConverter.Core/Engine.cs) 的 `RunAsync`，执行 `Process.Start(start)` 前 | `start.FileName`、`start.ArgumentList` |
| 最终命名与重名编号 | [Exporter.cs](src/BilibiliVideoConverter.Core/Exporter.cs) 的 `Commit`，文件移动前 | `stem`、`final`、`moved` |
| 严格模式预检 | [ExportPlan.cs](src/BilibiliVideoConverter.Core/ExportPlan.cs) 的 `Create` | `options.StrictLossless`、`videoCopy`、`audioCopy` |
| 逐轨校验 | [Verification.cs](src/BilibiliVideoConverter.Core/Verification.cs) 的 `CheckAsync` | `plan.Method`、`reference`、`digest` |

### 只调试转换逻辑

把 **BilibiliVideoConverter.Tests** 设为启动项目，或选择 `Core (Console Tests)` 共享启动配置。保留上面的断点，不加启动参数，按 **F5**。控制台会在 `work\test-*` 中生成短样本，调用 Core 并运行基础回归。无需真实缓存，也无需在「测试资源管理器」中查找用例。完成后可把启动项目切回桌面程序。

### 断点空心或无法启动

- **提示类库无法启动**　确认启动项目是桌面程序或控制台测试。若看不到共享配置，直接右键项目设为启动项目即可。
- **项目无法加载或提示 NETSDK1045**　执行 `dotnet --list-sdks`，确认存在兼容的 10.x 或更高版本 SDK。检查是否误用 Visual Studio 2022 打开了解决方案。
- **启动时提示缺少运行时**　执行 `dotnet --list-runtimes`，检查 `Microsoft.NETCore.App 10.x` 和 `Microsoft.WindowsDesktop.App 10.x`。只有 11.x 运行时时，请在 Visual Studio Installer 补装 .NET 10 桌面运行时。
- **提示找不到 FFmpeg**　在仓库根目录执行 `pwsh -File .\scripts\Build.ps1 -ToolsOnly`，再选择「生成 → 重新生成解决方案」。
- **没有命中断点**　从改名后的解决方案启动 Debug，避免打开「最近使用」中的旧路径或直接运行 `dist` 里的发布程序。调试时打开「调试 → 窗口 → 模块」，检查 `BilibiliVideoConverter.Core.dll` 是否来自当前项目的 `bin\Debug` 目录，且已加载对应的 `.pdb` 符号。若扫描已结束，在应用窗口按 **F5** 重新触发。

## 测试与验证

在仓库根目录按需运行以下命令。

```powershell
pwsh -File .\scripts\Build.ps1 -Test
pwsh -File .\scripts\Build.ps1 -FullTest
```

第一条执行基础回归、无损和 1.3 功能测试，第二条还覆盖完整码率、采样率、格式和大文件合成测试。两者都会在测试通过后打包 EXE。完整测试建议至少留 2 GB 空间。合成样本保存在 `work\test-*`。测试默认不读取真实缓存。

单独运行 `--upgrade` 可验证数据库、重复检测、补全、模板、目录排除和本机硬件编码器。以下命令用于真实素材验证。第二个目录应只包含与缓存配套的原始音频，可按需替换两处示例路径。程序将音频复制到独立测试目录，严格无损补全后再执行一次，检查第二轮新增文件数为 0。测试记录见 [TESTS.md](TESTS.md)。

```powershell
dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --upgrade
dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --library "D:\Samples\Cache" "D:\Samples\Audio"
```

单独执行无损测试可用 `dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --lossless`。它会检查拒绝转码、选轨、目标 PCM、模拟文件替换、取消清理及重新校验等场景。

标题匹配专项测试可用 `dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --titles`，仅在测试目录创建临时样本。

要验证本地 B 站缓存，可在项目根目录运行以下命令。它为每个样本生成普通 MP4 + MP3、严格 MP4 和 MKV 各配一份原音轨，以及 FLAC、WAV 和 ALAC，逐轨比对并完整解码。请选择可以直接封装到 MP4 和 MKV 的完整缓存对（例如 H.264 + AAC），并预留音频转换所需空间。

```powershell
dotnet run -c Release --project tests\BilibiliVideoConverter.Tests -- --cache "$env:USERPROFILE\Videos\bilibili" "$PWD\work\cache-test"
```

- `src/BilibiliVideoConverter` 为 WPF 桌面界面，`src/BilibiliVideoConverter.Core` 负责扫描、命名、调用媒体引擎和结果校验。
- [验证记录](TESTS.md)列出本机实测条件和范围。
- [FFmpeg 下载页](https://ffmpeg.org/download.html)列出的 [Gyan Windows 构建](https://www.gyan.dev/ffmpeg/builds/)提供 FFmpeg 与 FFprobe 9.1。恢复工具后，可在 `tools\LICENSE` 和 `tools\README.txt` 查看引擎许可与构建清单。另见[对应的 FFmpeg 源代码](https://github.com/FFmpeg/FFmpeg/commit/74e4393595)、[FFmpeg libmp3lame 文档](https://ffmpeg.org/ffmpeg-codecs.html#libmp3lame)和 [LAME 编码模式](https://timothygu.me/lame/usage.html)。
