using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NewPcControlPanel;

public partial class MainWindow : Window
{
    private static readonly SoftwareEntry[] SoftwareOptions =
    [
        new("7zip", "7-Zip", "基础工具", "7zip.7zip"),
        new("xunlei", "迅雷", "基础工具", "Xunlei.Xunlei"),
        new("tubatoolbox", "图吧工具箱", "基础工具", ""),
        new("geek-uninstaller", "Geek Uninstaller", "基础工具", "GeekUninstaller.GeekUninstaller"),
        new("potplayer", "PotPlayer", "媒体", "Daum.PotPlayer"),
        new("qq", "QQ", "沟通", "Tencent.QQ"),
        new("wechat", "微信", "沟通", "Tencent.WeChat"),
        new("dingtalk", "钉钉", "沟通办公", "Alibaba.DingTalk"),
        new("tencent-meeting", "腾讯会议", "沟通办公", "Tencent.TencentMeeting"),
        new("feishu", "飞书", "沟通办公", "ByteDance.Feishu"),
        new("todesk", "ToDesk", "远程协助", "ToDesk.ToDesk"),
        new("asklink", "AskLink", "远程协助", ""),
        new("uu-remote", "UU 远程", "远程协助", ""),
        new("uu", "UU 加速器", "游戏加速", "NetEase.UU")
    ];

    private readonly string[] _pages =
    [
        "外观和设备",
        "联网方式",
        "安全开关",
        "隐私访问",
        "屏幕和睡眠",
        "常用软件",
        "完成"
    ];

