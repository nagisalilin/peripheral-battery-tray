# 外设电量 · Peripheral Battery Tray

Windows 托盘里的一个电池图标。鼠标悬停即可查看无线鼠标和手柄的剩余电量，移开自动收起。支持浅色和深色任务栏，不依赖 G HUB。

![浮窗的深色和浅色预览。鼠标为 81%，手柄为四格中的一格](docs/preview.png)

**[下载 Windows 便携版](https://github.com/nagisalilin/peripheral-battery-tray/releases/latest/download/BatteryTray-win-x64.zip)** · [版本与校验值](https://github.com/nagisalilin/peripheral-battery-tray/releases/latest) · [给 Agent 的设备接入提示词](docs/add-device.md#prompt)

## 第一次启动

1. 下载上面的 ZIP，解压到可写目录。GitHub 的 **Code → Download ZIP** 只提供源码。
2. 双击 `BatteryTray.exe`。程序没有主窗口，在任务栏时钟旁或隐藏图标区找到带无线波纹的绿色电池。可将图标拖到时钟旁。
3. 悬停看电量，左键刷新，右键退出。默认每 15 秒刷新一次。程序不设置开机自启，也不需要管理员权限。

面向 64 位 Windows 10/11，使用 .NET Framework 4.8 和系统自带的 Windows 游戏设备接口。发行版未做代码签名。请核对仓库来源和发布页的 SHA-256，或从源码构建。

## 能读哪些设备

| 已实测组合 | 数据来源 | 显示 |
| --- | --- | --- |
| 罗技 G304 X，LIGHTSPEED 接收器 `046D:C547`，槽位 1 | HID++ 2.0 | 设备直报百分比和连续电量条 |
| 飞智冰原狼 4，蓝牙 Xbox 兼容模式 | Windows.Gaming.Input | 四格电池，亮一至四格 |

- **四格是档位。** 一格代表最低档，不能据此认定剩余 10% 或 25%。程序依据 Windows 简化报告推断档位，兼容模式的读数可能与手柄自身提示有差异。
- 托盘图标里的三格是固定标志。浮窗才显示实际读数。鼠标休眠时，带“上次”的值最多保留一小时。未上报不会显示为 0%。
- 当前支持一个鼠标槽位和一只手柄。接入其他手柄时请改显示名，同时连接多只手柄时不猜测对应关系。只在上表组合上完成过实机验证。

## 不改代码就能做的配置

在 **EXE 所在目录** 复制 `devices.example.ini`，把副本命名为 `devices.ini`，用 UTF-8 保存。右键退出托盘程序后重新打开。没有配置文件时使用内置默认值。

例如只查看一只 Windows 兼容手柄，每 30 秒刷新一次。

```ini
MouseEnabled=false
GamepadEnabled=true
GamepadName=客厅手柄
RefreshSeconds=30
```

| 配置项 | 默认值 | 作用 |
| --- | --- | --- |
| `MouseEnabled` | `true` | 是否读取鼠标 |
| `MouseName` | `G304 X` | 鼠标显示名 |
| `MouseSlot` | `1` | 选择已支持接收器的一个槽位，允许 1 或 2。槽位 2 未实测 |
| `GamepadEnabled` | `true` | 是否读取手柄 |
| `GamepadName` | `冰原狼 4` | 手柄显示名 |
| `RefreshSeconds` | `15` | 自动刷新间隔，5 到 600 秒 |

名称限 1 至 24 个 UTF-16 代码单元，常用汉字通常算一个。至少启用一类设备。未填写的键使用默认值。名称是本机别名，改名不会增加硬件兼容性。

**想加蓝牙耳机、键盘或另一款 2.4G 鼠标？** 先看[新增无线设备指南](docs/add-device.md)。里面有配置判断表、可复制的 Agent 提示词和实机验收步骤。

## 排查读数

在解压后的文件夹中打开 PowerShell。前两条命令只做本地测试，第三条读取已启用的设备。

```powershell
.\Verify.exe
.\Verify.exe --check-config
.\Verify.exe --probe
```

如果鼠标未响应，先移动鼠标，确认使用的是对应的 USB 接收器和槽位，再重新检测。手柄无法读取时，可先在 Windows 中运行 `joy.cpl` 检查连接。诊断程序无法证明电池的真实容量。

## 从源码构建

在仓库根目录打开 Windows PowerShell，运行以下命令。

```powershell
.\build.ps1
.\build\BatteryTray.exe
```

构建使用 Windows 自带的 .NET Framework 编译器和 WinMetadata，无需 NuGet。输出目录是 `build\`，本机配置也要放在该目录。重建前先退出该目录里运行的实例。运行 `.\build\Verify.exe --probe` 可单独做硬件验证。

## 协议资料与许可

- 罗技设备参考 [HID++ Unified Battery](https://openlogi.org/hidpp/features/x1004-unified-battery)。
- 手柄读数参考 [Microsoft 的手柄电池报告说明](https://learn.microsoft.com/en-us/windows/uwp/gaming/input-practices-for-games#get-the-state-of-the-battery)。

本项目采用 [MIT 许可证](LICENSE)。
