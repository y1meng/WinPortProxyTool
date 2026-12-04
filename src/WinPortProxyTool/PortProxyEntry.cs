using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace WinPortProxyTool;

internal readonly record struct ListenKey(string Mode, string Address, string Port);
internal readonly record struct RuleKey(ListenKey Listen, string TargetAddress, string TargetPort);

internal sealed record PortProxyEntry(string Mode, string ListenAddress, string ListenPort, string TargetAddress, string TargetPort)
{
    internal bool ListenIsIpv6 => Mode[1] == '6';
    internal bool TargetIsIpv6 => Mode[^1] == '6';
    internal ListenKey ListenKey => new(Mode, AddressKey(ListenAddress, ListenIsIpv6), NormalizePort(ListenPort));
    internal RuleKey Key => new(ListenKey, NormalizeAddress(TargetAddress), NormalizePort(TargetPort));

    internal bool IsValid() => (Mode is "v4tov4" or "v4tov6" or "v6tov4" or "v6tov6") &&
        TryAddress(ListenAddress, out _, out _) && TryAddress(TargetAddress, out _, out _) &&
        TryPort(ListenPort, out _) && TryPort(TargetPort, out _);

    internal static bool TryAddress(string? value, out string normalized, out bool? isIpv6)
    {
        normalized = (value ?? "").Trim();
        isIpv6 = null;
        if (normalized.Any(character => char.IsWhiteSpace(character) || char.IsControl(character) || character is '"' or '='))
            return false;
        if (normalized == "*")
            return true;
        var literal = normalized.StartsWith('[') && normalized.EndsWith(']') ? normalized[1..^1] : normalized;
        if (!literal.Contains('[') && !literal.Contains(']') && IPAddress.TryParse(literal, out var address))
        {
            normalized = address.ToString();
            isIpv6 = address.AddressFamily == AddressFamily.InterNetworkV6;
            return true;
        }
        return Uri.CheckHostName(normalized) == UriHostNameType.Dns;
    }

    internal static bool TryPort(string? value, out string normalized)
    {
        normalized = (value ?? "").Trim();
        if (ushort.TryParse(normalized, NumberStyles.None, CultureInfo.InvariantCulture, out var port))
        {
            normalized = port.ToString(CultureInfo.InvariantCulture);
            return true;
        }
        return normalized.Any(char.IsAsciiLetter) &&
            normalized.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
    }

    private static string AddressKey(string value, bool ipv6)
    {
        var address = NormalizeAddress(value);
        return address == "*" ? (ipv6 ? "::" : "0.0.0.0") : address;
    }

    private static string NormalizeAddress(string value) => TryAddress(value, out var address, out _) ? address.ToLowerInvariant() : value;
    private static string NormalizePort(string value) => TryPort(value, out var port) ? port.ToLowerInvariant() : value;
}
