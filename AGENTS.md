# 项目协作指南

代码注释、文档和与用户的沟通使用中文。开始前先读 [README](README.md) 和 [新增设备指南](docs/add-device.md)，用 `git status --short` 了解已有改动。破坏性操作前先确认。

## 适配原则

- 先确认型号、连接模式、系统读数和用户要替换还是并列显示。别名和现有槽位优先使用 EXE 旁的 `devices.ini`，仓库只提交 `devices.example.ini`。
- 沿用系统 .NET Framework 编译器支持的 C# 语法。新增源文件要加入 `build.ps1` 相应的编译列表。
- `src/Settings.cs` 解析配置，`src/Devices.cs` 读取罗技接收器，`src/Pad.cs` 定义读数并读取手柄，`src/Tray.cs` 调度，`src/Flyout.cs` 绘制。浮窗目前固定两行。增加第三台同时在线的设备时，应先改成按设备列表绘制和缓存。
- 只读取已识别设备的电量。不要向未知接口试发命令，不修改配对、灯光、DPI 或固件。不要在配置中加入任意 HID 指令或可执行脚本。
- `Reading.Exact` 仅用于可靠百分比，`Reading.Coarse` 用于 1 到 4 档。未知、断开和确切 0% 分开处理。不要用设备显示名作为唯一身份，也不要把缺失读数换算成电量。
- 保留单个托盘图标和简洁悬浮窗。硬件查询有超时，不能阻塞界面。应用默认离线运行，不采集或上传个人信息。

## 完成前

1. 在 `src/Verify.cs` 加入可离线复现的正常值、边界值和异常测试。运行 `.\build.ps1` 和 `.\build\Verify.exe --check-config`。
2. 有对应硬件时运行 `.\build\Verify.exe --probe`，核对休眠、唤醒、重连和原有设备。无硬件时明确标记未实测。
3. 维护 README 的兼容性表、配置样例和接入指南。检查 `git diff --check`，不提交真实的 `devices.ini`、蓝牙地址、设备序列号、原始日志、凭据或构建产物。
