using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinPortProxyTool;

internal sealed record SavedGroup(Guid Id, string Name, string Color, int Order, bool Expanded = true);
internal sealed record SavedEndpoint(string Address, string Port);
internal sealed record SavedRule(string Mode, SavedEndpoint Listen, SavedEndpoint Connect, Guid? GroupId, string Note)
{
    internal PortProxyEntry Entry => new(Mode, Listen.Address, Listen.Port, Connect.Address, Connect.Port);

    internal static SavedRule From(PortProxyEntry entry, Guid? groupId, string note) => new(entry.Mode,
        new SavedEndpoint(entry.ListenAddress, entry.ListenPort), new SavedEndpoint(entry.TargetAddress, entry.TargetPort), groupId, note);
}

internal sealed record PendingRuleEdit(PortProxyEntry? Before, PortProxyEntry? After, SavedRule? Archive);

internal sealed record PortProxyState(int SchemaVersion, SavedGroup[] Groups, SavedRule[] Rules, PendingRuleEdit? PendingOperation = null, string? Language = null)
{
    internal const int Version = 1;
    internal static PortProxyState Empty { get; } = new(Version, [], []);

    internal bool HasSameContents(PortProxyState other) => PendingOperation == other.PendingOperation && Language == other.Language &&
        Groups.SequenceEqual(other.Groups) && Rules.SequenceEqual(other.Rules);

    internal PortProxyState ReplaceArchive(RuleKey? before, SavedRule? after)
    {
        var rules = Rules.ToList();
        var index = rules.FindIndex(rule => rule.Entry.Key == before);
        if (index < 0)
        {
            if (after is not null)
                rules.Add(after);
        }
        else if (after is null)
            rules.RemoveAt(index);
        else
            rules[index] = after;
        return this with { Rules = rules.ToArray() };
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(PortProxyState))]
internal sealed partial class PortProxyJsonContext : JsonSerializerContext;

internal sealed class PortProxyStateStore(string path)
{
    internal static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
        Environment.SpecialFolderOption.DoNotVerify), "WinPortProxyTool", "state.json");
    internal string PathName => path;

    internal PortProxyState Load()
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            var state = JsonSerializer.Deserialize(stream, PortProxyJsonContext.Default.PortProxyState);
            return Validate(state);
        }
        catch (FileNotFoundException) { return PortProxyState.Empty; }
        catch (DirectoryNotFoundException) { return PortProxyState.Empty; }
        catch (JsonException error) { throw new InvalidDataException("Invalid PortProxy state JSON.", error); }
    }

    // Held across a whole edit, including netsh calls. Windows releases the lease if the process exits.
    internal FileStream AcquireWriteLease()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    internal void Save(PortProxyState state)
    {
        Validate(state);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, state, PortProxyJsonContext.Default.PortProxyState);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(temp); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static PortProxyState Validate(PortProxyState? state)
    {
        if (state is null || state.SchemaVersion != PortProxyState.Version || state.Groups is null || state.Rules is null)
            throw new InvalidDataException("Invalid or unsupported PortProxy state version.");

        var groupIds = new HashSet<Guid>();
        foreach (var group in state.Groups)
            if (group is null || group.Id == Guid.Empty || !groupIds.Add(group.Id) || string.IsNullOrWhiteSpace(group.Name) ||
                group.Order < 0 || group.Color is not { Length: 7 } color || color[0] != '#' || !color.Skip(1).All(Uri.IsHexDigit))
                throw new InvalidDataException("Invalid PortProxy group.");

        bool ValidArchive(SavedRule? rule) => rule is { Listen: not null, Connect: not null, Note: not null } &&
            (rule.GroupId is null || groupIds.Contains(rule.GroupId.Value)) && rule.Entry.IsValid();

        var keys = new HashSet<RuleKey>();
        foreach (var rule in state.Rules)
            if (!ValidArchive(rule) || !keys.Add(rule.Entry.Key))
                throw new InvalidDataException("Invalid or duplicate PortProxy archive.");

        if (state.PendingOperation is { } pending)
        {
            var before = pending.Before;
            var after = pending.After;
            var archive = pending.Archive;
            if ((before is not null && !before.IsValid()) || (after is not null && !after.IsValid()) ||
                (archive is not null && !ValidArchive(archive)))
                throw new InvalidDataException("Invalid pending PortProxy edit.");

            var valid = (before, after) switch
            {
                // Disable: keep the removed rule as a local archive.
                ({ } removed, null) => archive?.Entry.Key == removed.Key,
                // Enable: restore an existing archive, optionally dropping it after success.
                (null, { } restored) when keys.Contains(restored.Key) =>
                    archive is null || state.Rules.Any(rule => rule == archive && rule.Entry.Key == restored.Key),
                // Add or move with metadata (the original journal format).
                (_, { } updated) => before?.Key != updated.Key && archive?.Entry.Key == updated.Key && !keys.Contains(updated.Key),
                _ => false
            };
            if (!valid)
                throw new InvalidDataException("Invalid pending PortProxy edit.");
        }
        return state;
    }
}
