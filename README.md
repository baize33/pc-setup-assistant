# PC 设置助手

PC 设置助手是一个面向 Windows 11 新机初始化的桌面工具，目标是把常见的新电脑设置整理成一个可一步步执行的向导。

当前项目仍处于早期测试阶段，建议先在虚拟机或系统快照中验证。

## 当前功能

- 软件外观切换：深色 / 浅色
- 设备名称修改：调用 Windows 计算机名修改能力，重启后生效
- 使用场景：游戏性能 / 办公影音，对应切换电源策略
- 联网状态查看：有线连接状态、Wi-Fi 搜索入口
- 安全开关：BitLocker、系统防护、自动更新
- 隐私访问：诊断数据、遥测服务、体验改善和错误报告等
- 屏幕和睡眠：显示器关闭时间、电脑睡眠时间
- 常用软件：按分类选择软件，通过 winget 安装

## 使用提醒

这个工具会修改系统设置。部分操作需要管理员权限，也可能被 Windows 安全策略、篡改防护、企业策略或系统版本限制。

建议使用前：

1. 在虚拟机或测试机中先验证。
2. 建立系统还原点或虚拟机快照。
3. 逐页应用设置，不要一次性修改所有内容。
4. 保留执行日志，方便回滚和排查。

## 常用软件安装方式

常用软件安装优先使用 Windows 自带的 `winget`：

```powershell
winget install --id <PackageId> -e --accept-package-agreements --accept-source-agreements
```

项目不内置第三方安装包，也不通过网页搜索下载“最新版安装包”。这样做可以降低下载到广告页、镜像站或被替换安装器的风险。

对于 winget 中暂时没有稳定 ID 的软件，会在界面中标记为“安装源待接入”，后续再补充可靠的官方来源。

## 构建

需要 Windows 和 .NET SDK。

```powershell
dotnet build outputs/NewPcControlPanel.Wpf/NewPcControlPanel.Wpf.csproj
```

发布自包含版本：

```powershell
dotnet publish outputs/NewPcControlPanel.Wpf/NewPcControlPanel.Wpf.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true
```

生成的程序名为：

```text
PcSetupAssistant.exe
```

## 仓库内容

```text
outputs/NewPcControlPanel.Wpf/   WPF 应用源码
docs/                            功能说明和实现记录
```

构建产物、zip 包、`bin`、`obj`、`publish` 和本地工具缓存不会提交到仓库。

## 状态

这是一个个人使用场景驱动的早期项目，功能和界面还在快速调整中。公开仓库主要用于记录实现过程、测试版本和后续迭代。