    private int _currentPage;
    private string _appTheme = "深色";
    private string _deviceName = Environment.MachineName;
    private string _usageMode = "游戏性能";
    private string _displayTimeout = "永不";
    private string _sleepTimeout = "永不";
    private string _systemStatusText = "尚未检测";
    private string _copyStatusText = "";
    private string _wifiStatusText = "点击搜索可用网络";
    private bool _isScanningWifi;
    private bool _showWifiNetworks;
    private List<string> _wifiNetworks = [];
    private bool _isDetectingSystemStatus;
    private readonly Dictionary<string, bool> _selectedSoftware = SoftwareOptions.ToDictionary(option => option.Id, option => option.DefaultSelected, StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, bool> _expandedSoftwareCategories = SoftwareOptions
        .Select(option => option.Category)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToDictionary(category => category, _ => true, StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, bool> _selectedActions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["disable-bitlocker"] = true,
        ["disable-defender"] = true,
        ["disable-windows-update"] = true,
        ["windows-diagnostic-data"] = true,
        ["telemetry-services"] = true,
        ["ceip-wer"] = true,
        ["device-metadata-find-device"] = true,
        ["ncsi-active-probe"] = true,
        ["microsoft-telemetry-firewall"] = true,
        ["intel-telemetry"] = true,
        ["intel-wifi-logs"] = true,
        ["intel-wifi-pie"] = true
    };

    public MainWindow()
    {
        InitializeComponent();
        ApplyAppTheme();
        RenderPage();
    }

    private void StepList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _currentPage = StepList.SelectedIndex < 0 ? 0 : StepList.SelectedIndex;
        RenderPage();
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage == 0) return;
        _currentPage--;
        StepList.SelectedIndex = _currentPage;
        RenderPage();
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        Next_Click(sender, e);
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage >= _pages.Length - 1) return;
        _currentPage++;
        StepList.SelectedIndex = _currentPage;
        RenderPage();
    }

    private async void Preview_Click(object sender, RoutedEventArgs e)
    {
        PageKicker.Text = "Apply";
        PageTitle.Text = "应用当前页";
        PageContent.Children.Clear();
        AddResultBox("正在应用当前页...");

        var result = await ApplyCurrentPageAsync();

        PageContent.Children.Clear();
        AddResultBox(result);
    }

    private string PreviewCurrentPage()
    {
        var currentPageIds = GetCurrentPageActionIds().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var selectedIds = _selectedActions
            .Where(pair => pair.Value && currentPageIds.Contains(pair.Key))
            .Select(pair => pair.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var catalog = LoadCatalog();
        var output = new StringBuilder();

        if (_currentPage == 0)
        {
            output.AppendLine("[软件外观]");
            output.AppendLine($"- 设置软件外观为：{_appTheme}");
            output.AppendLine();
            output.AppendLine("[设备名称]");
            output.AppendLine(string.Equals(_deviceName, Environment.MachineName, StringComparison.OrdinalIgnoreCase)
                ? "- 保持当前设备名称"
                : $"- Rename-Computer -NewName \"{_deviceName}\"（需要重启后生效）");
            output.AppendLine();
            output.AppendLine("[使用场景]");
            output.AppendLine(_usageMode == "游戏性能"
                ? "- 切换到高性能/卓越性能电源策略"
                : "- 切换到更安静省电的办公影音策略");
            output.AppendLine();
        }

        if (_currentPage == 4)
        {
            output.AppendLine("[屏幕和睡眠]");
            output.AppendLine($"- 关闭显示器：{_displayTimeout}");
            output.AppendLine($"- 电脑睡眠：{_sleepTimeout}");
            output.AppendLine();
        }

        if (_currentPage == 5)
        {
            var selectedSoftware = SoftwareOptions.Where(option => _selectedSoftware.GetValueOrDefault(option.Id)).ToList();
            output.AppendLine("[常用软件]");
            if (selectedSoftware.Count == 0)
            {
                output.AppendLine("- 没有选中要安装的软件");
            }
            else
            {
                output.AppendLine("- 安装前尝试创建系统还原点");
                foreach (var option in selectedSoftware)
                {
                    output.AppendLine(string.IsNullOrWhiteSpace(option.WingetId)
                        ? $"- {option.Name}：暂未接入安装源"
                        : $"- winget install --id {option.WingetId}");
                }
            }
            output.AppendLine();
        }

        foreach (var action in catalog.Actions.Where(action => selectedIds.Contains(action.Id)))
        {
            output.AppendLine($"[{action.Title}]");
            foreach (var command in action.Preview)
            {
                output.AppendLine($"- {command}");
            }
            output.AppendLine();
        }

        if (output.Length == 0)
        {
            output.AppendLine("当前页没有选中需要应用的动作。");
        }

        return output.ToString();
    }

    private void AddResultBox(string text)
    {
        PageContent.Children.Add(new TextBox
        {
            Text = text,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = FieldBrush,
            Foreground = PrimaryTextBrush,
            BorderBrush = BorderBrushValue,
            MinHeight = 420,
            Padding = new Thickness(14),
            FontFamily = new FontFamily("Cascadia Mono, Consolas")
        });
    }

    private bool IsLightTheme => _appTheme == "浅色";

    private SolidColorBrush PageBrush => ThemeBrush(Color.FromRgb(13, 17, 21), Color.FromRgb(238, 243, 246));
    private SolidColorBrush SidebarBrush => ThemeBrush(Color.FromRgb(17, 23, 28), Color.FromRgb(247, 250, 252));
    private SolidColorBrush PanelBrush => ThemeBrush(Color.FromRgb(23, 29, 34), Color.FromRgb(251, 252, 253));
    private SolidColorBrush CardBrush => ThemeBrush(Color.FromRgb(20, 27, 32), Color.FromRgb(255, 255, 255));
    private SolidColorBrush FieldBrush => ThemeBrush(Color.FromRgb(14, 21, 26), Color.FromRgb(247, 250, 252));
    private SolidColorBrush BorderBrushValue => ThemeBrush(Color.FromRgb(44, 54, 61), Color.FromRgb(208, 220, 226));
    private SolidColorBrush PrimaryTextBrush => ThemeBrush(Color.FromRgb(243, 247, 248), Color.FromRgb(24, 32, 37));
    private SolidColorBrush MutedTextBrush => ThemeBrush(Color.FromRgb(152, 167, 175), Color.FromRgb(88, 105, 116));
    private SolidColorBrush ResultTextBrush => ThemeBrush(Color.FromRgb(210, 224, 229), Color.FromRgb(42, 55, 63));
    private SolidColorBrush AccentBrush => new(Color.FromRgb(68, 199, 216));
    private SolidColorBrush AccentDarkBrush => ThemeBrush(Color.FromRgb(22, 53, 59), Color.FromRgb(213, 246, 250));

    private SolidColorBrush ThemeBrush(Color dark, Color light)
    {
        return new SolidColorBrush(IsLightTheme ? light : dark);
    }

    private void SetThemeBrush(string key, SolidColorBrush brush)
    {
        brush.Freeze();
        Resources[key] = brush;
    }

    private void ApplyAppTheme()
    {
        SetThemeBrush("PageBackground", PageBrush);
        SetThemeBrush("SidebarBackground", SidebarBrush);
        SetThemeBrush("PanelBackground", PanelBrush);
        SetThemeBrush("PanelBorder", BorderBrushValue);
        SetThemeBrush("TextPrimary", PrimaryTextBrush);
        SetThemeBrush("TextMuted", MutedTextBrush);
        SetThemeBrush("Accent", AccentBrush);
        SetThemeBrush("AccentDark", AccentDarkBrush);
        SetThemeBrush("ButtonBackground", ThemeBrush(Color.FromRgb(26, 34, 40), Color.FromRgb(255, 255, 255)));
        SetThemeBrush("ButtonBorder", BorderBrushValue);
        SetThemeBrush("ButtonHover", ThemeBrush(Color.FromRgb(34, 48, 57), Color.FromRgb(232, 242, 246)));
        SetThemeBrush("ButtonPressed", ThemeBrush(Color.FromRgb(20, 32, 41), Color.FromRgb(219, 235, 240)));
        SetThemeBrush("ListHover", ThemeBrush(Color.FromRgb(24, 33, 39), Color.FromRgb(235, 244, 247)));
        SetThemeBrush("SwitchTrack", ThemeBrush(Color.FromRgb(38, 48, 57), Color.FromRgb(223, 232, 237)));
        SetThemeBrush("SwitchBorder", ThemeBrush(Color.FromRgb(67, 81, 91), Color.FromRgb(193, 207, 215)));
        SetThemeBrush("SwitchText", ThemeBrush(Color.FromRgb(170, 182, 189), Color.FromRgb(83, 99, 110)));
        SetThemeBrush("SwitchThumb", ThemeBrush(Color.FromRgb(214, 226, 230), Color.FromRgb(255, 255, 255)));

        Background = PageBrush;
    }

    private void RenderPage()
    {
        if (PageKicker is null || PageTitle is null || PageContent is null)
        {
            return;
        }

        ApplyAppTheme();
        PageKicker.Text = $"步骤 {_currentPage + 1} / {_pages.Length}";
        PageTitle.Text = _pages[_currentPage];
        PageContent.Children.Clear();

        switch (_currentPage)
        {
            case 0:
                AddDetectButton();
                AddStatusPanel(_systemStatusText);
                AddThemeSelector();
                AddDeviceNameEditor();
                AddUsageModeSelector();
                break;
            case 1:
                AddOption("有线连接", GetNetworkStatus(NetworkInterfaceType.Ethernet));
                AddWifiConnector();
                break;
            case 2:
                AddActionOption("disable-bitlocker", "BitLocker", "");
                AddActionOption("disable-defender", "系统防护", "");
                AddActionOption("disable-windows-update", "自动更新", "");
                break;
            case 3:
                AddActionOption("windows-diagnostic-data", "诊断数据", "少把电脑使用情况发给微软");
                AddActionOption("telemetry-services", "遥测服务", "负责收集和上传信息的后台服务");
                AddActionOption("ceip-wer", "体验改善和错误报告", "程序出错后不自动把错误报告发出去");
                AddActionOption("device-metadata-find-device", "设备元数据和查找设备", "不下载设备信息，也不能定位这台电脑");
                AddActionOption("ncsi-active-probe", "联网探测", "系统不主动访问微软网站判断有没有网");
                AddActionOption("microsoft-telemetry-firewall", "微软遥测程序联网", "用防火墙挡住一些微软上报程序");
                AddActionOption("microsoft-telemetry-hosts", "微软遥测域名", "把一些上报地址拉黑");
                AddActionOption("intel-telemetry", "Intel 通用遥测", "少让 Intel 驱动工具收集硬件信息");
                AddActionOption("intel-hosts-firewall", "Intel 更新和上报", "挡住 Intel 驱动工具的联网检查和上报");
                AddActionOption("intel-wifi-logs", "Intel Wi-Fi 日志", "少记录无线网卡的连接和出错信息");
                AddActionOption("intel-wifi-pie", "Intel Wi-Fi 体验计划", "不参加 Intel 的无线体验改善计划");
                AddActionOption("intel-wifi-firewall-hosts", "Intel Wi-Fi 上报", "挡住无线网卡相关的上报地址和程序");
                break;
            case 4:
                AddDisplayTimeoutSelector();
                AddSleepTimeoutSelector();
                break;
            case 5:
                foreach (var group in SoftwareOptions.GroupBy(option => option.Category))
                {
                    AddSoftwareCategory(group.Key, group.ToList());
                }
                break;
            default:
                AddInfoText("显示已完成、未完成、失败记录和可重新进入的模块。以后打开软件默认进入这里。");
                break;
        }
    }

    private void AddInfoText(string text)
    {
        PageContent.Children.Add(new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            Foreground = MutedTextBrush,
            FontSize = 16,
            LineHeight = 24,
            Margin = new Thickness(2, 0, 2, 18)
        });
    }

    private void AddOption(string title, string description)
    {
        var border = new Border
        {
            BorderBrush = BorderBrushValue,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 14),
            Background = CardBrush
        };

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = title, Foreground = PrimaryTextBrush, FontSize = 18, FontWeight = FontWeights.SemiBold });
        stack.Children.Add(new TextBlock { Text = description, Foreground = MutedTextBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 0, 0) });
        border.Child = stack;
        PageContent.Children.Add(border);
    }

    private void AddThemeSelector()
    {
        AddSegmentCard("软件外观", [_appTheme], ["深色", "浅色"], value =>
        {
            _appTheme = value;
            ApplyAppTheme();
            RenderPage();
        });
    }

    private void AddUsageModeSelector()
    {
        AddSegmentCard("使用场景", [_usageMode], ["游戏性能", "办公影音"], value =>
        {
            _usageMode = value;
            RenderPage();
        });
    }

    private void AddDisplayTimeoutSelector()
    {
        AddSegmentCard("关闭显示器", [_displayTimeout], ["永不", "15 分钟", "30 分钟", "1 小时"], value =>
        {
            _displayTimeout = value;
            RenderPage();
        });
    }

    private void AddSleepTimeoutSelector()
    {
        AddSegmentCard("电脑睡眠", [_sleepTimeout], ["永不", "15 分钟", "30 分钟", "1 小时", "2 小时"], value =>
        {
            _sleepTimeout = value;
            RenderPage();
        });
    }

    private void AddDeviceNameEditor()
    {
        var border = CreateCardBorder();
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = "设备名称",
            Foreground = PrimaryTextBrush,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold
        });
        stack.Children.Add(new TextBlock
        {
            Text = $"默认：{Environment.MachineName}",
            Foreground = MutedTextBrush,
            Margin = new Thickness(0, 7, 0, 10)
        });

        var input = new TextBox
        {
            Text = _deviceName,
            Height = 42,
            FontSize = 16,
            Foreground = PrimaryTextBrush,
            Background = FieldBrush,
            BorderBrush = BorderBrushValue,
            Padding = new Thickness(12, 8, 12, 8)
        };
        input.TextChanged += (_, _) => _deviceName = input.Text.Trim();
        stack.Children.Add(input);

        border.Child = stack;
        PageContent.Children.Add(border);
    }

    private void AddSegmentCard(string title, IReadOnlyCollection<string> selectedValues, IReadOnlyList<string> options, Action<string> onSelected)
    {
        var border = CreateCardBorder();
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = title,
            Foreground = PrimaryTextBrush,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold
        });

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 12, 0, 0)
        };

        foreach (var option in options)
        {
            var isSelected = selectedValues.Contains(option);
            var button = new Button
            {
                Content = option,
                Width = 112,
                Height = 38,
                Margin = new Thickness(0, 0, 10, 0),
                Background = isSelected ? AccentBrush : ThemeBrush(Color.FromRgb(26, 34, 40), Color.FromRgb(255, 255, 255)),
                BorderBrush = isSelected ? AccentBrush : BorderBrushValue,
                Foreground = new SolidColorBrush(isSelected ? Color.FromRgb(6, 17, 20) : (IsLightTheme ? Color.FromRgb(24, 32, 37) : Color.FromRgb(243, 247, 248)))
            };
            button.Click += (_, _) => onSelected(option);
            row.Children.Add(button);
        }

        stack.Children.Add(row);
        border.Child = stack;
        PageContent.Children.Add(border);
    }

    private Border CreateCardBorder()
    {
        return new Border
        {
            BorderBrush = BorderBrushValue,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 14),
            Background = CardBrush
        };
    }

    private void AddWifiConnector()
    {
        var border = new Border
        {
            BorderBrush = BorderBrushValue,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 14),
            Background = CardBrush
        };

        var stack = new StackPanel();
        var header = new DockPanel();
        var titleStack = new StackPanel();
        titleStack.Children.Add(new TextBlock { Text = "Wi-Fi", Foreground = PrimaryTextBrush, FontSize = 18, FontWeight = FontWeights.SemiBold });
        titleStack.Children.Add(new TextBlock { Text = _wifiStatusText, Foreground = MutedTextBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 0, 0) });
        header.Children.Add(titleStack);

        var scanButton = new Button
        {
            Content = _isScanningWifi ? "搜索中..." : "搜索 Wi-Fi",
            Width = 118,
            Height = 38,
            IsEnabled = !_isScanningWifi
        };
        scanButton.Click += ScanWifi_Click;
        DockPanel.SetDock(scanButton, Dock.Right);
        header.Children.Add(scanButton);
        stack.Children.Add(header);

        if (_showWifiNetworks)
        {
            if (_wifiNetworks.Count == 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "没有找到可用 Wi-Fi，或当前设备没有无线网卡。",
                    Foreground = MutedTextBrush,
                    Margin = new Thickness(0, 14, 0, 0)
                });
            }
            else
            {
                foreach (var name in _wifiNetworks)
                {
                    var networkButton = new Button
                    {
                        Content = name,
                        Height = 38,
                        Margin = new Thickness(0, 12, 0, 0),
                        HorizontalAlignment = HorizontalAlignment.Stretch
                    };
                    networkButton.Click += (_, _) =>
                    {
                        _wifiStatusText = $"已选择：{name}，下一步输入密码";
                        _showWifiNetworks = false;
                        RenderPage();
                    };
                    stack.Children.Add(networkButton);
                }
            }
        }

        border.Child = stack;
        PageContent.Children.Add(border);
    }

    private void AddDetectButton()
    {
        var row = new DockPanel
        {
            Margin = new Thickness(0, 0, 0, 14)
        };

        var hint = new TextBlock
        {
            Text = "先检测，不改系统",
            Foreground = MutedTextBrush,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 15
        };
        row.Children.Add(hint);

        var button = new Button
        {
            Content = _isDetectingSystemStatus ? "检测中..." : "检测当前状态",
            Width = 140,
            Height = 42,
            IsEnabled = !_isDetectingSystemStatus
        };
        button.Click += DetectSystem_Click;
        DockPanel.SetDock(button, Dock.Right);
        row.Children.Add(button);

        PageContent.Children.Add(row);
    }

    private void AddStatusPanel(string text)
    {
        var border = new Border
        {
            BorderBrush = BorderBrushValue,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 18),
            Background = FieldBrush
        };

        var stack = new StackPanel();
        var header = new DockPanel
        {
            Margin = new Thickness(0, 0, 0, 14)
        };

        var title = new TextBlock
        {
            Text = "检测结果",
            Foreground = PrimaryTextBrush,
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(title);

        var copyButton = new Button
        {
            Content = string.IsNullOrWhiteSpace(_copyStatusText) ? "复制结果" : _copyStatusText,
            Width = 104,
            Height = 36,
            IsEnabled = !string.IsNullOrWhiteSpace(text) && text != "尚未检测" && text != "正在检测..."
        };
        copyButton.Click += CopyStatus_Click;
        DockPanel.SetDock(copyButton, Dock.Right);
        header.Children.Add(copyButton);
        stack.Children.Add(header);

        stack.Children.Add(new TextBlock
        {
            Text = text,
            Foreground = ResultTextBrush,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 15,
            LineHeight = 23,
            FontFamily = new FontFamily("Microsoft YaHei UI")
        });

        border.Child = stack;
        PageContent.Children.Add(border);
    }

    private void AddActionOption(string id, string title, string description)
    {
        var border = new Border
        {
            BorderBrush = BorderBrushValue,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 14),
            Background = CardBrush
        };

        var row = new DockPanel();
        var checkBox = new CheckBox
        {
            IsChecked = !(_selectedActions.TryGetValue(id, out var selected) && selected),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(18, 0, 2, 0),
            Background = (Brush)Resources["SwitchTrack"],
            BorderBrush = (Brush)Resources["SwitchBorder"],
            Foreground = (Brush)Resources["SwitchText"],
            Tag = Resources["SwitchThumb"]
        };
        checkBox.Checked += (_, _) => _selectedActions[id] = false;
        checkBox.Unchecked += (_, _) => _selectedActions[id] = true;
        DockPanel.SetDock(checkBox, Dock.Right);
        row.Children.Add(checkBox);

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = title, Foreground = PrimaryTextBrush, FontSize = 18, FontWeight = FontWeights.SemiBold });
        if (!string.IsNullOrWhiteSpace(description))
        {
            stack.Children.Add(new TextBlock { Text = description, Foreground = MutedTextBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 0, 0) });
        }
        row.Children.Add(stack);

        border.Child = row;
        PageContent.Children.Add(border);
    }

    private void AddSoftwareCategory(string category, IReadOnlyList<SoftwareEntry> options)
    {
        var border = new Border
        {
            BorderBrush = BorderBrushValue,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 14),
            Background = CardBrush
        };

        var stack = new StackPanel();
        var selectedCount = options.Count(option => _selectedSoftware.GetValueOrDefault(option.Id));
        var expanded = _expandedSoftwareCategories.GetValueOrDefault(category, true);
        var header = new Button
        {
            Content = $"{(expanded ? "⌄" : ">")}  {category}  {selectedCount}/{options.Count}",
            Height = 42,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(14, 0, 14, 0),
            Background = FieldBrush,
            BorderBrush = BorderBrushValue,
            Foreground = PrimaryTextBrush
        };
        header.Click += (_, _) =>
        {
            _expandedSoftwareCategories[category] = !expanded;
            RenderPage();
        };
        stack.Children.Add(header);

        if (expanded)
        {
            foreach (var option in options)
            {
                stack.Children.Add(CreateSoftwareCheckBox(option));
            }
        }

        border.Child = stack;
        PageContent.Children.Add(border);
    }

    private CheckBox CreateSoftwareCheckBox(SoftwareEntry option)
    {
        var checkBoxStyle = new Style(typeof(CheckBox));
        checkBoxStyle.Setters.Add(new Setter(ForegroundProperty, PrimaryTextBrush));
        checkBoxStyle.Setters.Add(new Setter(FontSizeProperty, 16.0));
        checkBoxStyle.Setters.Add(new Setter(MarginProperty, new Thickness(8, 14, 0, 0)));

        var text = string.IsNullOrWhiteSpace(option.WingetId)
            ? $"{option.Name}（安装源待接入）"
            : option.Name;
        var checkBox = new CheckBox
        {
            Content = text,
            IsChecked = _selectedSoftware.GetValueOrDefault(option.Id),
            Style = checkBoxStyle
        };
        checkBox.Checked += (_, _) => _selectedSoftware[option.Id] = true;
        checkBox.Unchecked += (_, _) => _selectedSoftware[option.Id] = false;
        return checkBox;
    }

    private async void ScanWifi_Click(object sender, RoutedEventArgs e)
    {
        if (_isScanningWifi)
        {
            return;
        }

        _isScanningWifi = true;
        _wifiStatusText = "正在搜索可用网络...";
        _showWifiNetworks = true;
        RenderPage();

        _wifiNetworks = await ScanWifiNetworksAsync();
        _wifiStatusText = _wifiNetworks.Count == 0 ? "未找到可用 Wi-Fi" : "选择要连接的网络";
        _isScanningWifi = false;
        RenderPage();
    }

    private async void DetectSystem_Click(object sender, RoutedEventArgs e)
    {
        if (_isDetectingSystemStatus)
        {
            return;
        }

        _isDetectingSystemStatus = true;
        _systemStatusText = "正在检测...";
        _copyStatusText = "";
        RenderPage();

        _systemStatusText = await DetectSystemStatusAsync();
        _isDetectingSystemStatus = false;
        RenderPage();
    }

    private async void CopyStatus_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_systemStatusText) || _systemStatusText is "尚未检测" or "正在检测...")
        {
            return;
        }

        try
        {
            Clipboard.SetText(_systemStatusText);
            _copyStatusText = "已复制";
        }
        catch (Exception ex)
        {
            _copyStatusText = "复制失败";
            _systemStatusText += $"{Environment.NewLine}{Environment.NewLine}复制失败：{ex.Message}";
        }

        RenderPage();
        await Task.Delay(1600);
        _copyStatusText = "";
        if (_currentPage == 2)
        {
            RenderPage();
        }
    }

    private async Task<string> ApplyCurrentPageAsync()
    {
        var output = new StringBuilder();
        output.AppendLine($"页面：{_pages[_currentPage]}");
        output.AppendLine($"时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        output.AppendLine(IsRunningAsAdministrator() ? "管理员权限：是" : "管理员权限：否，部分动作会失败");
        output.AppendLine();
        output.AppendLine("计划动作：");
        output.AppendLine(PreviewCurrentPage().Trim());
        output.AppendLine();
        output.AppendLine("执行日志：");

        switch (_currentPage)
        {
            case 0:
                await ApplyProfilePageAsync(output);
                break;
            case 2:
                await ApplySecurityPageAsync(output);
                break;
            case 3:
                await ApplyPrivacyPageAsync(output);
                break;
            case 4:
                await ApplyDisplaySleepPageAsync(output);
                break;
            case 5:
                await ApplySoftwarePageAsync(output);
                break;
            default:
                output.AppendLine("当前页还没有接入真实执行。");
                break;
        }

        if (_currentPage is 0 or 2 or 3 or 4)
        {
            output.AppendLine();
            output.AppendLine("复检结果：");
            output.AppendLine(await DetectSystemStatusAsync());
        }

        return output.ToString().Trim();
    }

    private async Task ApplyProfilePageAsync(StringBuilder output)
    {
        output.AppendLine($"软件外观：已选择 {_appTheme}");

        if (!string.Equals(_deviceName, Environment.MachineName, StringComparison.OrdinalIgnoreCase))
        {
            if (!IsValidComputerName(_deviceName))
            {
                output.AppendLine("设备名称：跳过，名称只能包含字母、数字和连字符，长度 1-15。");
            }
            else
            {
                var name = EscapePowerShellSingleQuotedString(_deviceName);
                await AppendCommandResultAsync(output, "设备名称", $"Rename-Computer -NewName '{name}' -Force");
                output.AppendLine("设备名称：如果执行成功，需要重启后生效。");
            }
        }
        else
        {
            output.AppendLine("设备名称：保持当前名称。");
        }

        if (_usageMode == "游戏性能")
        {
            await AppendCommandResultAsync(output, "使用场景", "powercfg /setactive SCHEME_MIN");
        }
        else
        {
            await AppendCommandResultAsync(output, "使用场景", "powercfg /setactive SCHEME_BALANCED");
        }
    }

    private async Task ApplySecurityPageAsync(StringBuilder output)
    {
        if (_selectedActions.GetValueOrDefault("disable-bitlocker"))
        {
            await AppendCommandResultAsync(output, "BitLocker", "chcp 65001 > $null; manage-bde -off C:");
        }
        else
        {
            output.AppendLine("BitLocker：保持开启/不处理。");
        }

        if (_selectedActions.GetValueOrDefault("disable-defender"))
        {
            var defenderStatus = await RunPowerShellAsync("""
try {
  $s = Get-MpComputerStatus
  if ($s.IsTamperProtected) {
    "篡改防护已开启，跳过自动关闭系统防护。请先在 Windows 安全中心手动关闭篡改防护。"
  } else {
    Set-MpPreference -DisableRealtimeMonitoring $true
    Set-MpPreference -MAPSReporting 0
    Set-MpPreference -SubmitSamplesConsent 2
    "已尝试关闭实时防护、云保护和样本提交。"
  }
} catch {
  "系统防护执行失败: " + $_.Exception.Message
}
""");
            AppendCommandResult(output, "系统防护", defenderStatus);
        }
        else
        {
            output.AppendLine("系统防护：保持开启/不处理。");
        }

        if (_selectedActions.GetValueOrDefault("disable-windows-update"))
        {
            await AppendCommandResultAsync(output, "自动更新", "Stop-Service wuauserv -Force -ErrorAction SilentlyContinue; Set-Service wuauserv -StartupType Disabled");
        }
        else
        {
            output.AppendLine("自动更新：保持开启/不处理。");
        }
    }

    private async Task ApplyPrivacyPageAsync(StringBuilder output)
    {
        if (_selectedActions.GetValueOrDefault("windows-diagnostic-data"))
        {
            await AppendCommandResultAsync(output, "诊断数据", "New-Item -Path 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\DataCollection' -Force | Out-Null; Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\DataCollection' -Name AllowTelemetry -Type DWord -Value 0");
        }

        if (_selectedActions.GetValueOrDefault("telemetry-services"))
        {
            await AppendCommandResultAsync(output, "遥测服务", "Stop-Service DiagTrack,dmwappushservice -Force -ErrorAction SilentlyContinue; Set-Service DiagTrack -StartupType Disabled; Set-Service dmwappushservice -StartupType Disabled");
        }

        if (_selectedActions.GetValueOrDefault("ceip-wer"))
        {
            await AppendCommandResultAsync(output, "体验改善和错误报告", "Stop-Service WerSvc -Force -ErrorAction SilentlyContinue; Set-Service WerSvc -StartupType Disabled; Get-ScheduledTask -TaskPath '\\Microsoft\\Windows\\Customer Experience Improvement Program\\' -ErrorAction SilentlyContinue | Disable-ScheduledTask -ErrorAction SilentlyContinue | Out-Null");
        }

        var unsupported = GetCurrentPageActionIds()
            .Where(id => _selectedActions.GetValueOrDefault(id))
            .Except(["windows-diagnostic-data", "telemetry-services", "ceip-wer"], StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var id in unsupported)
        {
            output.AppendLine($"{GetActionTitle(id)}：v0.1 先只预览，暂未真实执行。");
        }

        output.AppendLine();
        output.AppendLine("隐私访问验收：");
        output.AppendLine(await VerifyPrivacyStatusAsync());
    }

    private async Task ApplyDisplaySleepPageAsync(StringBuilder output)
    {
        var displayMinutes = TimeoutToMinutes(_displayTimeout);
        var sleepMinutes = TimeoutToMinutes(_sleepTimeout);

        await AppendCommandResultAsync(output, "关闭显示器", $"powercfg /change monitor-timeout-ac {displayMinutes}; powercfg /change monitor-timeout-dc {displayMinutes}");
        await AppendCommandResultAsync(output, "电脑睡眠", $"powercfg /change standby-timeout-ac {sleepMinutes}; powercfg /change standby-timeout-dc {sleepMinutes}");
    }

    private async Task ApplySoftwarePageAsync(StringBuilder output)
    {
        var selectedSoftware = SoftwareOptions.Where(option => _selectedSoftware.GetValueOrDefault(option.Id)).ToList();
        if (selectedSoftware.Count == 0)
        {
            output.AppendLine("常用软件：没有选中要安装的软件。");
            return;
        }

        output.AppendLine("系统还原点：");
        var restorePoint = await RunPowerShellAsync("try { Checkpoint-Computer -Description 'PC Setup Assistant before software install' -RestorePointType 'MODIFY_SETTINGS'; '已尝试创建系统还原点' } catch { '创建失败或系统还原未开启: ' + $_.Exception.Message }");
        output.AppendLine(SummarizeCommand(restorePoint, "已尝试创建系统还原点"));
        output.AppendLine();

        var wingetCheck = await RunCommandAsync("winget.exe", "--version", 10000);
        if (wingetCheck.ExitCode != 0)
        {
            output.AppendLine("winget：未找到，无法自动安装软件。");
            output.AppendLine(SummarizeCommand(wingetCheck, "未找到 winget"));
            return;
        }

        foreach (var option in selectedSoftware)
        {
            if (string.IsNullOrWhiteSpace(option.WingetId))
            {
                output.AppendLine($"{option.Name}：暂未接入可靠安装源，已跳过。");
                output.AppendLine();
                continue;
            }

            var arguments = $"install --id {option.WingetId} -e --accept-package-agreements --accept-source-agreements";
            var result = await RunCommandAsync("winget.exe", arguments, 20 * 60 * 1000);
            AppendCommandResult(output, option.Name, result);
        }
    }

    private static async Task AppendCommandResultAsync(StringBuilder output, string title, string command)
    {
        var result = await RunPowerShellAsync(command);
        AppendCommandResult(output, title, result);
    }

    private static void AppendCommandResult(StringBuilder output, string title, CommandResult result)
    {
        output.AppendLine($"[{title}]");
        output.AppendLine(SummarizeCommand(result, result.ExitCode == 0 ? "已执行" : "没有输出"));
        output.AppendLine();
    }

    private static bool IsValidComputerName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 15)
        {
            return false;
        }

        return name.All(character => char.IsAsciiLetterOrDigit(character) || character == '-') &&
               name.Any(char.IsAsciiLetter);
    }

    private static string EscapePowerShellSingleQuotedString(string value)
    {
        return value.Replace("'", "''");
    }

    private static string GetActionTitle(string id)
    {
        return id switch
        {
            "windows-diagnostic-data" => "诊断数据",
            "telemetry-services" => "遥测服务",
            "ceip-wer" => "体验改善和错误报告",
            "device-metadata-find-device" => "设备元数据和查找设备",
            "ncsi-active-probe" => "联网探测",
            "microsoft-telemetry-firewall" => "微软遥测程序联网",
            "microsoft-telemetry-hosts" => "微软遥测域名",
            "intel-telemetry" => "Intel 通用遥测",
            "intel-hosts-firewall" => "Intel 更新和上报",
            "intel-wifi-logs" => "Intel Wi-Fi 日志",
            "intel-wifi-pie" => "Intel Wi-Fi 体验计划",
            "intel-wifi-firewall-hosts" => "Intel Wi-Fi 上报",
            _ => id
        };
    }

    private static int TimeoutToMinutes(string value)
    {
        return value switch
        {
            "15 分钟" => 15,
            "30 分钟" => 30,
            "1 小时" => 60,
            "2 小时" => 120,
            _ => 0
        };
    }

    private static async Task<string> VerifyPrivacyStatusAsync()
    {
        var result = await RunPowerShellAsync("""
$lines = @()
try {
  $value = Get-ItemPropertyValue -Path "HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection" -Name AllowTelemetry -ErrorAction Stop
  $lines += "诊断数据: " + ($(if ($value -eq 0) { "已设置为最低/关闭" } else { "未达到目标，当前值 " + $value }))
} catch {
  $lines += "诊断数据: 未设置"
}
foreach ($name in "DiagTrack","dmwappushservice") {
  try {
    $svc = Get-Service $name -ErrorAction Stop
    $ok = ($svc.Status -ne "Running" -and $svc.StartType -eq "Disabled")
    $lines += $name + ": " + ($(if ($ok) { "已禁用" } else { $svc.Status.ToString() + " / " + $svc.StartType.ToString() }))
  } catch {
    $lines += $name + ": 未找到"
  }
}
try {
  $wer = Get-Service WerSvc -ErrorAction Stop
  $lines += "错误报告服务: " + $wer.Status + " / " + $wer.StartType
} catch {
  $lines += "错误报告服务: 未找到"
}
$lines -join [Environment]::NewLine
""");
        return SummarizeCommand(result, "无法读取隐私访问状态");
    }

    private static async Task<string> DetectSystemStatusAsync()
    {
        var output = new StringBuilder();
        output.AppendLine(IsRunningAsAdministrator() ? "管理员权限：是" : "管理员权限：否，真实执行时需要右键管理员运行");

        var bitLocker = await RunPowerShellAsync("chcp 65001 > $null; manage-bde -status C:");
        output.AppendLine();
        output.AppendLine("BitLocker：");
        output.AppendLine(SummarizeCommand(bitLocker, "无法读取 BitLocker 状态"));

        var defender = await RunPowerShellAsync("""
try {
  $s = Get-MpComputerStatus
  "Defender 引擎: " + $s.AMServiceEnabled
  "实时防护: " + $s.RealTimeProtectionEnabled
  "杀毒功能: " + $s.AntivirusEnabled
  "篡改防护: " + $s.IsTamperProtected
} catch {
  "Defender 状态: 无法读取 - " + $_.Exception.Message
}
""");
        output.AppendLine();
        output.AppendLine("系统防护：");
        output.AppendLine(SummarizeCommand(defender, "无法读取 Defender 状态"));

        var update = await RunPowerShellAsync("""
try {
  $svc = Get-Service wuauserv -ErrorAction Stop
  "Windows Update 服务: " + $svc.Status + " / " + $svc.StartType
} catch {
  "Windows Update 服务: 无法读取 - " + $_.Exception.Message
}
try {
  $medic = Get-Service WaaSMedicSvc -ErrorAction Stop
  "更新修复服务: " + $medic.Status + " / " + $medic.StartType
} catch {
  "更新修复服务: 未找到或无法读取"
}
""");
        output.AppendLine();
        output.AppendLine("Windows 更新：");
        output.AppendLine(SummarizeCommand(update, "无法读取更新状态"));

        var telemetry = await RunPowerShellAsync("""
foreach ($name in "DiagTrack","dmwappushservice") {
  try {
    $svc = Get-Service $name -ErrorAction Stop
    $name + ": " + $svc.Status + " / " + $svc.StartType
  } catch {
    $name + ": 未找到或无法读取"
  }
}
try {
  $value = Get-ItemPropertyValue -Path "HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection" -Name AllowTelemetry -ErrorAction Stop
  "AllowTelemetry: " + $value
} catch {
  "AllowTelemetry: 未设置"
}
""");
        output.AppendLine();
        output.AppendLine("遥测相关：");
        output.AppendLine(SummarizeCommand(telemetry, "无法读取遥测状态"));

        var powerPlan = await RunPowerShellAsync("chcp 65001 > $null; powercfg /getactivescheme");
        output.AppendLine();
        output.AppendLine("电源计划：");
        output.AppendLine(SummarizeCommand(powerPlan, "无法读取电源计划"));

        return output.ToString().Trim();
    }

    private static IEnumerable<string> GetCurrentPageActionIds(int page)
    {
        return page switch
        {
            2 => ["disable-bitlocker", "disable-defender", "disable-windows-update"],
            3 =>
            [
                "windows-diagnostic-data",
                "telemetry-services",
                "ceip-wer",
                "device-metadata-find-device",
                "ncsi-active-probe",
                "microsoft-telemetry-firewall",
                "microsoft-telemetry-hosts",
                "intel-telemetry",
                "intel-hosts-firewall",
                "intel-wifi-logs",
                "intel-wifi-pie",
                "intel-wifi-firewall-hosts"
            ],
            _ => []
        };
    }

    private IEnumerable<string> GetCurrentPageActionIds()
    {
        return GetCurrentPageActionIds(_currentPage);
    }

    private static string GetNetworkStatus(NetworkInterfaceType type)
    {
        try
        {
            var isConnected = NetworkInterface.GetAllNetworkInterfaces().Any(adapter =>
                adapter.NetworkInterfaceType == type &&
                adapter.OperationalStatus == OperationalStatus.Up);

            return isConnected ? "已连接" : "未连接";
        }
        catch
        {
            return "无法检测";
        }
    }

    private static async Task<List<string>> ScanWifiNetworksAsync()
    {
        var result = await RunPowerShellAsync("chcp 65001 > $null; netsh wlan show networks mode=bssid");
        var text = SummarizeCommand(result, "");
        var networks = new List<string>();

        foreach (var line in text.Split([Environment.NewLine], StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = line.Trim();
            var markerIndex = trimmed.IndexOf("SSID", StringComparison.OrdinalIgnoreCase);
            var colonIndex = trimmed.IndexOf(':');
            if (markerIndex == 0 && colonIndex > 0 && !trimmed.StartsWith("SSID BSSID", StringComparison.OrdinalIgnoreCase))
            {
                var name = trimmed[(colonIndex + 1)..].Trim();
                if (!string.IsNullOrWhiteSpace(name) && !networks.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    networks.Add(name);
                }
            }
        }

        return networks;
    }

    private static bool IsRunningAsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static Task<CommandResult> RunPowerShellAsync(string command)
    {
        var utf8Command = """
$OutputEncoding = [System.Text.UTF8Encoding]::new()
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new()
$ProgressPreference = 'SilentlyContinue'
$VerbosePreference = 'SilentlyContinue'
$InformationPreference = 'SilentlyContinue'
""" + Environment.NewLine + command;
        var encodedCommand = Convert.ToBase64String(Encoding.Unicode.GetBytes(utf8Command));
        return RunCommandAsync("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -EncodedCommand {encodedCommand}");
    }

    private static Task<CommandResult> RunCommandAsync(string fileName, string arguments, int timeoutMilliseconds = 10000)
    {
        return Task.Run(() =>
        {
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                using var process = Process.Start(startInfo);
                if (process is null)
                {
                    return new CommandResult("", "进程启动失败", -1);
                }

                if (!process.WaitForExit(timeoutMilliseconds))
                {
                    try
                    {
                        process.Kill(entireProcessTree: true);
                    }
                    catch
                    {
                        // Detection should continue even if a child process ignores termination.
                    }

                    return new CommandResult("", "检测超时", -1);
                }

                var stdout = process.StandardOutput.ReadToEnd();
                var stderr = process.StandardError.ReadToEnd();
                return new CommandResult(stdout, stderr, process.ExitCode);
            }
            catch (Exception ex)
            {
                return new CommandResult("", ex.Message, -1);
            }
        });
    }

    private static string SummarizeCommand(CommandResult result, string fallback)
    {
        var text = string.Join(Environment.NewLine, new[] { result.StandardOutput, result.StandardError }
            .Where(value => !string.IsNullOrWhiteSpace(value)))
            .Trim();
        text = RemovePowerShellProgressXml(text);

        if (string.IsNullOrWhiteSpace(text))
        {
            return result.ExitCode == 0 ? fallback : $"{fallback}（ExitCode {result.ExitCode}）";
        }

        return text;
    }

    private static string RemovePowerShellProgressXml(string text)
    {
        var markerIndex = text.IndexOf("#< CLIXML", StringComparison.OrdinalIgnoreCase);
        return markerIndex < 0 ? text : text[..markerIndex].Trim();
    }

    private sealed record CommandResult(string StandardOutput, string StandardError, int ExitCode);

    private sealed record SoftwareEntry(string Id, string Name, string Category, string WingetId, bool DefaultSelected = true);

    private static ActionCatalog LoadCatalog()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "ActionCatalog.json");
        if (!File.Exists(path))
        {
            path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "ActionCatalog.json");
        }

        if (!File.Exists(path))
        {
            return new ActionCatalog();
        }

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<ActionCatalog>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new ActionCatalog();
    }

    private sealed class ActionCatalog
    {
        public List<ActionEntry> Actions { get; set; } = [];
    }

    private sealed class ActionEntry
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public List<string> Preview { get; set; } = [];
    }
}
