using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Security;
using System.Threading;
using System.Threading.Tasks;

namespace WinPortProxyTool;

internal sealed record RuleView(PortProxyEntry Entry, Guid? GroupId, string Note, bool Enabled);
internal sealed class PortProxyEditException(string messageKey, Exception? cause = null) : Exception(messageKey, cause)
{
    internal string MessageKey => Message;
}

internal sealed class PortProxyWorkspace(PortProxyStateStore store, IPortProxyClient client)
{
    internal PortProxyState State { get; private set; } = PortProxyState.Empty;
    internal IReadOnlyList<PortProxyEntry>? SystemRules { get; private set; }
    internal string StatePath => store.PathName;

    internal void ReloadState() => State = LoadState();

    private PortProxyState LoadState()
    {
        try { return store.Load(); }
        catch (Exception error) when (IsStorageError(error)) { throw new PortProxyEditException("Storage.ReadFailed", error); }
    }

    internal async Task ReadSystemAsync(CancellationToken token)
    {
        try
        {
            var snapshot = await client.ReadAsync(token);
            token.ThrowIfCancellationRequested();
            SystemRules = snapshot;
        }
        catch (Exception error) when (IsSystemError(error)) { throw new PortProxyEditException("Rules.ReadFailed", error); }
    }

    internal IEnumerable<RuleView> ViewRules()
    {
        if (SystemRules is null)
            yield break;

        var archives = State.Rules.ToDictionary(rule => rule.Entry.Key);
        var seen = new HashSet<RuleKey>();
        foreach (var entry in SystemRules)
        {
            if (!seen.Add(entry.Key)) continue;
            archives.TryGetValue(entry.Key, out var archive);
            yield return new RuleView(entry, archive?.GroupId, archive?.Note ?? "", true);
        }
        foreach (var archive in State.Rules)
        {
            var entry = archive.Entry;
            if (!seen.Contains(entry.Key))
                yield return new RuleView(entry, archive.GroupId, archive.Note, false);
        }
    }

    internal void SaveLanguage(string code)
    {
        using var lease = AcquireLease();
        ReloadState();
        SaveState(State with { Language = code });
    }

    internal void SaveGroups(SavedGroup[] groups)
    {
        using var lease = BeginEdit();
        SaveState(State with
        {
            Groups = groups,
            Rules = State.Rules.Select(rule => rule.GroupId is { } id && groups.All(group => group.Id != id)
                ? rule with { GroupId = null } : rule).ToArray()
        });
    }

    // Only reconcile the local journal. A refresh/startup never reissues a netsh mutation.
    internal async Task<bool> RecoverPendingAsync(CancellationToken token)
    {
        using var lease = AcquireLease();
        ReloadState();
        if (State.PendingOperation is not { } pending)
            return true;
        await ReadSystemAsync(token);
        var completed = EditIsComplete(pending.Before, pending.After);
        FinishPending(pending, completed);
        return completed;
    }

    internal async Task SetRuleEnabledAsync(RuleView rule, bool enabled, CancellationToken token)
    {
        using var lease = BeginEdit();
        await ReadSystemAsync(token);
        var entry = rule.Entry;
        var occupants = SystemRules!.Where(item => item.ListenKey == entry.ListenKey).ToArray();
        var live = occupants.FirstOrDefault(item => item.Key == entry.Key);
        var archive = State.Rules.FirstOrDefault(item => item.Entry.Key == entry.Key);
        if (rule.Enabled == enabled || rule.Enabled != (live is not null) || (enabled && archive is null))
            throw new PortProxyEditException("Rules.ChangedOutside");
        if (occupants.Length > (enabled ? 0 : 1))
            throw new PortProxyEditException("Rules.ListenerOccupied");

        EnsureAdministrator();
        var pending = enabled
            ? new PendingRuleEdit(null, archive!.Entry,
                archive.GroupId is not null || !string.IsNullOrWhiteSpace(archive.Note) ? archive : null)
            : new PendingRuleEdit(live, null, SavedRule.From(live!, archive?.GroupId, archive?.Note ?? ""));
        SaveState(State with { PendingOperation = pending });

        Exception? commandError = null;
        try
        {
            await client.ApplyAsync(enabled ? PortProxyCommand.Add : PortProxyCommand.Remove,
                (pending.After ?? pending.Before)!, token);
        }
        catch (Exception error) when (IsSystemError(error)) { commandError = error; }

        // If readback fails, keep the journal for refresh/startup to reconcile without reissuing the command.
        await ReadSystemAsync(token);
        var completed = EditIsComplete(pending.Before, pending.After);
        FinishPending(pending, completed);
        if (!completed)
            throw new PortProxyEditException("Rules.ApplyFailed", commandError);
    }

    internal async Task DeleteRuleAsync(RuleView rule, CancellationToken token)
    {
        using var lease = BeginEdit();
        await ReadSystemAsync(token);
        var live = SystemRules!.FirstOrDefault(entry => entry.Key == rule.Entry.Key);
        if (rule.Enabled && live is null)
            throw new PortProxyEditException("Rules.ChangedOutside");
        if (live is not null)
        {
            try { client.EnsureAdministrator(); }
            catch (Exception error) when (error is UnauthorizedAccessException or SecurityException)
            { throw new PortProxyEditException("Rules.AdminRequired", error); }
            await client.ApplyAsync(PortProxyCommand.Remove, live, token);
            await ReadSystemAsync(token);
            if (SystemRules!.Any(entry => entry.Key == live.Key))
                throw new PortProxyEditException("Rules.ApplyFailed");
        }
        SaveState(State.ReplaceArchive(rule.Entry.Key, null));
    }

