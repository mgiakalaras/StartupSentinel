using System;
using System.IO;
using System.Diagnostics;

namespace StartupCleaner.Services;

public static class CommandInfoService
{
    public static string GetPublisherFromCommand(string command)
    {
        var exePath = TryExtractExecutablePath(command);
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            return "Unknown";

        try
        {
            var info = FileVersionInfo.GetVersionInfo(exePath);
            return string.IsNullOrWhiteSpace(info.CompanyName) ? "Unknown" : info.CompanyName.Trim();
        }
        catch
        {
            return "Unknown";
        }
    }

    public static bool IsProbablyMicrosoftOrSystemItem(string name, string command, string publisher)
    {
        var combined = $"{name} {command} {publisher}".ToLowerInvariant();

        return combined.Contains("microsoft")
               || combined.Contains(@"\windows\")
               || combined.Contains("windows defender")
               || combined.Contains("securityhealth")
               || combined.Contains("onedrive");
    }

    public static string? TryExtractExecutablePath(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return null;

        var expanded = Environment.ExpandEnvironmentVariables(command.Trim());

        if (expanded.StartsWith('"'))
        {
            var closingQuote = expanded.IndexOf('"', 1);
            if (closingQuote > 1)
                return expanded[1..closingQuote];
        }

        var exeIndex = expanded.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIndex >= 0)
        {
            return expanded[..(exeIndex + 4)].Trim();
        }

        var firstSpace = expanded.IndexOf(' ');
        return firstSpace > 0 ? expanded[..firstSpace].Trim() : expanded;
    }
}
