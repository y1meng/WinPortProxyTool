using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Interactivity;

namespace WinPortProxyTool;

public partial class MainWindow
{
    private readonly PortProxyWorkspace _workspace = new(new PortProxyStateStore(PortProxyStateStore.DefaultPath), new PortProxyClient());
    private readonly CancellationTokenSource _ruleReadLifetime = new();
    private bool _isReadingRules;
    private bool _isTogglingRule;
    private bool _startupRuleActionHandled;
    private bool _storageReadable;
    private string? _rulesStatusKey = OperatingSystem.IsWindows() ? "Rules.Loading" : "Rules.WindowsOnly";
    private string? _storageStatusKey;

    private bool CanEditGroups => _storageReadable && !_isReadingRules && !_isTogglingRule && _workspace.State.PendingOperation is null &&
        _storageStatusKey is not ("Storage.Changed" or "Storage.Pending");
    private bool CanEditRules => CanEditGroups && OperatingSystem.IsWindows() && _workspace.SystemRules is not null;

    private async Task OpenStartupRuleActionAsync()
    {
        if (_startupRuleActionHandled)
            return;
        _startupRuleActionHandled = true;

        var args = Program.StartupArguments;
        if (!ElevationLauncher.IsAdministrator() || args.Length < 2 || args[0] != "--elevated-rule-action")
            return;

        if (args[1] == "add" && args.Length == 2)
        {
            await EditRule(null);
            return;
        }

        if ((args[1] is "enable" or "disable") && args.Length == 7 && CanEditRules)
        {
            var entry = new PortProxyEntry(args[4], args[2], args[3], args[5], args[6]);
            if (!entry.IsValid()) return;
            var enabled = args[1] == "enable";
            var rule = _workspace.ViewRules().FirstOrDefault(item => item.Entry.Key == entry.Key && item.Enabled != enabled);
            if (rule is not null)
                await SetRuleEnabledAsync(rule, enabled);
            else
            {
                _rulesStatusKey = "Rules.ChangedOutside";
                RenderRows();
            }
            return;
        }

        if (args[1] is "edit" or "delete" && args.Length == 4)
        {
            var rule = _workspace.ViewRules().FirstOrDefault(item =>
                item.Entry.ListenAddress.Equals(args[2], StringComparison.OrdinalIgnoreCase) &&
                item.Entry.ListenPort == args[3]);
            if (rule is null) return;
            if (args[1] == "edit")
                await EditRule(rule);
            else
                await DeleteRule(rule);
        }
    }

    private void InitializeRuleData()
    {
        Opened += async (_, _) => await RefreshRulesAsync();
        Closed += (_, _) =>
        {
            _ruleReadLifetime.Cancel();
            _ruleReadLifetime.Dispose();
        };
    }

    private async void RefreshRules(object? sender, RoutedEventArgs e) => await RefreshRulesAsync();

    private async Task RefreshRulesAsync()
    {
        if (_isReadingRules || _isTogglingRule)
            return;

        var token = _ruleReadLifetime.Token;
        _isReadingRules = true;
        if (OperatingSystem.IsWindows())
            _rulesStatusKey = "Rules.Loading";
        RenderRows();
        try
        {
            _storageStatusKey = null;
            try
            {
                _workspace.ReloadState();
                _storageReadable = true;
                ApplySavedLanguage();
            }
            catch (PortProxyEditException error) { ReportDataError(error); }

            if (!OperatingSystem.IsWindows())
                return;

            await _workspace.ReadSystemAsync(token);
            _rulesStatusKey = null;
            if (_storageReadable && _workspace.State.PendingOperation is not null && !await _workspace.RecoverPendingAsync(token))
                _storageStatusKey = "Storage.Interrupted";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (PortProxyEditException error) { ReportDataError(error); }
        finally
        {
            _isReadingRules = false;
            if (!token.IsCancellationRequested)
            {
                RebuildRuleGroups();
                await OpenStartupRuleActionAsync();
            }
        }
    }

    private void RebuildRuleGroups()
    {
        _groups.Clear();
        _groups.AddRange(_workspace.State.Groups.OrderBy(group => group.Order)
            .Select(group => new RuleGroup(group.Name, group.Color, group.Expanded, group.Id)));
        var groupsById = _groups.ToDictionary(group => group.Id!.Value);
        _ungrouped.Rules.Clear();
        foreach (var rule in _workspace.ViewRules())
        {
            var group = rule.GroupId is { } id && groupsById.TryGetValue(id, out var savedGroup) ? savedGroup : _ungrouped;
            group.Rules.Add(rule);
        }
        RenderRows();
    }

    private string? PersistGroups(SavedGroup[] groups)
    {
        try
        {
            _workspace.SaveGroups(groups);
            _storageStatusKey = null;
            return null;
        }
        catch (PortProxyEditException error) { return ReportDataError(error); }
        finally { RebuildRuleGroups(); }
    }

    private async Task SetRuleEnabledAsync(RuleView rule, bool enabled)
    {
        if (!CanEditRules) return;
        var token = _ruleReadLifetime.Token;
        _isTogglingRule = true;
        RenderRows();
        try
        {
            if (!ElevationLauncher.IsAdministrator())
            {
                if (ElevationLauncher.RelaunchForRule(enabled ? "enable" : "disable", rule.Entry))
                    Close();
                return;
            }
            await _workspace.SetRuleEnabledAsync(rule, enabled, token);
            _rulesStatusKey = null;
            _storageStatusKey = null;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (System.ComponentModel.Win32Exception error)
        {
            _rulesStatusKey = "Rules.AdminRequired";
            ReportDataError(new PortProxyEditException(_rulesStatusKey, error));
        }
        catch (PortProxyEditException error)
        {
            ReportDataError(error);
            if (error.MessageKey.StartsWith("Rules.", StringComparison.Ordinal))
                _rulesStatusKey = error.MessageKey;
        }
        finally
        {
            _isTogglingRule = false;
            if (!token.IsCancellationRequested)
                RebuildRuleGroups();
        }
    }

    private async Task<string?> PersistRuleAsync(RuleView? original, PortProxyEntry entry, Guid? groupId, string note, bool enabled)
    {
        var token = _ruleReadLifetime.Token;
        try
        {
            await _workspace.SaveRuleAsync(original, entry, groupId, note, enabled, token);
            _rulesStatusKey = null;
            _storageStatusKey = null;
            return null;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return null; }
        catch (PortProxyEditException error) { return ReportDataError(error); }
        finally
        {
            if (!token.IsCancellationRequested)
                RebuildRuleGroups();
        }
    }

    private string ReportDataError(PortProxyEditException error)
    {
        if (error.InnerException is { } cause)
            Trace.TraceWarning("PortProxy: {0}: {1}", error.MessageKey, cause.Message);
        switch (error.MessageKey)
        {
            case "Storage.ReadFailed":
                _storageReadable = false;
                _storageStatusKey = error.MessageKey;
                break;
            case "Storage.SaveFailed":
            case "Storage.Changed":
            case "Storage.Pending":
                _storageStatusKey = error.MessageKey;
                break;
            case "Rules.ReadFailed":
                _rulesStatusKey = error.MessageKey;
                break;
        }
        return _language.Format(error.MessageKey, _workspace.StatePath);
    }

    private void ToggleGroup(RuleGroup group)
    {
        if (CanEditGroups && group.Id is { } id)
            PersistGroups(_workspace.State.Groups.Select(saved => saved.Id == id ? saved with { Expanded = !group.Expanded } : saved).ToArray());
        else
        {
            group.Expanded = !group.Expanded;
            RenderRows();
        }
    }
}
