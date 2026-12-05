using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HuntHelper.Utilities;

internal static class PluginIdentityMigration
{
    private const string PreviousName = "HuntHelperCN";
    private const string MarkerName = ".migrated-from-HuntHelperCN";
    private static readonly Regex PreviousAssembly = new(@"(,\s*)HuntHelperCN(?=\s*(?:[,\]]|$))", RegexOptions.CultureInvariant);

    internal static void CopyIfNeeded(FileInfo configFile, DirectoryInfo dataDirectory)
    {
        var parent = configFile.Directory!;
        var currentName = Path.GetFileNameWithoutExtension(configFile.Name);
        var marker = Path.Combine(dataDirectory.FullName, MarkerName);
        if (currentName.Equals(PreviousName, StringComparison.OrdinalIgnoreCase) || File.Exists(marker)) return;

        var oldConfig = Path.Combine(parent.FullName, PreviousName + ".json");
        var oldDirectory = Path.Combine(parent.FullName, PreviousName);
        if (!File.Exists(oldConfig) && !Directory.Exists(oldDirectory)) return;

        if (File.Exists(oldConfig))
        {
            try { CopyMissing(oldConfig, configFile.FullName, currentName); }
            catch (JsonException ex) { PluginLog.Warning(ex, "旧版 HHT 设置无法解析，保留原件并继续复制狩猎记录"); }
        }

        if (Directory.Exists(oldDirectory))
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = false,
            };
            foreach (var source in Directory.EnumerateFiles(oldDirectory, "*", options))
            {
                if (source.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                var relative = Path.GetRelativePath(oldDirectory, source);
                CopyMissing(source, Path.Combine(dataDirectory.FullName, relative));
            }
        }

        // Write this last so an interrupted copy can resume, and later user deletions stay deleted.
        dataDirectory.Create();
        using var completed = new FileStream(marker, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
    }

    private static void CopyMissing(string source, string destination, string? settingsAssembly = null)
    {
        if (File.Exists(destination)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            if (settingsAssembly == null)
                File.Copy(source, temp);
            else
                CopySettings(source, temp, settingsAssembly);

            try { File.Move(temp, destination); }
            catch (IOException) when (File.Exists(destination)) { /* Another client finished this file first. */ }
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    private static void CopySettings(string source, string destination, string newAssembly)
    {
        using var input = File.OpenText(source);
        using var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None };
        var settings = JObject.Load(reader);
        foreach (var property in settings.Descendants().OfType<JProperty>())
        {
            if (property.Name == "$type" && property.Value.Type == JTokenType.String)
                property.Value = PreviousAssembly.Replace(property.Value.Value<string>()!, match => match.Groups[1].Value + newAssembly);
        }
        File.WriteAllText(destination, settings.ToString(Formatting.Indented));
    }
}
