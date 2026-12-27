# 夜航实验室 · NightLab 3.0

**让机器人举手告诉你哪轮对话需要回应，再沿着时间轴看求解器什么时候停下来。**

[下载 Windows x64 便携版](https://github.com/evolution-ZZ/NightLab/releases/latest) · [交互导览](https://www.evolutionz.com.cn/nightlab.html) · [工位大图](docs/preview.png) · [35 秒演示](https://github.com/evolution-ZZ/NightLab/releases/download/v3.0.0/NightLab-demo.mp4) · [MIT](LICENSE)

[![夜航实验室动图。雨落在城市里，紫绿流光掠过，机器人在工位上读写、执行和举手。底部并排显示两块物理盘和网络双线。](docs/nightlab.svg)](https://www.evolutionz.com.cn/nightlab.html)

*动图为精简循环，使用模拟任务、进程和硬件数据。点击画面进入项目导览。*

NightLab is a local Windows dashboard for Codex and ChatGPT. Each active conversation gets a desk. Separate docks show subagents and helper processes. Hardware graphs show CPU, GPU, memory, individual physical disks and network traffic. Follow a linked solver after the conversation ends, review events alongside 15 minutes of host metrics and check reported Codex token usage. The interface is in Simplified Chinese.

## 对话结束了，仿真还在跑吗？

下面这次模拟里，Codex 在 **22:39:34** 回复完成，关联的 Python 进程到 **22:42:56** 才退出。中间这 3 分 22 秒，切到别的工位也能继续观察它。点击任一事件，白线就会对齐当时的整机负载。图中选中的是另一轮在 22:41:54 完成的光谱汇总。

[![模拟时间轴。白色游标选中 22:41:54，CPU 为 30%，GPU 为 45%。轨道计算的对话和进程在两个不同时间结束。](docs/timeline.png)](docs/timeline.png)

1. 单击工位，按名称或 PID 选中实际运行的 MATLAB、Python 或求解器进程。宽窗口的右侧保留对话名，工位上显示进程名。
2. 按 **P** 观察进程的 CPU、工作集和 I/O。夜航用 PID、创建时间和原始进程句柄识别目标。每个主任务可关联一个进程，最多保留 32 项，含已退出的记录。移除观察不会结束进程。
3. 按 **T** 回看任务状态、首次观察到写入和进程退出的时间。进程 I/O 可包含非磁盘传输，图表记录的是整机负载。求解器是否收敛仍需查看它自己的结果。

## 3.0 的六项变化

| 功能 | 用法与判断依据 |
| --- | --- |
| 细分状态 | 识别思考、读取、写入、执行、待输入、待审批及明确的结束状态。只有通用信号时显示“处理中” |
| 机器人动作 | 读取时扫行，写入时敲键盘，待确认时举手。空位允许时，已结束的任务短暂显示勾、叹号或暂停符 |
| [跨页通知](docs/inbox.png) · N | 汇总各页待办、完成、异常和退出。子代理待办按主任务合并，点击可定位仍在工位的主任务 |
| [进程观察](docs/processes.png) · P | 即使工位已经熄灯，独立进程仍在观察栏。工作集立即可见，速率需要两次有效采样 |
| [任务时间轴](docs/timeline.png) · T | 最近 15 分钟，最多 240 条事件。点击事件，再选“仅此任务”可筛选该主任务及其子代理，曲线仍按整机统计 |
| [Token 与上下文](docs/usage.png) · U | 分开显示线程累计量、最近一次模型调用量与窗口上限。累计量可能包含重复输入。最近调用量与上限的比值仅供参考，无法精确反映压缩后剩余上下文。GPT 缺测显示横线 |

用右上角的通知按钮也可以进入这四页。滚轮或 Page Up / Page Down 翻阅记录，Esc 回到工位。历史只在内存中保留，最多留存 72 条通知。关闭后清空，启动时不重播此前的完成通知。

## 快速开始

1. 在 [Releases](https://github.com/evolution-ZZ/NightLab/releases/latest) 下载文件名以 `win-x64.zip` 结尾的便携包。解压后运行 `NightLab.exe`。需要 Windows 10/11 x64 和 .NET Framework 4.8，无需管理员权限。
2. 开启一个本地 Codex 或 ChatGPT 桌面端任务。工作台会尝试读取本机可用状态。即使没有兼容的客户端，仍可以看夜景和系统曲线。
3. **想跟随 ChatGPT 侧栏的转圈标记**，打开右上角「… → 开启读取 GPT 侧栏」。公开版默认关闭这项读取，请保持需要识别的行可见。

程序未做商业代码签名。可用 `Get-FileHash .\NightLab-3.0.0-win-x64.zip -Algorithm SHA256` 与同一发布页的 `SHA256SUMS.txt` 核对。

## 怎么读这张工作台

| 位置 | 看什么 | 需要留意 |
| --- | --- | --- |
| 青蓝、金橙工位 | Codex 与 ChatGPT 的主对话，每页六席 | Chat 和 Work 统一归入 GPT。标题前后重复时会尝试按会话标识去重 |
| 紫色机舱 | 子代理数量、昵称与所属主任务 | 悬停看列表，单击切换。子代理不占主工位 |
| 绿色机舱 | ChatGPT 辅助进程和可核验的派生进程 | 公共进程可能服务多个会话。绿色计数不能与进程表直接相加 |
| 右侧任务与进程 | 对话标题、时长、CPU 和工作集 | 放宽窗口可展开。带 `~` 的时长从本机首次观测起算 |
| 底部磁盘卡 | 每块物理盘的活动时间、读速和写速 | 同卡的盘符共享同一设备。图表范围为 0–100% |
| 底部网络图 | 绿色实线下载，蓝色虚线上传 | 两线共享刻度，汇总已连接的物理网卡 |

雨丝、流光和机器人动作提供活动反馈。流光的高度、数量与速度随机变化，具体任务数请看工位和机舱。

### 常用操作

| 操作 | 功能 |
| --- | --- |
| `F11` / `Esc` | 全屏 / 返回之前的窗口 |
| `Space` | 暂停或恢复动效，保留系统采样 |
| `←` / `→` | 切换工位页 |
| 单击空白夜景 | 隐藏或恢复工位 |
| 单击工位或右侧任务 | 关联或解除本机进程，关联只在本次运行期间保留 |
| 单击带 › 的磁盘卡片 | 切换更多物理磁盘 |
| 右键或「…」 | 置顶、隐藏名称、切换侧栏读取 |
| 「… → 复制主题码」 | 复制配色，按需在 Codex 外观设置中导入 |

## 数据从哪里来

NightLab 在本机运行，不要求登录、API 密钥或额外服务。它不上传对话、不修改客户端配置。**投屏前请使用「隐藏任务与进程名称」**。隐藏只影响展示。

- **Codex** 通过系统 SQLite 以只读方式查询最近一轮状态及父子关系。默认目录为 `%USERPROFILE%\.codex`，支持 `CODEX_HOME`。约每 4 秒检查一次近 10 分钟有更新的会话，长时间静默的任务可能漏报。活动读取器增量扫描本地会话文件，每轮每条最多 256 KiB，仅解析结构化的状态、请求标识和用量字段。正文、命令参数与工具输出不进入面板。最近动作超过 30 秒后回退为通用活动，待确认根据请求及返回事件判断。短暂状态可能落在两次采样之间。
- **ChatGPT** 合并本机同步目录和桌面事件。可选的 Windows 辅助功能读取会核对侧栏标题和处理状态，不会点击或切换对话。侧栏折叠、标题重复、同步延迟或客户端格式变化都可能影响结果。侧栏连续两次停止转圈且同一行仍在时只记“活动结束”。信号丢失不会判为成功。
- **进程与硬件** 使用本机进程名、PID、父子关系、工作集及部分程序路径判断归属。GPU 取首张受支持的 NVIDIA 显卡。物理盘活动率取 100% 减空闲率。缺少有效样本时显示横线。
- **采样与动画分开**。系统图表约每两秒刷新，保留最近两分钟。前台绘制目标 60 帧/秒，失焦但可见时为 30 帧/秒。打开中心页时停止城市动画。最小化会暂停绘制和常规采样，仅在关联进程仍在运行时约每 6 秒检查它们。还原后曲线不会跨越缺测时段。实际帧率取决于窗口大小和负载。

<details>
<summary><strong>对话没有入座、指标为空，怎么排查？</strong></summary>

- 悬停顶部 Codex / GPT 计数，检查数据来源是否可读。GPT「未检出」表示本机没有明确活动信号，云端任务仍可能在运行。
- 使用 ChatGPT 桌面端时，展开聊天历史并确认目标行正在转圈。公开版每次启动后需主动开启侧栏读取。新对话标题尚未同步时请稍候。
- 启动或还原窗口后，速率需要两次有效采样。GPU 为空时请核对显卡型号与驱动支持。工作台不会自动安装驱动。
- 讨论问题时请提供系统版本、客户端版本、复现步骤和已遮名的截图。请勿上传本机数据库、客户端日志或包含会话标题的原始截图。

</details>

## 开发与构建

应用使用 C# 和 Windows Forms。[`build.ps1`](build.ps1) 是构建入口，默认只编译 `src/` 下的应用代码，生成 `bin/NightLab.exe`。

| 目录 | 内容 |
| --- | --- |
| [`src/`](src/) | 应用入口、任务与进程采样、时间轴和界面绘制 |
| [`tests/`](tests/) | 离线测试、动效测试与本机磁盘采样检查 |
| [`assets/`](assets/) | 编译时嵌入的城市背景、图标、主题及素材生成脚本 |
| [`docs/`](docs/) | 使用说明引用的截图和动画 |
| [`tools/`](tools/) | 使用模拟数据导出演示视频的工具 |

Windows x64、PowerShell 7 和 .NET Framework 4.8 即可。默认构建仅编译，不启动监控，无需 NuGet 或 Python。

```powershell
git clone https://github.com/evolution-ZZ/NightLab.git
Set-Location NightLab
pwsh -File ./build.ps1
./bin/NightLab.exe
```

| 可选命令 | 用途 |
| --- | --- |
| `pwsh -File ./build.ps1 -Test -Preview` | 离线验证会话、动作、用量、进程生命周期和跨页提醒，在 bin 生成模拟预览图 |
| `pwsh -File ./build.ps1 -MotionTest` | 验证流光密度、暂停稳定性和本机绘制节奏 |
| `pwsh -File ./tests/check-disks.ps1` | 使用本机计数器检查六次采样，验证暂停后首次采样不会沿用旧速率 |
| `pwsh -File ./build.ps1 -FFmpeg <ffmpeg.exe 路径>` | 用支持 libx264 的本机 FFmpeg 导出模拟演示 |
| `./bin/NightLab.exe --maximized` | 最大化启动 |

从 [工位合并](src/SeatMerge.cs)、[物理磁盘与网络采样](src/Hardware.cs)、[像素角色](src/Studio.cs) 或 [流光调度](src/Flight.cs) 开始阅读源码。[像素城市](assets/city.py)与[图标](assets/icon.py)已预生成，重新生成才需要 Python、Pillow、NumPy 和本机微软雅黑粗体。

## 开源许可

[MIT License](LICENSE) · Copyright (c) 2026 evolution-ZZ

本项目独立开发，与 OpenAI 无隶属关系。
