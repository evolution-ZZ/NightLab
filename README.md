# 夜航实验室 · NightLab

**把正在运行的 Codex、ChatGPT 对话和 Windows 性能曲线放在同一张像素工作台上。**

[下载 Windows x64 便携版](https://github.com/evolution-ZZ/NightLab/releases/latest) · [交互导览](https://www.evolutionz.com.cn/nightlab.html) · [静态大图](docs/preview.png) · [35 秒演示](https://github.com/evolution-ZZ/NightLab/releases/download/v2.5.0/NightLab-demo.mp4)

[![夜航实验室动图。雨落在城市里，紫绿流光掠过，五个机器人在工位上打字。底部并排显示两块物理盘和网络双线。](docs/nightlab.svg)](https://www.evolutionz.com.cn/nightlab.html)

*动图为精简循环，使用模拟任务、进程和硬件数据。点击画面进入项目导览。*

NightLab is a local Windows dashboard for Codex and ChatGPT. Each active conversation gets a desk. Separate docks show subagents and helper processes. Hardware graphs show CPU, GPU, memory, individual physical disks and network traffic. The interface is in Simplified Chinese.

## 先看一个例子

让 Codex 启动一批仿真，再让 ChatGPT 帮忙核对实验记录。桌面客户端可能有十几个进程，夜航只给这两个主对话安排座位。

1. 青蓝工位显示 Codex 任务名，金橙工位显示 ChatGPT 标题。Codex 派出的子代理进入紫色机舱。
2. 如果想盯着仿真程序，单击青蓝工位，按进程名或 PID 选中它。桌牌显示进程名，宽窗口右侧仍保留对话标题。
3. 观察磁盘活动时间和网络双线。它们显示整块设备或整机的负载。手动关联只改变标签，不能将整机用量归因到一个对话。

**工位熄灯只表示没有继续检测到这轮对话的活动。** 独立启动的程序可能还在运行。确认仿真是否结束，请检查求解器的退出状态和输出文件。

## 快速开始

1. 在 [Releases](https://github.com/evolution-ZZ/NightLab/releases/latest) 下载文件名以 `win-x64.zip` 结尾的便携包。解压后运行 `NightLab.exe`。需要 Windows 10/11 x64 和 .NET Framework 4.8，无需管理员权限。
2. 开启一个本地 Codex 或 ChatGPT 桌面端任务。工作台会尝试读取本机可用状态。即使没有兼容的客户端，仍可以看夜景和系统曲线。
3. **想跟随 ChatGPT 侧栏的转圈标记**，打开右上角「… → 开启读取 GPT 侧栏」。公开版默认关闭这项读取，请保持需要识别的行可见。

程序未做商业代码签名。可用 `Get-FileHash .\NightLab-2.5.0-win-x64.zip -Algorithm SHA256` 与同一发布页的 `SHA256SUMS.txt` 核对。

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
| 复制主题码 | 复制配色，按需在 Codex 外观设置中导入 |

## 数据从哪里来

NightLab 在本机运行，不要求登录、API 密钥或额外服务。它不上传对话、不修改客户端配置。**投屏前请使用「隐藏任务与进程名称」**。隐藏只影响展示。

- **Codex** 通过系统 SQLite 以只读方式查询最近一轮状态及父子关系。默认目录为 `%USERPROFILE%\.codex`，支持 `CODEX_HOME`。长时间静默的任务可能漏报，等待审批的任务可能仍显示为进行中。
- **ChatGPT** 合并本机同步目录和桌面事件。可选的 Windows 辅助功能读取会核对侧栏标题和处理状态，不会点击或切换对话。侧栏折叠、标题重复、同步延迟或客户端格式变化都可能影响结果。
- **进程与硬件** 使用本机进程名、PID、父子关系、工作集及部分程序路径判断归属。GPU 取首张受支持的 NVIDIA 显卡。物理盘活动率取 100% 减空闲率。缺少有效样本时显示横线。
- **采样与动画分开**。系统图表约每两秒刷新，保留最近两分钟。前台绘制目标 60 帧/秒，失焦但可见时为 30 帧/秒。最小化会暂停采样和绘制，恢复后重新累计。实际帧率取决于窗口大小和负载。

<details>
<summary><strong>对话没有入座、指标为空，怎么排查？</strong></summary>

- 悬停顶部 Codex / GPT 计数，检查数据来源是否可读。GPT「未检出」表示本机没有明确活动信号，云端任务仍可能在运行。
- 使用 ChatGPT 桌面端时，展开聊天历史并确认目标行正在转圈。公开版每次启动后需主动开启侧栏读取。新对话标题尚未同步时请稍候。
- 启动或还原窗口后，速率需要两次有效采样。GPU 为空时请核对显卡型号与驱动支持。工作台不会自动安装驱动。
- 讨论问题时请提供系统版本、客户端版本、复现步骤和已遮名的截图。请勿上传本机数据库、客户端日志或包含会话标题的原始截图。

</details>

## 构建与验证

Windows x64、PowerShell 7 和 .NET Framework 4.8 即可。默认构建仅编译，不启动监控，无需 NuGet 或 Python。

```powershell
git clone https://github.com/evolution-ZZ/NightLab.git
Set-Location NightLab
pwsh -File ./build.ps1
./bin/NightLab.exe
```

| 可选命令 | 用途 |
| --- | --- |
| `pwsh -File ./build.ps1 -Test -Preview` | 用合成数据库测试会话合并，在 bin 生成模拟预览图 |
| `pwsh -File ./build.ps1 -MotionTest` | 验证流光密度、暂停稳定性和本机绘制节奏 |
| `pwsh -File ./src/check-disks.ps1` | 使用本机物理磁盘计数器检查四次采样 |
| `pwsh -File ./build.ps1 -FFmpeg <ffmpeg.exe 路径>` | 用支持 libx264 的本机 FFmpeg 导出模拟演示 |
| `./bin/NightLab.exe --maximized` | 最大化启动 |

从 [工位合并](src/SeatMerge.cs)、[物理磁盘与网络采样](src/Hardware.cs)、[像素角色](src/Studio.cs) 或 [流光调度](src/Flight.cs) 开始阅读源码。[像素城市](assets/city.py)与[图标](assets/icon.py)已预生成，重新生成才需要 Python、Pillow、NumPy 和本机微软雅黑粗体。

本项目独立开发，与 OpenAI 无隶属关系。
