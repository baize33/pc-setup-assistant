# 隐私访问说明

隐私访问页用于集中处理 Windows 中常见的诊断、遥测和错误报告设置。

这些设置会影响系统联网检测、错误报告、驱动体验计划或部分 Windows 服务行为。建议先在虚拟机或系统快照中测试。

## 已接入真实执行的项目

### 诊断数据

设置策略项：

```text
HKLM\SOFTWARE\Policies\Microsoft\Windows\DataCollection
AllowTelemetry = 0
```

用途：尽量降低 Windows 诊断数据级别。

注意：不同 Windows 版本对该值的实际解释可能不同，家庭版或新版本系统可能只能降到最低诊断级别。

### 遥测服务

处理服务：

```text
DiagTrack
dmwappushservice
```

用途：停止并禁用常见的 Windows 遥测相关服务。

### 体验改善和错误报告

处理内容：

```text
WerSvc
Microsoft\Windows\Customer Experience Improvement Program
```

用途：减少程序崩溃或体验改善信息自动上报。

## 当前仍为预览的项目

以下项目会在界面中展示，但第一版暂不做真实修改：

- 设备元数据和查找设备
- 联网探测
- 微软遥测程序联网
- 微软遥测域名
- Intel 通用遥测
- Intel 更新和上报
- Intel Wi-Fi 日志
- Intel Wi-Fi 体验计划
- Intel Wi-Fi 上报

这些项目涉及 hosts、防火墙规则、驱动组件和服务匹配。后续会优先做可检测、可回滚、可复制日志的实现。

## 如何验收

应用隐私访问页后，工具会自动显示验收结果，包括：

- `AllowTelemetry` 当前值
- `DiagTrack` 状态和启动类型
- `dmwappushservice` 状态和启动类型
- `WerSvc` 状态和启动类型

如果结果显示仍在运行，通常说明系统策略、权限、服务保护或 Windows 版本阻止了修改。