    internal async Task SaveRuleAsync(RuleView? original, PortProxyEntry updated, Guid? groupId, string note,
        bool enableNewRule, CancellationToken token)
    {
        using var lease = BeginEdit();
        await ReadSystemAsync(token);
        var snapshot = SystemRules!;
        var oldKey = original?.Entry.Key;
        var oldLive = snapshot.FirstOrDefault(entry => entry.Key == oldKey);
        if (original is not null && original.Enabled != (oldLive is not null))
            throw new PortProxyEditException("Rules.ChangedOutside");

        var newKey = updated.Key;
        var endpointChanged = oldKey != newKey;
        var active = original?.Enabled ?? enableNewRule;
        var systemEdit = active && endpointChanged;
        if (endpointChanged && State.Rules.Any(rule => rule.Entry.Key == newKey))
            throw new PortProxyEditException("Rules.ArchiveExists");
        if (endpointChanged && snapshot.Any(entry => entry.Key == newKey))
            throw new PortProxyEditException("Rules.AlreadyExists");
        if (systemEdit && (snapshot.Any(entry => entry.ListenKey == updated.ListenKey && entry.Key != oldKey) ||
            (oldLive is not null && snapshot.Count(entry => entry.ListenKey == oldLive.ListenKey) > 1)))
            throw new PortProxyEditException("Rules.ListenerOccupied");

        var existingArchive = State.Rules.FirstOrDefault(rule => rule.Entry.Key == oldKey);
        var archiveEntry = endpointChanged ? updated : existingArchive?.Entry ?? oldLive ?? updated;
        var archive = !active || existingArchive is not null || groupId is not null || note.Length != 0
            ? SavedRule.From(archiveEntry, groupId, note) : null;
        if (!systemEdit)
        {
            SaveState(State.ReplaceArchive(oldKey, archive));
            return;
        }

        EnsureAdministrator();

        var pending = archive is not null ? new PendingRuleEdit(oldLive, updated, archive) : null;
        if (pending is not null)
            SaveState(State with { PendingOperation = pending });

        Exception? commandError = null;
        try { await ApplyRuleEditAsync(oldLive, updated, token); }
        catch (Exception error) when (IsSystemError(error) || error is PortProxyEditException) { commandError = error; }

        // Read back even if netsh reported an error: the operation may have partially taken effect.
        await ReadSystemAsync(token);
        var completed = EditIsComplete(oldLive, updated);
        if (pending is not null)
            FinishPending(pending, completed);
        if (!completed)
        {
            var partialMove = oldLive is not null && oldLive.ListenKey != updated.ListenKey &&
                SystemRules!.Any(entry => entry.Key == updated.Key);
            throw new PortProxyEditException(partialMove ? "Rules.MoveIncomplete" : "Rules.ApplyFailed", commandError);
        }
    }

    private async Task ApplyRuleEditAsync(PortProxyEntry? original, PortProxyEntry updated, CancellationToken token)
    {
        if (original?.ListenKey == updated.ListenKey)
        {
            // Keep the exact listener spelling stored by Windows when updating its target.
            await client.ApplyAsync(PortProxyCommand.SetTarget,
                updated with { ListenAddress = original.ListenAddress, ListenPort = original.ListenPort }, token);
            return;
        }

        await client.ApplyAsync(PortProxyCommand.Add, updated, token);
        if (original is null)
            return;

        // Create and verify the replacement before removing anything. Never remove a listener now pointing elsewhere.
        await ReadSystemAsync(token);
        var occupants = SystemRules!.Where(entry => entry.ListenKey == original.ListenKey).ToArray();
        if (SystemRules!.Any(entry => entry.Key == updated.Key) && occupants.Length == 1 && occupants[0].Key == original.Key)
            await client.ApplyAsync(PortProxyCommand.Remove, occupants[0], token);
    }

    private void EnsureAdministrator()
    {
        try { client.EnsureAdministrator(); }
        catch (Exception error) when (error is UnauthorizedAccessException or SecurityException)
        { throw new PortProxyEditException("Rules.AdminRequired", error); }
        catch (Exception error) when (IsSystemError(error)) { throw new PortProxyEditException("Rules.ApplyFailed", error); }
    }

    private bool EditIsComplete(PortProxyEntry? before, PortProxyEntry? after) =>
        (after is null || SystemRules!.Any(entry => entry.Key == after.Key)) &&
        (before is null || !SystemRules!.Any(entry => entry.Key == before.Key));

    private void FinishPending(PendingRuleEdit pending, bool completed)
    {
        var state = completed ? State.ReplaceArchive(pending.Before?.Key ?? pending.After?.Key, pending.Archive) : State;
        SaveState(state with { PendingOperation = null });
    }

    private FileStream BeginEdit()
    {
        var lease = AcquireLease();
        try
        {
            var current = LoadState();
            if (current.PendingOperation is not null)
                throw new PortProxyEditException("Storage.Pending");
            if (!State.HasSameContents(current))
                throw new PortProxyEditException("Storage.Changed");
            return lease;
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    private FileStream AcquireLease()
    {
        try { return store.AcquireWriteLease(); }
        catch (Exception error) when (IsStorageError(error)) { throw new PortProxyEditException("Storage.SaveFailed", error); }
    }

    private void SaveState(PortProxyState state)
    {
        if (State.HasSameContents(state))
            return;
        try { store.Save(state); }
        catch (Exception error) when (IsStorageError(error)) { throw new PortProxyEditException("Storage.SaveFailed", error); }
        State = state;
    }

    private static bool IsStorageError(Exception error) => error is IOException or InvalidDataException or UnauthorizedAccessException or SecurityException;
    private static bool IsSystemError(Exception error) => IsStorageError(error) || error is Win32Exception or TimeoutException or PlatformNotSupportedException;
}
