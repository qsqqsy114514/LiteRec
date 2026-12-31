# 轻录 LiteRec

一个**轻量、高画质、高帧率**的 Windows 屏幕录制小工具。界面只保留录屏真正用得到的选项，没有滤镜、剪辑、直播推流之类的附加功能。

录制内核直接使用开源项目 [ScreenRecorderLib](https://github.com/sskodje/ScreenRecorderLib)（Windows Graphics Capture + Media Foundation 硬件编码），本项目负责界面、配置、热键、托盘、框选区域和录制状态管理。

---

## 快速开始

**直接运行（已编译好）：**

```
D:\轻录录屏\bin\x64\Release\net8.0-windows\LiteRec.exe
```

双击 `LiteRec.exe` 即可，不需要额外安装 FFmpeg 或运行库（前提是系统已装 Visual C++ 2015–2022 x64 运行时，绝大多数电脑都有）。

**三步录屏：**

1. 打开 `LiteRec.exe`，选择帧率 / 画质 / 是否录系统声音、麦克风（默认 60 fps、高清、两者都开）。
2. 按 **F9**（任何界面都有效）或点「开始录制」——主窗口会自动隐藏，屏幕顶部出现一条悬浮控制条（显示计时，可点停止）。
3. 再按 **F9** 或点悬浮条上的停止按钮。视频自动保存到 `C:\Users\<用户名>\Videos\LiteRec\`，文件名形如 `LiteRec_2026-12-31_21-29-38.mp4`，界面下方会出现「打开视频 / 打开文件夹」横幅。

---

## 功能说明

| 功能 | 说明 |
|---|---|
| 录制对象 | 整屏，或在全屏遮罩上拖动框选任意矩形区域；多显示器时可选具体显示器 |
| 帧率 | 30 / 60 / 90 / 120 / 144 fps，固定帧率输出 |
| 画质 | 三档预设：标准（质量 65，体积更小）/ 高清（80，推荐）/ 极致（90，保留最多细节）。质量模式编码，码率随画面自动变化 |
| 音频 | 系统声音（回环采集，录电脑正在播放的声音）+ 麦克风，可分别开关；无设备时自动收起；AAC 192 kbps 立体声 |
| 热键 | `F9` 全局开始 / 停止（`MOD_NOREPEAT` 防止长按连触发）；若被其它程序占用，界面会提示，此时仍可用按钮或托盘菜单 |
| 悬浮控制条 | 录制期间置顶显示计时和停止按钮，带「从捕获中排除」标记（Win10 2004+ 生效），不会录进视频 |
| 托盘 | 录制时托盘图标实时显示计时，右键可开始 / 停止 / 退出 |
| 输出 | H.264 High Profile + AAC，MP4（fast-start，录完即可播放、拖动）；单文件最大约 12 Mbps 上限仅作兜底 |
| 记忆设置 | 帧率、画质、音频开关、录制区域、输出目录、上次文件全部保存在设置文件里，下次打开自动恢复 |
| 编码 | 优先硬件编码（NVENC / QSV / AMF），不可用时由 Media Foundation 自动回退软件编码 |

---

## 技术原理

```
Windows Graphics Capture (GPU 抓帧, 含鼠标指针)
        │
        ▼
Media Foundation H.264 编码器（质量模式, 固定帧率, 优先硬件 MFT）
        │
        ├── WASAPI Loopback（系统声）──┐
        └── 麦克风采集 ───────────────┴──► AAC 192k 立体声
        │
        ▼
MP4 封装（fast-start）──► C:\Users\<用户名>\Videos\LiteRec\LiteRec_yyyy-MM-dd_HH-mm-ss.mp4
```

- 捕获与编码都在 GPU / 系统媒体管线里完成，C# 侧只负责参数与状态，CPU 占用低。
- 框选区域是把选区换算成所选显示器坐标系里的 `SourceRect`，交给 WGC 直接裁切输出，不是录完再裁剪。

---

## 实测数据（本机验证）

| 项目 | 结果 |
|---|---|
| 输出分辨率 / 帧率 | 1920×1080，60 fps（`h264 (High) yuv420p`，60 tbr） |
| 音频轨 | `aac 48000 Hz stereo 192 kb/s` |
| 27.8 秒测试文件 | 约 3.5 MB（画面较静止时约 835 kb/s；动态画面按质量模式自动升高） |
| 完整性 | FFmpeg 全量解码无报错，帧时间戳连续，可正常播放 |
| 其它组合 | 整屏、自定义区域、120 fps、画质 95 均逐个录制并验证过 |

---

## 从源码构建

环境要求：

- Windows 10 1903 及以上（Windows Graphics Capture 需要）
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（含 Windows Desktop 运行时）
- Visual C++ 2015–2022 x64 运行时（ScreenRecorderLib 原生库依赖）

```powershell
cd D:\轻录录屏
dotnet build -c Release
# 产物: bin\x64\Release\net8.0-windows\LiteRec.exe
```

项目只引用一个 NuGet 包：`ScreenRecorderLib 7.0.1`（MIT 许可），首次构建需要联网还原。

---

## 配置与日志

| 路径 | 作用 |
|---|---|
| `%LOCALAPPDATA%\LiteRec\settings.json` | 用户设置（帧率、画质档位、音频开关、输出目录、显示器、区域、上次文件） |
| `%LOCALAPPDATA%\LiteRec\lasterun.log` | 调试日志，仅当环境变量 `LITEREC_DEBUG=1` 时生成 |
| `%LOCALAPPDATA%\LiteRec\crash.log` | 未处理异常记录 |

`settings.json` 字段：

```jsonc
{
  "Fps": 60,                       // 30 / 60 / 90 / 120 / 144
  "QualityPreset": 1,              // 0=标准(65) 1=高清(80) 2=极致(90)
  "RecordSystemAudio": true,
  "RecordMicrophone": true,
  "OutputFolder": "C:\\Users\\Qu\\Videos\\LiteRec",
  "MonitorDevice": "\\\\.\\DISPLAY1",
  "RegionMode": false,             // true=只录下面这个矩形
  "RegionX": 0, "RegionY": 0, "RegionWidth": 0, "RegionHeight": 0,
  "RegionMonitor": "\\\\.\\DISPLAY1",
  "LastFile": ""                   // 上次成功录制的文件，用于界面横幅
}
```

排错：设置 `LITEREC_DEBUG=1` 后启动再录一次，把 `lasterun.log` 里 `encoder / mft / fail` 关键行拿出来即可定位编码器问题。

---

## 常见问题

- **按 F9 没反应**：热键被别的软件占用，界面和托盘提示里会写明；直接用按钮或托盘右键「开始录制」。
- **录出来是黑屏 / 只有声音**：多为显卡驱动或硬件编码器异常。先更新显卡驱动；程序已设置硬件编码不可用时自动回退软件编码。全屏独占的某些游戏（D3D 独占模式）本身无法被 WGC 捕获，请改成「无边框窗口」模式。
- **找不到视频**：默认在 `视频\LiteRec`（即 `Videos\LiteRec`），界面录制完成后有横幅可直接打开；输出目录可在主界面「更改…」里改。
- **120 / 144 fps 实际帧率偏低**：录制帧率不会超过显示器刷新率与编码器能力；144 Hz 屏建议确认显卡支持对应分辨率的硬编能力。
- **悬浮条会不会录进去**：程序已给悬浮条加系统级「排除捕获」标记，Win10 2004 及以上不会入镜；更老的系统上若仍被录到，可在录制期间用 F9 或托盘右键停止，不依赖悬浮条。
- **想调整默认值**：直接改 `settings.json`，或改 `App\RecorderConfig.cs` 里的 `RecordingChoices` 常量后重新构建。

---

## 项目结构

```
轻录录屏/
├─ LiteRec.csproj                项目文件（.NET 8 WinForms, x64, ScreenRecorderLib 7.0.1）
├─ Program.cs                    入口，全局异常兜底
├─ App/
│  ├─ AppSettings.cs             设置读写（settings.json）
│  ├─ RecorderConfig.cs          帧率/画质档位常量与单次录制参数
│  ├─ RecordingEngine.cs         ScreenRecorderLib 封装（WGC + H264 质量模式 + 音频）
│  ├─ NativeMethods.cs           P/Invoke（RegisterHotKey、SetWindowDisplayAffinity 等）
│  ├─ Theme.cs / AppIcons.cs     配色与图标
├─ Controls/                     自绘控件（分段选择、下拉、开关、按钮、卡片、横幅）
├─ Forms/
│  ├─ MainForm.cs                主窗口：选项、状态机、F9 热键、托盘、输出命名
│  ├─ RegionSelectorForm.cs      全屏框选遮罩（多显示器缩放感知）
│  └─ RecordingBarForm.cs        录制悬浮控制条（计时 + 停止，排除出捕获）
├─ Assets/                       应用图标 / 悬浮条图标
└─ bin/x64/Release/net8.0-windows/   已编译好的可执行文件
```

源码约 3900 行 C#。

---

## 已知限制

- 仅 Windows 10 1903+ x64，不支持 Windows 7/8。
- 仅输出 MP4（H.264 + AAC），不含 GIF / 单独音轨 / 摄像头画中画。
- 录制中不可切帧率 / 画质，需先停止。
- 同一时间只支持一个录制任务。

## 许可

MIT License。录制内核为第三方开源库 [ScreenRecorderLib](https://github.com/sskodje/ScreenRecorderLib)（MIT）。
