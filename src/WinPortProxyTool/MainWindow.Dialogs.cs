using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace WinPortProxyTool;

public partial class MainWindow
{
    private const string RepairTaskName = "WinPortProxyTool-Restart-IPHelper";

    private Button InfoButton(string tip)
    {
        var icon = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M 8,1 A 7,7 0 1 0 8,15 A 7,7 0 1 0 8,1 M 8,6 L 8,11 M 8,4 L 8,4"),
            Stroke = Brush("#72777D"), StrokeThickness = 1.25, Width = 16, Height = 16
        };
        var button = new Button
        {
            Content = icon, Width = 22, Height = 22, MinWidth = 0, Padding = new Thickness(0),
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(0)
        };
        ToolTip.SetTip(button, tip);
        AutomationProperties.SetName(button, tip);
        return button;
    }

    private Control SectionHeading(string text, Button info)
    {
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center,
            Children = { Label(text, Ink, 14, FontWeight.SemiBold), info }
        };
    }

    private async void ShowRepair(object? sender, RoutedEventArgs e)
    {
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center };
        var statusDot = new Avalonia.Controls.Shapes.Ellipse { Width = 8, Height = 8, Fill = Brush("#9AA0A6"), VerticalAlignment = VerticalAlignment.Center };
        var taskStatus = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center };
        var taskDot = new Avalonia.Controls.Shapes.Ellipse { Width = 8, Height = 8, Fill = Brush("#9AA0A6"), VerticalAlignment = VerticalAlignment.Center };
        var refresh = new Button { Content = T("Repair.Refresh"), Classes = { "utility" } };
        var create = new Button { Content = T("Repair.CreateTask"), Classes = { "primary" } };
        var delete = new Button { Content = T("Repair.DeleteTask") };
        var dialog = new Window
        {
            Title = T("Repair.Title"), Width = 540, SizeToContent = SizeToContent.Height, CanResize = false,
            ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            RequestedThemeVariant = ThemeVariant.Light, Background = Brushes.White, Foreground = Ink,
            FontFamily = FontFamily, FontSize = 13
        };
        async Task Refresh()
        {
            status.Text = T("Repair.Checking");
            taskStatus.Text = T("Repair.Checking");
            var service = await RunSystemCommand("sc.exe", "query", "iphlpsvc");
            var running = service.ExitCode == 0 && service.Output.Contains("RUNNING", StringComparison.OrdinalIgnoreCase);
            status.Text = T(running ? "Repair.ServiceRunning" : "Repair.ServiceStopped");
            statusDot.Fill = Brush(running ? "#16A34A" : "#D97706");
            var task = await RunSystemCommand("schtasks.exe", "/Query", "/TN", $"\\{RepairTaskName}", "/FO", "CSV", "/NH");
            var exists = task.ExitCode == 0;
            taskStatus.Text = T(exists ? "Repair.TaskExists" : "Repair.TaskMissing");
            taskDot.Fill = Brush(exists ? "#16A34A" : "#9AA0A6");
            create.IsEnabled = !exists;
            delete.IsEnabled = exists;
        }
        refresh.Click += async (_, _) => await Refresh();
        create.Click += async (_, _) =>
        {
            if (!ElevationLauncher.IsAdministrator())
            {
                if (ElevationLauncher.RelaunchForMaintenance("create-task")) Close();
                return;
            }
            var xmlPath = CreateTaskXml();
            var result = await RunSystemCommand("schtasks.exe", "/Create", "/F", "/TN", RepairTaskName, "/XML", xmlPath);
            System.IO.File.Delete(xmlPath);
            await Refresh();
            if (result.ExitCode != 0) taskStatus.Text = result.Output;
        };
        delete.Click += async (_, _) =>
        {
            if (!ElevationLauncher.IsAdministrator())
            {
                if (ElevationLauncher.RelaunchForMaintenance("delete-task")) Close();
                return;
            }
            var result = await RunSystemCommand("schtasks.exe", "/Delete", "/F", "/TN", RepairTaskName);
            await Refresh();
            if (result.ExitCode != 0) taskStatus.Text = result.Output;
        };
        var serviceInfo = InfoButton(T("Repair.ServiceInfo"));
        var taskInfo = InfoButton(T("Repair.TaskInfo"));
        var serviceHeader = SectionHeading(T("Repair.ServiceHeading"), serviceInfo);
        var taskHeader = SectionHeading(T("Repair.TaskHeading"), taskInfo);
        var serviceState = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 9, VerticalAlignment = VerticalAlignment.Center,
            Children = { statusDot, status }
        };
        var taskState = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 9, VerticalAlignment = VerticalAlignment.Center,
            Children = { taskDot, taskStatus }
        };
        var taskScenario = new TextBlock
        {
            Text = T("Repair.TaskScenario"), TextWrapping = TextWrapping.Wrap,
            Foreground = Muted, FontSize = 12, Margin = new Thickness(0, 4, 0, 0)
        };
        var taskActions = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
            Children = { create, delete }
        };
        var headerGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        headerGrid.Children.Add(serviceHeader);
        Grid.SetColumn(refresh, 1);
        headerGrid.Children.Add(refresh);
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(28, 24), Spacing = 0, Children =
            {
                headerGrid,
                new Border { Margin = new Thickness(0, 16, 0, 20), Padding = new Thickness(0, 0, 0, 18), BorderBrush = Brush("#E6E7E9"), BorderThickness = new Thickness(0, 0, 0, 1), Child = serviceState },
                taskHeader,
                taskScenario,
                new Border { Margin = new Thickness(0, 16, 0, 18), Padding = new Thickness(12, 10), Background = Brush("#F8F9FA"), CornerRadius = new CornerRadius(6), Child = taskState },
                taskActions
            }
        };
        dialog.Opened += async (_, _) =>
        {
            await Refresh();
            if (Program.StartupArguments.Length == 2 && Program.StartupArguments[0] == "--maintenance-action")
            {
                if (Program.StartupArguments[1] == "create-task") create.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                else if (Program.StartupArguments[1] == "delete-task") delete.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        };
        await dialog.ShowDialog(this);
    }

    private static string CreateTaskXml()
    {
        const string xml = """
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.4" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo><SecurityDescriptor>D:(A;;FA;;;SY)(A;;FA;;;BA)(A;;FR;;;BU)</SecurityDescriptor></RegistrationInfo>
  <Triggers><BootTrigger><Enabled>true</Enabled></BootTrigger></Triggers>
  <Principals><Principal id="Author"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>true</StartWhenAvailable><Enabled>true</Enabled></Settings>
  <Actions Context="Author"><Exec><Command>powershell.exe</Command><Arguments>-NoProfile -Command "Restart-Service -Name iphlpsvc -Force"</Arguments></Exec></Actions>
</Task>
""";
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"WinPortProxyTool-{Guid.NewGuid():N}.xml");
        System.IO.File.WriteAllText(path, xml, System.Text.Encoding.Unicode);
        return path;
    }

    private static async Task<(int ExitCode, string Output)> RunSystemCommand(string file, params string[] args)
    {
        if (!OperatingSystem.IsWindows()) return (-1, "Windows only");
        try
        {
            var info = new System.Diagnostics.ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var arg in args) info.ArgumentList.Add(arg);
            using var process = System.Diagnostics.Process.Start(info)!;
            var output = await process.StandardOutput.ReadToEndAsync();
            output += await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            return (process.ExitCode, output.Trim());
        }
        catch (Exception error) { return (-1, error.Message); }
    }

    private async void ShowAbout(object? sender, RoutedEventArgs e)
    {
        var assembly = typeof(MainWindow).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
            ?? assembly.GetName().Version?.ToString() ?? "—";
        var repository = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "RepositoryUrl")?.Value;
        var hasRepository = Uri.TryCreate(repository, UriKind.Absolute, out var repositoryUrl)
            && repositoryUrl.Scheme == Uri.UriSchemeHttps
            && repositoryUrl.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase);
        var title = T("About.Title");
        var dialog = new Window
        {
            Title = title, Width = 480, SizeToContent = SizeToContent.Height, CanResize = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, RequestedThemeVariant = ThemeVariant.Light,
            Background = Brushes.White, Foreground = Ink, FontFamily = FontFamily, FontSize = 13
        };
        Control projectLink = hasRepository
            ? new HyperlinkButton
            {
                NavigateUri = repositoryUrl!, Content = new TextBlock { Text = repositoryUrl!.AbsoluteUri, TextWrapping = TextWrapping.Wrap },
                Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Left
            }
            : new TextBlock();
        Control issueLink = hasRepository
            ? new HyperlinkButton
            {
                NavigateUri = new Uri(repositoryUrl!.AbsoluteUri.TrimEnd('/') + "/issues"), Content = T("About.ReportIssue"),
                Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Left
            }
            : new TextBlock();
        var projectSection = new StackPanel { Spacing = 5, IsVisible = hasRepository, Children = { Label(T("About.Project"), Muted, 12), projectLink } };
        var issueSection = new StackPanel { Spacing = 5, IsVisible = hasRepository, Children = { Label(T("About.IssuePrompt"), Ink, 13), issueLink } };
        var identity = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        identity.Children.Add(Label("WinPortProxyTool", Ink, 20, FontWeight.SemiBold));
        var versionLabel = Label(_language.Format("About.Version", version), Muted, 12);
        Grid.SetColumn(versionLabel, 1);
        identity.Children.Add(versionLabel);
        var description = Label(T("About.Description"), Muted, 12);
        var license = Label(T("About.License"), Muted, 12);
        var storageSection = new StackPanel
        {
            Spacing = 5, Children =
            {
                Label(T("About.LocalDataPath"), Ink, 13),
                new SelectableTextBlock
                {
                    Text = PortProxyStateStore.DefaultPath,
                    Foreground = Ink, FontSize = 13, TextWrapping = TextWrapping.Wrap
                },
                new TextBlock { Text = T("About.LocalDataCleanup"), Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap }
            }
        };
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(28, 26), Spacing = 0, Children =
            {
                identity,
                new Border { Margin = new Thickness(0, 12, 0, 0), Child = description },
                new Border { Margin = new Thickness(0, 22, 0, 18), BorderBrush = Brush("#E6E7E9"), BorderThickness = new Thickness(0, 0, 0, 1) },
                projectSection,
                new Border { Margin = new Thickness(0, 20, 0, 18), BorderBrush = Brush("#E6E7E9"), BorderThickness = new Thickness(0, 0, 0, 1), IsVisible = hasRepository },
                issueSection,
                new Border
                {
                    Margin = new Thickness(0, hasRepository ? 22 : 0, 0, 0),
                    Padding = new Thickness(0, hasRepository ? 12 : 0, 0, 0), BorderBrush = Brush("#E6E7E9"),
                    BorderThickness = new Thickness(0, hasRepository ? 1 : 0, 0, 0), Child = storageSection
                },
                new Border { Margin = new Thickness(0, 22, 0, 0), Padding = new Thickness(0, 12, 0, 0), BorderBrush = Brush("#E6E7E9"), BorderThickness = new Thickness(0, 1, 0, 0), Child = license }
            }
        };
        dialog.Opened += (_, _) => dialog.Focus();
        await dialog.ShowDialog(this);
    }

    private async Task ManageGroups()
    {
        if (!CanEditGroups)
            return;

        var groups = new ListBox { MinHeight = 220 };
        var count = new TextBlock { Foreground = Muted, VerticalAlignment = VerticalAlignment.Center };
        var add = new Button { Content = T("Groups.Add"), MinWidth = 90 };
        var edit = new Button { Content = T("Groups.Edit"), MinWidth = 74, IsEnabled = false };
        var remove = new Button { Content = T("Common.Delete"), MinWidth = 74, IsEnabled = false };
        void Refresh(Guid? selectedId)
        {
            groups.Items.Clear();
            foreach (var group in _groups)
            {
                var marker = new Border
                {
                    Width = 4, Height = 24, CornerRadius = new CornerRadius(2),
                    Background = Brush(group.Color), VerticalAlignment = VerticalAlignment.Center
                };
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("8,*,Auto"), ColumnSpacing = 10 };
                Add(row, marker, 0);
                Add(row, Label(group.Name, Ink, 13, FontWeight.SemiBold), 1);
                Add(row, Label(_language.Count("Groups.RuleCount", group.Rules.Count), Muted, 12), 2);
                groups.Items.Add(new ListBoxItem { Content = row, Padding = new Thickness(10, 8), MinHeight = 42 });
            }
            groups.SelectedIndex = _groups.FindIndex(group => group.Id == selectedId);
            count.Text = _language.Count("Groups.TotalCount", _groups.Count);
            add.IsEnabled = CanEditGroups;
            edit.IsEnabled = CanEditGroups && groups.SelectedIndex >= 0;
            remove.IsEnabled = CanEditGroups && groups.SelectedIndex >= 0;
        }
        groups.SelectionChanged += (_, _) =>
        {
            edit.IsEnabled = CanEditGroups && groups.SelectedIndex >= 0;
            remove.IsEnabled = CanEditGroups && groups.SelectedIndex >= 0;
        };
        Refresh(_groups.FirstOrDefault()?.Id);

        var dialog = new Window
        {
            Title = T("Groups.Manage"), Width = 500, Height = 430, MinWidth = 420, MinHeight = 340,
            CanResize = true, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            RequestedThemeVariant = ThemeVariant.Light, Background = Brushes.White, Foreground = Ink,
            FontFamily = FontFamily, FontSize = 13
        };
        var close = new Button { Content = T("Common.Close"), IsCancel = true, MinWidth = 74 };
        add.Click += async (_, _) =>
        {
            var selectedId = groups.SelectedIndex >= 0 ? _groups[groups.SelectedIndex].Id : null;
            Refresh(await EditGroup(dialog, null) ?? selectedId);
        };
        async Task EditSelected()
        {
            if (groups.SelectedIndex < 0) return;
            var selected = _groups[groups.SelectedIndex];
            Refresh(await EditGroup(dialog, selected) ?? selected.Id);
        }
        edit.Click += async (_, _) => await EditSelected();
        remove.Click += (_, _) =>
        {
            if (groups.SelectedIndex < 0) return;
            var removed = _groups[groups.SelectedIndex];
            var remaining = _workspace.State.Groups.Where(item => item.Id != removed.Id).ToArray();
            PersistGroups(remaining.Select((item, position) => item with { Order = position }).ToArray());
            Refresh(_groups.FirstOrDefault()?.Id);
        };
        groups.DoubleTapped += async (_, _) => await EditSelected();
        close.Click += (_, _) => dialog.Close();
        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        Add(footer, count, 0);
        Add(footer, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { add, edit, remove, close } }, 1);
        dialog.Content = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"), Margin = new Thickness(18), RowSpacing = 14,
            Children = { groups, footer }
        };
        Grid.SetRow(footer, 1);
        await dialog.ShowDialog(this);
    }

    private async Task<Guid?> EditGroup(Window owner, RuleGroup? group)
    {
        if (!CanEditGroups)
            return null;

        var name = Field(group?.Name ?? "", 60);
        var defaultColor = Palette.Select(preset => preset.Hex)
            .FirstOrDefault(hex => _groups.All(item => !item.Color.Equals(hex, StringComparison.OrdinalIgnoreCase)))
            ?? Palette[_groups.Count % Palette.Length].Hex;
        var color = Field(group?.Color ?? defaultColor, 7);
        color.FontFamily = Mono;
        var order = new ComboBox
        {
            ItemsSource = Enumerable.Range(1, _groups.Count + (group is null ? 1 : 0)).Select(index => index.ToString()).ToArray(),
            SelectedIndex = group is null ? _groups.Count : _groups.IndexOf(group),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var swatches = new WrapPanel { Orientation = Orientation.Horizontal };
        var selectedMarks = new List<(string Hex, ToggleButton Button, Control Mark)>();
        var previewTitle = Label("", Ink, 13, FontWeight.SemiBold);
        var previewCaption = GroupCaption(previewTitle, group?.Expanded ?? true);
        previewCaption.Margin = new Thickness(4, 0, 32, 0);
        var preview = GroupFrame(previewCaption);
        void UpdatePreview()
        {
            var valid = TryGroupColor(color.Text, out var value);
            ApplyGroupColor(preview, valid ? value : "#C6C8CC");
            var title = name.Text?.Trim();
            previewTitle.Text = string.IsNullOrEmpty(title) ? T("Groups.Name") : title;
            foreach (var (hex, button, mark) in selectedMarks)
            {
                var selected = valid && value == hex;
                button.IsChecked = selected;
                mark.IsVisible = selected;
            }
        }
        foreach (var (hex, nameKey) in Palette)
        {
            var mark = Glyph("M 3,7 L 6,10 L 11,4", Brushes.White);
            mark.HorizontalAlignment = HorizontalAlignment.Center;
            var swatch = new ToggleButton
            {
                Width = 34, Height = 30, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                Content = new Border
                {
                    Width = 22, Height = 17, Background = Brush(hex), CornerRadius = new CornerRadius(4), Child = mark
                }
            };
            var label = _language.Format("Colors.Swatch", T(nameKey), hex);
            ToolTip.SetTip(swatch, label);
            AutomationProperties.SetName(swatch, label);
            swatch.Click += (_, _) =>
            {
                if (color.Text == hex)
                    UpdatePreview();
                else
                    color.Text = hex;
            };
            swatches.Children.Add(swatch);
            selectedMarks.Add((hex, swatch, mark));
        }
        name.TextChanged += (_, _) => UpdatePreview();
        color.TextChanged += (_, _) => UpdatePreview();
        UpdatePreview();

        var content = new StackPanel { Spacing = 12, Children =
        {
            FormField(T("Groups.Name"), name),
            FormField(T("Groups.Color"), color),
            swatches,
            FormField(T("Groups.Order"), order),
            FormField(T("Groups.HeaderPreview"), preview)
        }};
        var id = group?.Id ?? Guid.NewGuid();
        string? Submit()
        {
            var value = (name.Text ?? "").Trim();
            if (value.Length == 0)
                return T("Groups.NameRequired");
            if (_groups.Any(item => item.Id != id && item.Name.Equals(value, StringComparison.OrdinalIgnoreCase)))
                return T("Groups.NameDuplicate");
            if (!TryGroupColor(color.Text, out var hex))
                return T("Groups.InvalidColor");
            var ordered = _workspace.State.Groups.OrderBy(item => item.Order).Where(item => item.Id != id).ToList();
            var index = Math.Clamp(order.SelectedIndex, 0, ordered.Count);
            ordered.Insert(index, new SavedGroup(id, value, hex, index, group?.Expanded ?? true));
            return PersistGroups(ordered.Select((item, position) => item with { Order = position }).ToArray());
        }
        var saved = await ShowForm(owner, T(group is null ? "Groups.Add" : "Groups.Edit"), "", content, name,
            () => Task.FromResult(Submit()));
        if (saved)
            SearchBox.Text = "";
        return saved ? id : null;
    }

    private async Task DeleteRule(RuleView rule)
    {
        if (!CanEditRules) return;
        if (!ElevationLauncher.IsAdministrator())
        {
            if (ElevationLauncher.RelaunchForRule("delete", rule.Entry))
                Close();
            return;
        }
        var token = _ruleReadLifetime.Token;
        try
        {
            await _workspace.DeleteRuleAsync(rule, token);
            _storageStatusKey = null;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (PortProxyEditException error) { ReportDataError(error); }
        finally { if (!token.IsCancellationRequested) RebuildRuleGroups(); }
    }

    private async Task<bool> ConfirmDeleteRule(RuleView rule)
    {
        var dialog = new Window
        {
            Title = T("Rules.DeleteTitle"), Width = 420, SizeToContent = SizeToContent.Height,
            CanResize = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            RequestedThemeVariant = ThemeVariant.Light, Background = Brushes.White, Foreground = Ink,
            FontFamily = FontFamily, FontSize = 13
        };
        var cancel = new Button { Content = T("Common.Cancel"), IsCancel = true, MinWidth = 74 };
        var confirm = new Button { Content = T("Common.Delete"), IsDefault = true, MinWidth = 74 };
        cancel.Click += (_, _) => dialog.Close(false);
        confirm.Click += (_, _) => dialog.Close(true);
        dialog.Content = new StackPanel
        {
            Spacing = 16, Margin = new Thickness(22), Children =
            {
                Label(_language.Format("Rules.DeleteHint", EndpointText(rule.Entry.ListenAddress, rule.Entry.ListenPort)), Ink, 13),
                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Children = { cancel, confirm } }
            }
        };
        return await dialog.ShowDialog<bool>(this);
    }

    private async Task EditRule(RuleView? rule)
    {
        if (!CanEditRules)
            return;
        if (!ElevationLauncher.IsAdministrator())
        {
            var action = rule is null ? "add" : "edit";
            if (ElevationLauncher.RelaunchForRule(action, rule?.Entry))
                Close();
            return;
        }

        var choices = new[] { _ungrouped }.Concat(_groups).ToArray();
        var groups = new ComboBox
        {
            ItemsSource = new[] { "" }.Concat(_groups.Select(item => item.Name)).ToArray(), HorizontalAlignment = HorizontalAlignment.Stretch,
            SelectedIndex = rule?.GroupId is { } groupId ? Array.FindIndex(choices, item => item.Id == groupId) : 0
        };
        var entry = rule?.Entry;
        var listenIp = Field(entry?.ListenAddress ?? "127.0.0.1", 255);
        listenIp.PlaceholderText = T("Rules.IpPlaceholder");
        listenIp.FontFamily = Mono;
        var listenPicker = AddressPicker(listenIp);
        var listenPort = Field(entry?.ListenPort ?? "", 64);
        var targetIp = Field(entry?.TargetAddress ?? "", 255);
        targetIp.FontFamily = Mono;
        var targetPicker = AddressPicker(targetIp);
        var targetPort = Field(entry?.TargetPort ?? "", 64);
        var note = Field(rule?.Note ?? "", 160);
        var enableNew = new CheckBox { Content = T("Rules.Enable"), IsChecked = true };
        var content = new StackPanel { Spacing = 10, Children =
        {
            FormField(T("Rules.Group"), groups),
            EndpointFields(T("Rules.ListenIp"), listenIp, listenPicker, T("Rules.ListenPort"), listenPort),
            EndpointFields(T("Rules.TargetIp"), targetIp, targetPicker, T("Rules.TargetPort"), targetPort),
            FormField(T("Columns.Note"), note)
        }};
        if (rule is null)
            content.Children.Add(enableNew);

        var saved = await ShowForm(this, T(rule is null ? "Rules.Add" : "Rules.Edit"),
            "", content, listenIp, async () =>
            {
                if (groups.SelectedIndex < 0)
                    return T("Rules.GroupRequired");
                if (!PortProxyEntry.TryAddress(listenIp.Text, out var source, out var sourceIpv6) ||
                    !PortProxyEntry.TryAddress(targetIp.Text, out var target, out var targetIpv6) ||
                    (target == "*" && entry?.TargetAddress != "*"))
                    return T("Rules.InvalidIp");
                if (!PortProxyEntry.TryPort(listenPort.Text, out var sourcePort) || !PortProxyEntry.TryPort(targetPort.Text, out var destinationPort) ||
                    (sourcePort == "0" && entry?.ListenPort != "0") || (destinationPort == "0" && entry?.TargetPort != "0"))
                    return T("Rules.InvalidPort");

                var listenVersion = (sourceIpv6 ?? entry?.ListenIsIpv6 ?? false) ? 6 : 4;
                var targetVersion = (targetIpv6 ?? entry?.TargetIsIpv6 ?? false) ? 6 : 4;
                var updated = new PortProxyEntry($"v{listenVersion}tov{targetVersion}", source, sourcePort, target, destinationPort);
                return await PersistRuleAsync(rule, updated, groups.SelectedIndex == 0 ? null : choices[groups.SelectedIndex].Id, note.Text?.Trim() ?? "", enableNew.IsChecked == true);
            });
        if (saved)
            SearchBox.Text = "";
    }

    private async Task<bool> ShowForm(Window owner, string title, string description, Control content, Control? initialFocus,
        Func<Task<string?>> submit)
    {
        var dialog = new Window
        {
            Title = title, Width = 450, SizeToContent = SizeToContent.Height, MaxHeight = 510, CanResize = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, RequestedThemeVariant = ThemeVariant.Light,
            Background = Brushes.White, Foreground = Ink, FontFamily = FontFamily, FontSize = 13
        };
        var error = new TextBlock { Foreground = Brush("#A7233A"), TextWrapping = TextWrapping.Wrap, IsVisible = false };
        var cancel = new Button { Content = T("Common.Cancel"), IsCancel = true, MinWidth = 74 };
        var save = new Button
        {
            Content = T("Common.Save"), MinWidth = 74, IsDefault = true,
            Background = Accent, Foreground = Brushes.White
        };
        var saving = false;
        dialog.Closing += (_, e) => { if (saving) e.Cancel = true; };
        cancel.Click += (_, _) => dialog.Close(false);
        save.Click += async (_, _) =>
        {
            if (saving) return;
            saving = true;
            error.IsVisible = false;
            save.Content = T("Common.Saving");
            content.IsEnabled = cancel.IsEnabled = save.IsEnabled = false;
            string? message;
            try { message = await submit(); }
            finally
            {
                saving = false;
                save.Content = T("Common.Save");
                content.IsEnabled = cancel.IsEnabled = save.IsEnabled = true;
            }
            if (message is null)
                dialog.Close(true);
            else
            {
                error.Text = message;
                error.IsVisible = true;
            }
        };
        var body = new StackPanel { Spacing = 15, Margin = new Thickness(22, 18), Children =
        {
            new TextBlock { Text = description, Foreground = Muted, TextWrapping = TextWrapping.Wrap, IsVisible = description.Length != 0 },
            content, error,
            new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Children = { cancel, save } }
        }};
        dialog.Content = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        dialog.Opened += (_, _) => (initialFocus ?? cancel).Focus();
        return await dialog.ShowDialog<bool>(owner);
    }

    private static bool TryGroupColor(string? input, out string value)
    {
        value = (input ?? "").Trim().ToUpperInvariant();
        return value.Length == 7 && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit);
    }

    private static TextBox Field(string value, int maxLength) => new() { Text = value, MaxLength = maxLength };

    private static StackPanel FormField(string caption, Control control)
    {
        AutomationProperties.SetName(control, caption);
        return new StackPanel { Spacing = 5, Children = { Label(caption, Ink, 12, FontWeight.SemiBold), control } };
    }

    private sealed record ListenAddressOption(string Address, string Source);

    private static IEnumerable<ListenAddressOption> ListeningAddressSuggestions()
    {
        yield return new("0.0.0.0", "IPv4 · all interfaces");
        yield return new("127.0.0.1", "IPv4 · loopback only");
        yield return new("::", "IPv6 · all interfaces");
        yield return new("::1", "IPv6 · loopback only");
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up)
                continue;
            var source = string.IsNullOrWhiteSpace(network.Name) ? network.Description : network.Name;
            foreach (var address in network.GetIPProperties().UnicastAddresses
                         .Select(item => item.Address)
                         .Where(item => !IPAddress.IsLoopback(item) && !item.IsIPv6LinkLocal))
                yield return new(address.ToString(), $"{source} · {(address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 ? "IPv6" : "IPv4")}");
        }
    }
    private Button AddressPicker(TextBox target)
    {
        var flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        var list = new StackPanel { Spacing = 2, Width = 280 };
        foreach (var option in ListeningAddressSuggestions())
        {
            var item = new Button
            {
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(10, 6),
                Content = new StackPanel
                {
                    Spacing = 1,
                    Children =
                    {
                        new TextBlock { Text = option.Address, FontFamily = Mono, FontSize = 13 },
                        new TextBlock { Text = option.Source, Foreground = Muted, FontSize = 11 }
                    }
                }
            };
            item.Click += (_, _) =>
            {
                target.Text = option.Address;
                flyout.Hide();
            };
            list.Children.Add(item);
        }
        flyout.Content = new ScrollViewer { Content = list, MaxHeight = 300 };
        var picker = new Button { Classes = { "icon" }, Content = Glyph("M 2,5 L 7,10 L 12,5", Muted), Flyout = flyout };
        ToolTip.SetTip(picker, T("Rules.AddressSuggestions"));
        AutomationProperties.SetName(picker, T("Rules.AddressSuggestions"));
        return picker;
    }

    private static Grid EndpointFields(string ipCaption, TextBox ip, Button picker, string portCaption, TextBox port)
    {
        // Put the picker inside the IP field so it reads as one combined control,
        // rather than a third column that can visually run into the port field.
        ip.InnerRightContent = picker;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,115"), ColumnSpacing = 10 };
        Add(grid, FormField(ipCaption, ip), 0);
        Add(grid, FormField(portCaption, port), 1);
        return grid;
    }
}
