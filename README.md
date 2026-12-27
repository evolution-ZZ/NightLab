# 夜航实验室 · NightLab

**在一张像素夜景里，看见正在工作的 AI 对话和电脑负载。**

[下载 Windows x64 便携版](https://github.com/evolution-ZZ/NightLab/releases/latest) · [观看 35 秒演示](https://github.com/evolution-ZZ/NightLab/releases/download/v2.5.0/NightLab-demo.mp4) · [项目手记](https://www.evolutionz.com.cn/nightlab.html)

![夜航实验室演示，六个工位、两个无人机舱和六张实时性能图](docs/preview.png)

*预览和演示使用模拟任务、进程与系统数据。软件界面为简体中文。*

NightLab is a local Windows dashboard for Codex and ChatGPT. A pixel-art city shows active conversations, subagents, process groups and live hardware graphs. This is an independent project with no cloud service or account sign-in of its own.

## 从哪里看起

- **六个工位**。青蓝色机器人代表 Codex，金橙色代表 ChatGPT 的 Chat 和 Work。一个主对话占一个座位，标题较长时可以悬停查看。超过六个任务可以翻页。
- **两个无人机舱**。紫色显示子代理及所属主任务，绿色显示 ChatGPT 辅助和派生进程。同一进程可能服务多个对话。夜空里流光的数量和速度用于装饰，准确计数看机舱。
- **机器负载**。CPU、首张受支持的 NVIDIA GPU、内存和物理磁盘独立显示。一块磁盘即使有多个盘符，也只画一条活动时间曲线。网络下载为绿色实线，上传为蓝色虚线，共用刻度。

## 启动和操作

在 Windows 10/11 x64 上解压发布包，直接运行 `NightLab.exe`。需要 .NET Framework 4.8。程序未做商业代码签名，无需管理员权限。夜景与系统监控可独立运行。对话工位需要相应桌面客户端在本机提供兼容的状态数据。

| 操作 | 功能 |
| --- | --- |
| F11 / Esc | 进入全屏 / 返回原窗口 |
| 空格 | 暂停画面，保留系统采样 |
| 单击夜景空白处 | 切换工位和城市全景 |
| ← / → | 切换工位页 |
| 单击工位或任务行 | 按名称或 PID 手动关联本机进程，关联仅在本次运行中保留 |
| 悬停无人机舱 | 查看子代理或进程详情 |
| 单击标有 › 的磁盘卡片 | 切换更多物理磁盘 |
| 右键或「…」 | 窗口置顶、隐藏名称、开启或暂停 GPT 侧栏读取 |
| 复制主题码 | 将可选配色复制到剪贴板，按需在 Codex 外观设置中导入 |

窗口前台目标 60 帧/秒，失焦但可见时目标 30 帧/秒。系统图表约每两秒采样一次，保留最近两分钟。最小化会暂停采样和绘制，还原后重新累计。实际帧率会随分辨率和负载变化。

## 识别范围与隐私

程序在本机用只读方式查询兼容的 Codex 会话状态库、ChatGPT 同步目录和客户端活动事件，使用会话标题、标识符和时间匹配运行状态。Codex 默认从 `%USERPROFILE%\.codex` 读取，也支持 `CODEX_HOME`。不调用模型接口，不需要令牌，不上传对话，不修改客户端配置。

**公开版默认关闭 GPT 侧栏读取。** 在「…」中开启后，程序会通过 Windows 辅助功能读取 ChatGPT 桌面端侧栏可见行的标题与处理状态，结合本机目录排除 Codex 任务。不会点击对话。侧栏折叠、同名对话、静默任务、同步延迟和客户端更新均可能导致漏报或延迟。没有检测到活动时，云端任务仍可能在运行。

进程统计会使用本机进程名、PID、父子关系、工作集及部分程序路径判断归属。磁盘按 Windows 的物理磁盘实例分别统计，活动率取 100% 减空闲率。网络合计已连接物理网卡，跳过虚拟接口。百分比和速度需要有效样本，暂不可用时显示横线。分享屏幕前可先隐藏任务和进程名称。

## 从源码构建

在 Windows x64 的 PowerShell 7 中进入仓库根目录。默认构建只编译，不会启动监控。

```powershell
pwsh -File ./build.ps1
./bin/NightLab.exe
```

| 可选命令 | 用途 |
| --- | --- |
| `pwsh -File ./build.ps1 -Test -Preview` | 用临时合成数据库测试会话合并，并在 bin 生成模拟预览图 |
| `pwsh -File ./build.ps1 -MotionTest` | 测试流光密度、暂停稳定性和本机绘制节奏 |
| `pwsh -File ./src/check-disks.ps1` | 读取本机实际磁盘计数器，检查四次采样 |
| `pwsh -File ./build.ps1 -FFmpeg <ffmpeg.exe 路径>` | 用支持 libx264 的本机 FFmpeg 导出模拟演示 |
| `./bin/NightLab.exe --maximized` | 以最大化窗口启动 |

`src/` 包含 C# 绘制、调度、状态读取与测试。`assets/` 包含像素城市、图标和可选主题。编译使用系统自带的 .NET Framework 编译器，无需 NuGet、Python 或 FFmpeg。重新生成原画才需要 Python、Pillow、NumPy 和本机微软雅黑粗体。

本项目独立开发，与 OpenAI 无隶属关系。
