# NightLab 3.1.1 · 夜航实验室

[简体中文](README.md) · English

**Which chat needs my input? Is the simulation still running after the AI has replied?** NightLab is a local Windows dashboard for Codex and ChatGPT. A robot raises its hand when a conversation needs attention. A shared timeline shows when the conversation ended, when a linked process exited, and what the computer was doing at the time. You can minimize NightLab to the system tray and choose which events trigger desktop notifications.

[Build 3.1.1 from source](#build-from-source) · [Published releases](https://github.com/evolution-ZZ/NightLab/releases/latest) · [Interactive tour](https://www.evolutionz.com.cn/nightlab.html) · [Full dashboard](docs/preview.png) · [35-second video of 3.0](https://github.com/evolution-ZZ/NightLab/releases/download/v3.0.0/NightLab-demo.mp4) · [MIT](LICENSE)

[![NightLab's pixel-art city at night. Robots read, type, run commands and raise their hands at individual desks. Disk and network graphs appear below.](docs/nightlab.svg)](https://www.evolutionz.com.cn/nightlab.html)

*This guide covers the 3.1.1 source on `main`. The application interface is in Simplified Chinese. The animation, screenshots and video show version 3.0 with simulated data. Check the release notes for the features in each downloadable build.*

## Quick start

NightLab runs on Windows 10 or 11 x64 with .NET Framework 4.8. You can run it without administrator privileges.

1. To try notification categories in 3.1.1, [build from source](#build-from-source) and run `bin/NightLab.exe`. For a portable build, choose a version on the [Releases page](https://github.com/evolution-ZZ/NightLab/releases), extract the archive ending in `win-x64.zip`, and run `NightLab.exe`.
2. Start a task in Codex or the ChatGPT desktop app on the same computer. NightLab looks for local activity signals. The city and system graphs also work without a compatible client.
3. To track spinning indicators in the ChatGPT sidebar, open **… → 开启读取 GPT 侧栏** (Enable GPT sidebar reading). Keep the relevant rows visible in the sidebar. The public build starts with this option off each time.

NightLab is unsigned. If a release includes `SHA256SUMS.txt`, compare your download's SHA-256 hash with the entry for that file in the same release. For example, run `Get-FileHash .\NightLab-3.0.0-win-x64.zip -Algorithm SHA256` for the 3.0.0 archive.

## System tray and desktop notifications

**Minimize to keep NightLab in the system tray. Click × to quit.** Click the tray icon or launch NightLab again to restore the existing window.

| Action | What it does |
| --- | --- |
| Open **…** in the main window | Send NightLab to the tray, toggle background monitoring and desktop notifications, or choose notification categories |
| Hover over the tray icon | Check monitoring status and the counts of pending requests and unread notifications |
| Right-click the tray icon | Restore the window, open the notification center, change monitoring and notification settings, or quit |
| Click a Windows notification | Open NightLab's notification center (`N`) to see which tasks need attention |

The **background monitoring** (后台监控) and **desktop notifications** (桌面通知) switches both start enabled. Changes to these two switches last until you quit.

- **In the tray**, NightLab checks tasks, linked processes and system metrics about every four seconds and keeps the timeline up to date. It stops drawing the window and skips scanning the full process list. If you enabled GPT sidebar reading, it stays active in the background.
- **With background monitoring off**, minimizing pauses regular sampling, including sidebar reads and checks on linked processes. To keep recording the timeline quietly, leave monitoring on and turn off desktop notifications.
- NightLab shows Windows notification balloons for selected events **only when the window is unfocused or in the tray**. It groups related alerts, suppresses duplicates and skips old events on the first sample.
- Balloons omit conversation titles, process names and PIDs. Windows notification settings or Do Not Disturb may suppress them. Press `N` in NightLab to check the in-app notification center.

### Choose notification categories

Open **…** in the main window or right-click the tray icon. Under **通知类别** (Notification categories), check individual events or select **恢复默认** (Restore defaults). These choices affect only desktop alerts. The notification center (`N`), counts and timeline follow the same rules as before.

| Initial setting | Categories |
| --- | --- |
| On | Task failed, linked process exited, all tasks completed |
| Off | Individual task completed, approval requested, input requested, task interrupted, GPT activity ended |

**When does “All tasks completed” appear?** At least two main tasks must have run at the same time. All main tasks and subagents must explicitly report success, and all linked processes must exit. NightLab then waits for two consecutive valid samples confirming no activity. Failures, interruptions, a stopped sidebar spinner and signal loss do not count as success. A process exit alone cannot confirm that the calculation succeeded.

NightLab saves only a numeric value for the selected categories in `%LOCALAPPDATA%\NightLab\notification-categories.txt`. If the file cannot be saved, changes last until you quit.

## A conversation can finish before its solver exits

In this example, Codex finished replying at **22:39:34**. The linked Python process exited at **22:42:56**, 3 minutes and 22 seconds later. You can keep watching a process while you work at another desk. The white cursor in the screenshot marks a separate event at 22:41:54 and shows the system load at that moment.

[![Simulated timeline. The selected event at 22:41:54 shows 30% CPU and 45% GPU usage. The orbital calculation and its process finish at different times.](docs/timeline.png)](docs/timeline.png)

1. Click a desk and choose a running MATLAB, Python or solver process by name or PID. On a wide window the desk shows the process name and the right panel keeps the conversation title.
2. Press **P** to watch CPU usage, working set and I/O. NightLab identifies a process by PID, creation time and the original process handle. You can link one process per main task and keep up to 32 entries, including exited processes. Removing a watch leaves the process running.
3. Press **T** to compare task states, the first observed write and the process exit. Process I/O can include transfers outside the disk. The graphs show system-wide activity. Check the solver's own output to confirm convergence.

## Task states and views

A desk can show thinking, reading, writing, running a command, waiting for input or approval, and explicit outcomes. A generic activity signal appears as **处理中** (Processing). Robots scan lines as they read, type as they write and raise a hand when a response is needed. When space allows, finished tasks briefly show a check mark, an exclamation mark or a pause symbol.

| Shortcut | View | What to look for |
| --- | --- | --- |
| `N` | [Notifications · 通知中心](docs/inbox.png) | Requests, completions, failures and process exits across all desk pages. Requests from subagents are grouped under the main task. Click a notification to jump to its desk if still active. |
| `P` | [Process watches · 进程观察](docs/processes.png) | Linked processes remain visible after their desks clear. Working set is available immediately. Rates need two valid samples. |
| `T` | [Timeline · 时间轴](docs/timeline.png) | Up to 240 events from the last 15 minutes. Click an event, then **仅此任务** (Only this task) to filter by main task and subagents. The graphs still cover the whole computer. |
| `U` | [Usage · 用量](docs/usage.png) | Thread token total, most recent model call and context window limit. Totals can count repeated inputs. The ratio of the last call to the window limit cannot tell you exactly how much context remains after compaction. A dash indicates missing data, including unavailable GPT usage. |

The notification button at the top right also opens these views. Scroll or use Page Up and Page Down to browse. Press Esc to return to the desks. NightLab keeps its history in memory, including up to 72 notifications. Minimizing keeps that history. Quitting clears it.

## Reading the dashboard

| Area | What it shows |
| --- | --- |
| Cyan and amber desks | Main Codex and ChatGPT conversations, six per page. Chat and Work both appear as GPT. NightLab uses conversation IDs to reconcile duplicate signals when possible. |
| Purple dock | Subagents, their names and parent tasks. Hover for the list or click to cycle. Subagents have their own space. |
| Green dock | ChatGPT helpers and verified child processes. Several conversations may share a process. Some of these processes also appear in the process table, so adding the counts would double-count them. |
| Right panel | Widen the window to see conversation titles, duration, CPU usage and working set. A duration marked `~` starts when NightLab first observed the activity. |
| Disk cards | Active time and read/write rates per physical disk. Drive letters on the same card share a device. The graph spans 0–100%. |
| Network graph | Solid green for downloads and dashed blue for uploads. The lines share a scale and combine connected physical adapters. |

Use the desks and docks for counts. The light trails vary randomly in number, speed and height.

### Controls

| Action | Result |
| --- | --- |
| `F11` / `Esc` | Enter full screen or return to the previous window |
| `Space` | Pause or resume animation while sampling continues |
| `←` / `→` | Change desk pages |
| Click an empty area of the city | Hide or show desks |
| Click a desk or task in the right panel | Link or unlink a local process for this run |
| Click a disk card marked › | Cycle through additional physical disks |
| Right-click or open **…** | Pin the window, hide names or toggle sidebar reading |
| **… → 复制主题码** | Copy the theme code for optional import in Codex appearance settings |

## Data sources and privacy

NightLab runs locally without a login, API key or additional service. It does not upload conversations or change client settings. **Before sharing your screen, select 隐藏任务与进程名称** (Hide task and process names). This masks the display while local sampling continues.

- **Codex.** NightLab uses Windows SQLite in read-only mode to check recent turns and parent–child relationships. The default directory is `%USERPROFILE%\.codex`. NightLab also honors `CODEX_HOME`. About every four seconds, it checks conversations updated in the past ten minutes. Long silent tasks may drop out of view. The incremental session reader scans up to 256 KiB per turn per pass for structured state, request IDs and usage. Message bodies, command arguments and tool output stay out of the dashboard. After 30 seconds without a new action, the display falls back to a generic activity state. Requests and responses determine pending approvals or input. Brief changes can fall between samples.
- **ChatGPT.** NightLab combines the local sync catalog with desktop events. Optional Windows accessibility reads match sidebar titles and activity indicators without clicking or switching conversations. Collapsed rows, duplicate titles, sync delays and client format changes can affect detection. If the same row remains visible without its spinner for two consecutive reads, NightLab records **活动结束** (Activity ended). Signal loss alone never counts as success.
- **Processes and hardware.** NightLab uses process names, PIDs, parent relationships, working sets and some executable paths to identify process groups. GPU usage comes from the first supported NVIDIA GPU. Physical disk activity is 100% minus idle time. A dash means a valid sample is missing.
- **Sampling and animation.** While the window is visible, the bottom graphs update roughly every two seconds and show about two minutes of data. The animation targets 60 fps in focus and 30 fps when visible but unfocused. Opening notifications, process watches, the timeline or usage pauses the city animation. Sending the window to the tray stops rendering. Actual frame rates depend on window size and system load.

<details>
<summary><strong>Why is a desk or metric missing?</strong></summary>

- Hover over the Codex and GPT counters to check local signals. **未检出** (No activity detected) means NightLab has no clear local signal. A cloud task may still be running.
- For sidebar detection, enable GPT sidebar reading after each launch, expand the desktop app's chat history and make sure the row and spinner are visible. New titles can take time to sync.
- Rates need two valid samples after startup or a pause in sampling. For missing GPU metrics, check the GPU model and driver support. NightLab does not install drivers.
- When reporting an issue, include Windows and client versions, steps to reproduce and a screenshot with names hidden. Keep local databases, client logs and unredacted screenshots private.

</details>

## Build from source

NightLab uses C# and Windows Forms. On Windows x64, use PowerShell 7 and .NET Framework 4.8. The default [build script](build.ps1) only compiles the application in `src/` to `bin/NightLab.exe`. It does not start monitoring. Building requires neither NuGet nor Python.

```powershell
git clone https://github.com/evolution-ZZ/NightLab.git
Set-Location NightLab
pwsh -File ./build.ps1
./bin/NightLab.exe
```

| Optional command | Purpose |
| --- | --- |
| `pwsh -File ./build.ps1 -Test -Preview` | Run offline checks for conversations, activity, usage, process lifecycles and notifications. Generate simulated previews in `bin/`. |
| `pwsh -File ./build.ps1 -MotionTest` | Check light-trail density, pause stability and local frame timing. |
| `pwsh -File ./tests/check-disks.ps1` | Take six samples with local counters and verify that the first sample after a reset does not reuse old rates. |
| `pwsh -File ./build.ps1 -FFmpeg <path-to-ffmpeg.exe>` | Export a simulated demo with a local FFmpeg build that supports libx264. |
| `./bin/NightLab.exe --maximized` | Launch maximized. |

| Directory | Contents |
| --- | --- |
| [`src/`](src/) | Application entry point, task and process sampling, timeline and rendering |
| [`tests/`](tests/) | Offline checks, animation tests and a local disk sampling check |
| [`assets/`](assets/) | Embedded city background, icon, theme and artwork generators |
| [`docs/`](docs/) | Screenshots and animation used in the guides |
| [`tools/`](tools/) | Demo video exporter with synthetic data |

For a closer look at the implementation, start with [merging activity signals](src/SeatMerge.cs), [disk and network sampling](src/Hardware.cs), [pixel characters](src/Studio.cs) or [light trails](src/Flight.cs). The [city](assets/city.py) and [icon](assets/icon.py) are already rendered. Regenerating them requires Python, Pillow, NumPy and Microsoft YaHei Bold.

## License

[MIT License](LICENSE) · Copyright (c) 2026 evolution-ZZ

NightLab is an independent project with no affiliation with OpenAI.
