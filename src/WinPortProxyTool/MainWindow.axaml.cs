using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace WinPortProxyTool;

public partial class MainWindow : Window
{
    private const string RuleColumns = "2.8*,2.8*,1.2*,64";
    private const double EndpointGutter = 20;
    private const string Plus = "M 7,2 L 7,12 M 2,7 L 12,7";
    private const string ChevronDown = "M 3,5 L 7,9 L 11,5";
    private static readonly (string Hex, string NameKey)[] Palette =
    [
        ("#2665B1", "Colors.Blue"), ("#087953", "Colors.Green"), ("#7748B1", "Colors.Purple"),
        ("#A35B0E", "Colors.Amber"), ("#A23764", "Colors.Rose"), ("#566575", "Colors.Slate"),
        ("#D64545", "Colors.Red"), ("#E58A16", "Colors.Orange"), ("#D3A900", "Colors.Yellow"),
        ("#159AA6", "Colors.Teal"), ("#5271C4", "Colors.Indigo"), ("#8B6F47", "Colors.Brown"),
        ("#70757A", "Colors.Gray")
    ];
    private static readonly IBrush Ink = Brush("#202124");
    private static readonly IBrush Muted = Brush("#575B62");
    private static readonly IBrush Line = Brush("#E7E7E8");
    private static readonly IBrush Accent = Brush("#005FB8");
    private static readonly Thickness NoteInset = new(14, 0, 12, 0);

    private readonly List<RuleGroup> _groups = [];
    private readonly RuleGroup _ungrouped = new("", Palette[^1].Hex, true);

    private LanguageCatalog.Language _language = LanguageCatalog.Default;
    private readonly List<(LanguageCatalog.Language Language, MenuItem Item)> _languageItems = [];

    public MainWindow()
    {
        InitializeComponent();
        InitializeLanguageMenu();
        InitializeClipboardNotice();
        TableHeader.ColumnDefinitions = new ColumnDefinitions(RuleColumns);
        SearchBox.TextChanged += (_, _) => RenderRows();
        InitializeRuleData();
        ApplyLanguage();
        Opened += (_, _) =>
        {
            if (Program.StartupArguments.Length == 2 && Program.StartupArguments[0] == "--maintenance-action")
                ShowRepair(this, new RoutedEventArgs());
        };
    }

    private string T(string key) => _language.Get(key);
    private static IBrush Brush(string color) => new ImmutableSolidColorBrush(Color.Parse(color));

    private void ApplyLanguage()
    {
        var help = T("Menu.Help");
        var language = T("Menu.Language");
        HelpButton.Content = MenuLabel(help);
        LanguageButton.Content = MenuLabel(language);
        AutomationProperties.SetName(HelpButton, help);
        AutomationProperties.SetName(LanguageButton, language);
        AboutMenuItem.Header = T("About.Title");
        RepairMenuItem.Header = T("Repair.Title");
        UpdateLanguageChecks();
        RefreshRulesButton.Content = T("Rules.Refresh");
        _ungrouped.Name = T("Groups.Ungrouped");
        NewGroupButton.Content = T("Groups.Manage");
        NewRuleButton.Content = IconLabel(Plus, T("Rules.Add"), Brushes.White);
        SearchBox.PlaceholderText = T("Search.Placeholder");
        AutomationProperties.SetName(SearchBox, SearchBox.PlaceholderText);

        TableHeader.Children.Clear();
        AddEndpointColumns(TableHeader,
            Label(T("Columns.ListenAddress"), Muted, 12, FontWeight.Medium),
            Label(T("Columns.TargetAddress"), Muted, 12, FontWeight.Medium));
        var note = Label(T("Columns.Note"), Muted, 12, FontWeight.Medium);
        note.Margin = NoteInset;
        Add(TableHeader, note, 2);
        var actions = Label(T("Columns.Actions"), Muted, 12, FontWeight.Medium);
        actions.HorizontalAlignment = HorizontalAlignment.Center;
        Add(TableHeader, actions, 3);
        RenderRows();
    }

