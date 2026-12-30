# DeskRelay

一个轻量的 Windows 双账号启动器。两个 ChatGPT 窗口可以并排使用，各自保留登录状态。启动完成后 DeskRelay 自动退出。

[下载 Windows x64 版](https://github.com/leechenci123-cmyk/DeskRelay/releases/latest) · [English](#english) · [故障排查](#故障排查)

<img src="docs/panel.png" width="490" alt="DeskRelay 主副账号面板，分别提供打开 ChatGPT 和 Skydive 的按钮">

## 第一次使用

1. 在 Windows 11 x64 上安装并运行带 Codex 的 ChatGPT 桌面应用，登录主账号。此工具面向 Windows 应用包 `OpenAI.Codex_2p2nqsd0c76g0`，不支持 ChatGPT Classic。
2. 下载发布页的 `DeskRelay.exe`，打开后点击「安装到本机」。安装到当前用户，无需管理员权限。发布文件未签名，可自行编译或核对 SHA-256。
3. 点击「副账号」一行的「打开 ChatGPT」，在新窗口登录第二个账号。首次使用请核对两边的账号。已有的 `%USERPROFILE%\.codex-second\Home` 和 `Data` 会直接复用。
4. 从桌面打开 DeskRelay，可以单独切换窗口或选择「并排打开」。开始菜单也有两个独立入口，建议固定 **DeskRelay 2**。不要把应用安装目录里的 ChatGPT.exe 当作副账号快捷方式。

「登录 Windows 后自动双开」默认关闭，安装后可选择开启。登录后延迟 18 秒检查，已经运行的客户端会复用。请勿同时使用其他双开启动脚本。启动器不管理 ChatGPT 自己的自启动选项。

### Skydive

在有此功能的版本中，可从相应账号一行打开 Skydive。DeskRelay 检查进程归属，一次只允许一个账号使用该入口。已存在其他账号或无法判断归属的 Skydive 时，会暂停新的请求。

**切换账号或关机前**，右键点击 Skydive 输入框，选择「退出 Skydive / Quit Skydive」。收起窗口后后台进程可能仍在。DeskRelay 不会在登录时主动启动 Skydive，也不会强制结束任何进程。通过系统快捷键或原客户端直接打开的窗口不受启动器控制。

## 数据和边界

- 两边共用已安装的客户端程序，各自保存会话、登录数据和缓存。双开仍会额外使用磁盘和内存。
- 主账号使用 Windows 注册的应用入口。副账号通过包的执行别名启动，单独设置 `CODEX_HOME` 和 `CODEX_ELECTRON_USER_DATA_PATH`，同时传递完整的 `--user-data-dir`。
- 只对新启动的副账号进程设置环境变量，不改系统变量。不读取聊天内容和登录凭据，不同步历史，不上传数据。两个目录对同一个 Windows 用户可见，不能作为不同用户间的安全隔离。
- DeskRelay 为独立社区工具，未获 OpenAI 官方背书。依赖的应用别名、启动参数和窗口类可能随更新改变。显示的主副账号是本机配置槽位，无法证明当前登录了不同的邮箱。

## 故障排查

| 现象 | 处理 |
| --- | --- |
| Windows 登录了 TEMP 临时配置 | 先把临时桌面上的工作保存到可靠位置。恢复正常 Windows 登录后再启动。程序只阻止自身在异常配置下启动客户端，无法修复 Windows 用户注册表。 |
| 旧图标打开错误账号 | 使用开始菜单内的 DeskRelay 1 或 2，取消固定失效的旧图标。 |
| 系统拒绝切到前台 | 对应任务栏按钮会闪烁。用鼠标点它，或从 DeskRelay 面板再次选择。 |
| 未找到执行别名 | 检查 Windows 设置中的应用执行别名和桌面客户端版本。不要创建空目录替代已有账号。 |
| 发现重复主进程 | 保存工作并从客户端退出重复实例。工具会停止对有歧义的账号执行操作。 |
| Skydive 按钮不可用 | 从运行中的 Skydive 输入框右键菜单完整退出，回到面板。 |
| 登录后未启动 | 查看 `%LOCALAPPDATA%\DeskRelay\last-login.txt` 的时间和退出码。临时配置下不会写入此文件。 |

### 命令行

```powershell
$exe = "$env:LOCALAPPDATA\DeskRelay\DeskRelay.exe"
& $exe check | Out-String
& $exe 2
```

| 参数 | 功能 |
| --- | --- |
| 无 | 打开面板 |
| `1` / `2` | 启动或定位主账号 / 副账号 |
| `both` | 在主账号所在屏幕并排显示 |
| `sky1` / `sky2` | 选定 Skydive 所属账号 |
| `startup` / `login` | 立即检查双开 / 延迟检查，均不主动请求 Skydive |
| `check` | 只读诊断，显示进程编号及冲突状态 |
| `install` | 安装当前用户程序和快捷方式 |

退出码 0 表示请求完成，1 表示启动或检查失败，2 表示窗口未获得前台焦点，3 表示诊断发现冲突。

### 编译和测试

Windows x64，.NET Framework 4.8，使用系统自带的 C# 编译器，无需安装 NuGet 依赖。运行 `.\build.ps1` 编译、执行离线测试并输出 `bin\DeskRelay.exe`。离线测试使用模拟窗口，涵盖冷启动、隐藏窗口、重复请求、临时配置和 Skydive 归属。安装后在两个客户端已运行且 Skydive 已退出的情况下，可运行 `.\tests\smoke.ps1` 检查并发启动。

### 卸载

取消勾选登录时自动双开并关闭面板。移除桌面 DeskRelay 快捷方式、开始菜单 DeskRelay 文件夹和 `%LOCALAPPDATA%\DeskRelay\DeskRelay.exe`。账号数据会保留。不要删除 `.codex` 或 `.codex-second`，其中可能包含本地会话和项目数据。

## English

DeskRelay is an unofficial Windows 11 x64 launcher for two local profiles of the ChatGPT desktop app with Codex. It reuses one installed package and keeps separate profile directories. It does not read credentials or sync conversations. The interface is in Simplified Chinese.

Download the unsigned executable from [Releases](https://github.com/leechenci123-cmyk/DeskRelay/releases/latest) or build with `.\build.ps1`. Choose **安装到本机** to install for the current user. Open **主账号** for the default account and **副账号** for the second account. Choose **并排打开** for side-by-side windows. Optional startup is off by default. Use **Quit Skydive** in its input box context menu before switching overlays or shutting down.

Requires the `OpenAI.Codex_2p2nqsd0c76g0` package. ChatGPT Classic is not supported. App internals can change between releases. Both profiles run under the same OS user. No OpenAI binaries or account data are distributed.

[MIT License](LICENSE)
