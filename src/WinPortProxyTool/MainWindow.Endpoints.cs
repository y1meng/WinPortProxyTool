using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace WinPortProxyTool;

public partial class MainWindow
{
    private const string CopyIcon = "M 5,5 H 12 V 13 H 5 Z M 9,3 V 1 H 2 V 9 H 3";
    private static readonly FontFamily Mono = new("Cascadia Mono, Consolas, DejaVu Sans Mono, monospace");
    private readonly DispatcherTimer _clipboardNoticeTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private string _clipboardNoticeKey = "Clipboard.Unavailable";

    private Grid Endpoint(string ip, string port, string addressLabel, bool disabled = false, bool? isIpv6 = null)
    {
        var endpoint = new Grid
        {
            Classes = { "endpoint" }, Background = Brushes.Transparent,
            // Fit short labels without losing the finite width needed to trim long ones.
            HorizontalAlignment = HorizontalAlignment.Left,
            ColumnDefinitions = new ColumnDefinitions("*,24,24"), ColumnSpacing = 2
        };
        var fullEndpoint = EndpointText(ip, port);
        var address = new SelectableTextBlock
        {
            Classes = { "address" }, FontFamily = Mono, FontSize = 15, FontWeight = FontWeight.Medium,
            // Trim from the start to keep the port visible on long IPv6 addresses.
            TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.LeadingCharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight,
            Focusable = true,
            // Let the endpoint's menu handle right-click instead of the theme's default copy flyout.
            ContextFlyout = null,
            Inlines = new InlineCollection
            {
                new Run(fullEndpoint[..^(port.Length + 1)]),
                new Run(":") { Classes = { "endpointSeparator" } },
                new Run(port) { Classes = { "endpointPort" } }
            }
        };
        var family = (isIpv6 ?? ip.Contains(':')) ? "IPv6" : "IPv4";
        AutomationProperties.SetName(address, _language.Format("Endpoints.AccessibleName", addressLabel, fullEndpoint, family));
        ToolTip.SetTip(address, fullEndpoint);
        address.AddHandler(KeyDownEvent, async (_, e) =>
        {
            if (e.Key == Key.C && e.KeyModifiers == KeyModifiers.Control && address.SelectedText is { Length: > 0 } selected)
            {
                e.Handled = true;
                await CopyText(selected);
            }
        }, RoutingStrategies.Tunnel);
        endpoint.ContextMenu = new ContextMenu { Items =
        {
            Item(T("Endpoints.CopyIp"), () => CopyText(fullEndpoint)),
            Item(T("Endpoints.CopyEndpoint"), () => CopyText(fullEndpoint))
        }};
        Add(endpoint, address, 0);

        var status = Glyph("M 2,2 L 12,12 M 12,2 L 2,12", Brush("#6F747B"));
        status.IsVisible = disabled;
        ToolTip.SetTip(status, T("Rules.DisabledLabel"));
        AutomationProperties.SetName(status, T("Rules.DisabledLabel"));
        Add(endpoint, status, 1);

        var copy = new Button { Classes = { "icon", "copy" }, Content = Glyph(CopyIcon, Muted) };
        copy.Click += async (_, _) => await CopyText(fullEndpoint);
        ToolTip.SetTip(copy, T("Endpoints.CopyIp"));
        AutomationProperties.SetName(copy, _language.Format("Endpoints.CopyAccessibleName", addressLabel, fullEndpoint));
        Add(endpoint, copy, 2);
        return endpoint;
    }

    private static string EndpointText(string ip, string port) =>
        ip.Contains(':') && !ip.StartsWith('[') ? $"[{ip}]:{port}" : $"{ip}:{port}";

    private void InitializeClipboardNotice()
    {
        _clipboardNoticeTimer.Tick += (_, _) =>
        {
            _clipboardNoticeTimer.Stop();
            ClipboardNotice.IsVisible = false;
        };
        Closed += (_, _) => _clipboardNoticeTimer.Stop();
    }

    private async Task CopyText(string text)
    {
        var messageKey = "Clipboard.Unavailable";
        try
        {
            if (Clipboard is { } clipboard)
            {
                await clipboard.SetTextAsync(text);
                messageKey = "Clipboard.Copied";
            }
        }
        catch (Exception)
        {
            // Clipboard access can fail when another application holds it open.
        }

        if (!IsVisible)
            return;
        _clipboardNoticeKey = messageKey;
        RefreshClipboardNotice();
        ClipboardNotice.IsVisible = true;
        _clipboardNoticeTimer.Stop();
        _clipboardNoticeTimer.Start();
    }

    private void RefreshClipboardNotice() => ClipboardNoticeText.Text = T(_clipboardNoticeKey);
}