    private void InitializeLanguageMenu()
    {
        var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        foreach (var language in LanguageCatalog.Languages)
        {
            var item = new MenuItem { Header = language.Name, ToggleType = MenuItemToggleType.CheckBox };
            item.Click += (_, _) => SelectLanguage(language);
            _languageItems.Add((language, item));
            menu.Items.Add(item);
        }
        LanguageButton.Flyout = menu;
    }

    private void UpdateLanguageChecks()
    {
        foreach (var (language, item) in _languageItems)
            item.IsChecked = language == _language;
    }

    private void SelectLanguage(LanguageCatalog.Language language)
    {
        if (language == _language)
        {
            UpdateLanguageChecks();
            return;
        }
        try
        {
            _workspace.SaveLanguage(language.Code);
            _storageStatusKey = null;
        }
        catch (PortProxyEditException error)
        {
            ReportDataError(error);
            RenderRows();
        }
        _language = language;
        if (ClipboardNotice.IsVisible)
            RefreshClipboardNotice();
        ApplyLanguage();
    }

    private void ApplySavedLanguage()
    {
        var saved = _workspace.State.Language;
        if (saved is null)
            return;
        var language = LanguageCatalog.Languages.FirstOrDefault(item => item.Code == saved);
        if (language is not null && language != _language)
        {
            _language = language;
            ApplyLanguage();
        }
    }

    private void RenderRows()
    {
        RefreshRulesButton.IsEnabled = !_isReadingRules && !_isTogglingRule;
        NewGroupButton.IsEnabled = CanEditGroups;
        NewRuleButton.IsEnabled = CanEditRules;
        RulesStatusLabel.Text = _rulesStatusKey is { } statusKey ? T(statusKey) : "";
        RulesStatusLabel.IsVisible = _rulesStatusKey is not null;
        var storageStatus = _storageStatusKey ?? (_workspace.State.PendingOperation is not null ? "Storage.Pending" : null);
        StorageStatusLabel.Text = storageStatus is null ? "" : _language.Format(storageStatus, _workspace.StatePath);
        StorageStatusLabel.IsVisible = storageStatus is not null;
        TableRows.Children.Clear();
        var query = (SearchBox.Text ?? "").Trim();
        var filtered = query.Length > 0;
        bool Match(string value) => value.Contains(query, StringComparison.OrdinalIgnoreCase);
        var shownGroups = 0;
        var shownRules = 0;
        foreach (var group in _groups)
        {
            var groupMatch = !filtered || Match(group.Name);
            var rules = group.Rules.Where(rule => groupMatch || Match(EndpointText(rule.Entry.ListenAddress, rule.Entry.ListenPort)) ||
                Match(EndpointText(rule.Entry.TargetAddress, rule.Entry.TargetPort)) || Match(rule.Note)).ToList();
            if (filtered && !groupMatch && rules.Count == 0)
                continue;
            shownGroups++;
            shownRules += rules.Count;
            var expanded = filtered || group.Expanded;
            TableRows.Children.Add(GroupRow(group, expanded, rules.Count, filtered));
            if (!expanded)
                continue;
            foreach (var rule in rules)
                TableRows.Children.Add(RuleRow(rule));
            if (rules.Count == 0)
                TableRows.Children.Add(RowFrame(Label(T("Groups.NoRules"), Muted, 12), 42, new Thickness(46, 0, 14, 0)));
        }

        var ungroupedRules = _ungrouped.Rules.Where(rule => !filtered ||
            Match(EndpointText(rule.Entry.ListenAddress, rule.Entry.ListenPort)) ||
            Match(EndpointText(rule.Entry.TargetAddress, rule.Entry.TargetPort)) || Match(rule.Note)).ToList();
        shownRules += ungroupedRules.Count;
        foreach (var rule in ungroupedRules)
            TableRows.Children.Add(RuleRow(rule));

        var hasRuleMatches = filtered && shownRules > 0;
        SearchResultLabel.Text = hasRuleMatches ? _language.Count("Search.Found", shownRules) : "";
        SearchResultLabel.IsVisible = hasRuleMatches;
        if (shownGroups == 0 && shownRules == 0 && _rulesStatusKey is null)
        {
            TableRows.Children.Add(new StackPanel
            {
                Margin = new Thickness(16, 46), HorizontalAlignment = HorizontalAlignment.Center, Spacing = 5,
                Children =
                {
                    Label(T(filtered ? "Search.NoMatches" : "Rules.Empty"), Ink, 15, FontWeight.SemiBold),
                    Label(T(filtered ? "Search.TryAgain" : "Rules.EmptyHint"), Muted, 12)
                }
            });
        }
    }

    private Control GroupRow(RuleGroup group, bool expanded, int count, bool searching)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*") };
        var toggle = new Button
        {
            Classes = { "group" }, Content = GroupCaption(Label(group.Name, Ink, 13, FontWeight.SemiBold), expanded),
            Focusable = !searching, IsHitTestVisible = !searching
        };
        var countLabel = _language.Count("Groups.RuleCount", count);
        var state = T(expanded ? "Groups.Expanded" : "Groups.Collapsed");
        AutomationProperties.SetName(toggle, _language.Format("Groups.RowAccessibleName", group.Name, state, countLabel));
        if (!expanded)
            ToolTip.SetTip(toggle, _language.Count("Groups.CollapsedRuleCount", count));
        toggle.Click += (_, _) => ToggleGroup(group);
        Add(grid, toggle, 0);
        var frame = GroupFrame(grid);
        ApplyGroupColor(frame, group.Color);
        return frame;
    }

    private static Grid GroupCaption(TextBlock name, bool expanded)
    {
        var caption = new Grid { ColumnDefinitions = new ColumnDefinitions("14,*"), ColumnSpacing = 8 };
        Add(caption, Glyph(expanded ? ChevronDown : "M 5,3 L 9,7 L 5,11", Muted), 0);
        Add(caption, name, 1);
        return caption;
    }

    private static Border GroupFrame(Control content) => new()
    {
        Child = RowFrame(content, 36, new Thickness(10, 0, 14, 0)),
        BorderThickness = new Thickness(4, 0, 0, 0)
    };

    private static void ApplyGroupColor(Border frame, string hex)
    {
        var color = Color.Parse(hex);
        // Use the chosen color on the edge, and mix it into white for a readable header.
        static byte Tint(byte channel) => (byte)Math.Round(255 * 0.84 + channel * 0.16);
        frame.Background = new ImmutableSolidColorBrush(Color.FromRgb(Tint(color.R), Tint(color.G), Tint(color.B)));
        frame.BorderBrush = new ImmutableSolidColorBrush(color);
    }

    private static void AddEndpointColumns(Grid grid, Control listen, Control target)
    {
        listen.Margin = new Thickness(0, 0, EndpointGutter / 2, 0);
        target.Margin = new Thickness(EndpointGutter / 2, 0, 0, 0);
        Add(grid, listen, 0);
        Add(grid, target, 1);
    }

    private Control RuleRow(RuleView rule)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(RuleColumns) };
        var entry = rule.Entry;
        AddEndpointColumns(grid,
            Endpoint(entry.ListenAddress, entry.ListenPort, T("Columns.ListenAddress"), !rule.Enabled, entry.ListenIsIpv6),
            Endpoint(entry.TargetAddress, entry.TargetPort, T("Columns.TargetAddress"), !rule.Enabled, entry.TargetIsIpv6));
        var note = RuleText(rule.Note, 12);
        note.Margin = NoteInset;
        if (rule.Note.Length > 0)
            ToolTip.SetTip(note, rule.Note);
        Add(grid, note, 2);

        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        var toggle = new ToggleButton
        {
            Classes = { "icon" }, IsChecked = rule.Enabled, Content = SwitchGlyph(rule.Enabled), IsEnabled = CanEditRules
        };
        AutomationProperties.SetName(toggle, T(rule.Enabled ? "Rules.EnabledLabel" : "Rules.DisabledLabel"));
        toggle.Click += async (_, _) =>
        {
            toggle.IsChecked = rule.Enabled;
            await SetRuleEnabledAsync(rule, !rule.Enabled);
        };
        Add(actions, toggle, 0);
        var more = More(T("Rules.Actions"), Item(T("Rules.Edit"), () => EditRule(rule)), Item(T("Rules.DeleteAction"), () => DeleteRule(rule)));
        more.IsEnabled = CanEditRules;
        Add(actions, more, 1);
        Add(grid, actions, 3);

        var frame = RowFrame(grid, 46, new Thickness(14, 6));
        frame.Classes.Add("ruleRow");
        frame.Classes.Set("off", !rule.Enabled);
        return frame;
    }

    private static Border SwitchGlyph(bool enabled) => new()
    {
        Width = 18, Height = 11, CornerRadius = new CornerRadius(6), Padding = new Thickness(2, 0),
        BorderBrush = Muted, BorderThickness = new Thickness(1), Background = enabled ? Muted : Brushes.Transparent,
        Child = new Border
        {
            Width = 5, Height = 5, CornerRadius = new CornerRadius(3), Background = enabled ? Brushes.White : Muted,
            HorizontalAlignment = enabled ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        }
    };

    private static TextBlock RuleText(string text, double size) => new()
    {
        Classes = { "ruleMeta" }, Text = text, FontSize = size,
        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
    };

    private static TextBlock Label(string text, IBrush color, double size = 13, FontWeight weight = FontWeight.Normal) => new()
    {
        Text = text, Foreground = color, FontSize = size, FontWeight = weight,
        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
    };

    private static Avalonia.Controls.Shapes.Path Glyph(string path, IBrush color) => new()
    {
        Data = Geometry.Parse(path), Stroke = color, StrokeThickness = 1.4, Width = 14, Height = 14,
        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left
    };

    private static Control IconLabel(string path, string text, IBrush color) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Spacing = 6,
        Children = { Glyph(path, color), new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center } }
    };

    private static Control MenuLabel(string text) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Spacing = 3,
        Children = { new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center }, Glyph(ChevronDown, Muted) }
    };

    private static void Add(Grid grid, Control child, int column)
    {
        Grid.SetColumn(child, column);
        grid.Children.Add(child);
    }

    private static Border RowFrame(Control child, double minHeight, Thickness padding) => new()
    {
        Child = child, MinHeight = minHeight, Padding = padding,
        BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1)
    };

    private static MenuItem Item(string title, Func<Task>? action = null)
    {
        var item = new MenuItem { Header = title, IsEnabled = action is not null };
        if (action is not null)
            item.Click += async (_, _) => await action();
        return item;
    }

    private static Button More(string label, params MenuItem[] actions)
    {
        var menu = new MenuFlyout();
        foreach (var action in actions)
            menu.Items.Add(action);
        var dots = Glyph("M 2.5,7 h 0.5 M 6.75,7 h 0.5 M 11,7 h 0.5", Muted);
        dots.StrokeLineCap = PenLineCap.Round;
        var button = new Button { Classes = { "icon" }, Content = dots, Flyout = menu };
        ToolTip.SetTip(button, label);
        AutomationProperties.SetName(button, label);
        return button;
    }

    private async void NewGroup(object? sender, RoutedEventArgs e) => await ManageGroups();
    private async void NewRule(object? sender, RoutedEventArgs e) => await EditRule(null);

    private sealed class RuleGroup(string name, string color, bool expanded, Guid? id = null)
    {
        public Guid? Id { get; } = id;
        public string Name { get; set; } = name;
        public string Color { get; } = color;
        public bool Expanded { get; set; } = expanded;
        public List<RuleView> Rules { get; } = [];
    }
}
