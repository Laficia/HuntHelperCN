using HuntHelper.Utilities;
using Newtonsoft.Json.Linq;

internal static class PluginIdentityChecks
{
    internal static readonly (string Name, Action Run)[] Tests =
    [
        ("identity migration preserves macros and unknown settings while rebinding old CLR types", Settings),
        ("identity migration copies both trains, backups and maps only once and keeps newer files", Data),
        ("identity migration resumes a partial copy without replacing newer data", Retry),
        ("a missing or malformed old config does not prevent loading independent train records", MissingOrMalformed),
    ];

    private const string Legacy = "HuntHelperCN";
    private const string Current = "RankA helper";

    private static void Migrate(string root) => PluginIdentityMigration.CopyIfNeeded(
        new FileInfo(Path.Combine(root, Current + ".json")), new DirectoryInfo(Path.Combine(root, Current)));

    private static string Write(string root, string relative, string contents)
    {
        var path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents);
        return path;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Settings()
    {
        using var temp = new TemporaryDirectory();
        const string macro = "/sh 来自 HuntHelperCN, HuntHelperCN 的车 <flag>";
        var settings = new JObject
        {
            ["$type"] = "HuntHelper.Configuration, HuntHelperCN",
            ["child"] = new JObject { ["$type"] = "HuntHelper.X,HuntHelperCN, Version=1.0.0.44" },
            ["generic"] = new JObject { ["$type"] = "List`1[[HuntHelper.X, HuntHelperCN]], System.Private.CoreLib" },
            ["other"] = new JObject { ["$type"] = "Other.X, HuntHelperCN.Tools" },
            ["macro"] = macro,
            ["opaque"] = "2026-12-05T07:12:03.1200+08:00",
        };
        var original = settings.ToString();
        var previousPath = Write(temp.Path, Legacy + ".json", original);
        Migrate(temp.Path);
        using var input = File.OpenText(Path.Combine(temp.Path, Current + ".json"));
        using var json = new Newtonsoft.Json.JsonTextReader(input) { DateParseHandling = Newtonsoft.Json.DateParseHandling.None };
        var actual = JObject.Load(json);
        settings["$type"] = "HuntHelper.Configuration, RankA helper";
        settings["child"]!["$type"] = "HuntHelper.X,RankA helper, Version=1.0.0.44";
        settings["generic"]!["$type"] = "List`1[[HuntHelper.X, RankA helper]], System.Private.CoreLib";
        Require(JToken.DeepEquals(settings, actual), "Only old assembly names in type metadata should change");
        Require(File.ReadAllText(previousPath) == original, "Previous settings changed");
    }

    private static void Data()
    {
        using var temp = new TemporaryDirectory();
        var oldDir = Path.Combine(temp.Path, Legacy);
        var newDir = Path.Combine(temp.Path, Current);
        string[] files = ["HuntTrain.json", "SRankTrain.json", "Backups/HuntTrain/a.json", "Backups/SRankTrain/s.json",
                          "MapImages/map.jpg", "addonconfig.json", "ScanRoutes.json"];
        foreach (var file in files) Write(oldDir, file, file);
        Write(oldDir, "download.tmp", "partial");
        Write(temp.Path, Legacy + ".json", "{}");
        var existing = Write(temp.Path, Current + ".json", "{\"keep\": true}");
        Write(newDir, "SRankTrain.json", "my newer train");
        Migrate(temp.Path);
        Require(File.ReadAllText(existing) == "{\"keep\": true}", "Existing configuration was overwritten");
        Require(File.ReadAllText(Path.Combine(newDir, "SRankTrain.json")) == "my newer train", "A newer S train changed");
        foreach (var file in files.Where(f => f != "SRankTrain.json"))
            Require(File.ReadAllText(Path.Combine(newDir, file)) == file, "Missing or changed data: " + file);
        Require(!File.Exists(Path.Combine(newDir, "download.tmp")), "Partial file copied");
        File.Delete(Path.Combine(newDir, "Backups/HuntTrain/a.json"));
        Migrate(temp.Path);
        Require(!File.Exists(Path.Combine(newDir, "Backups/HuntTrain/a.json")), "Deleted backup was resurrected");
        Require(File.Exists(Path.Combine(oldDir, "Backups/HuntTrain/a.json")), "Old data removed");
    }

    private static void Retry()
    {
        using var temp = new TemporaryDirectory();
        var oldDir = Path.Combine(temp.Path, Legacy);
        var newDir = Path.Combine(temp.Path, Current);
        Write(oldDir, "Backups/SRankTrain/keep.json", "previous snapshot");
        var blockingFile = Write(newDir, "Backups", "fixture");
        var interrupted = false;
        try { Migrate(temp.Path); }
        catch (IOException) { interrupted = true; }
        Require(interrupted, "Expected interrupted copy");
        File.Delete(blockingFile);
        Migrate(temp.Path);
        Require(File.ReadAllText(Path.Combine(newDir, "Backups/SRankTrain/keep.json")) == "previous snapshot",
                "Interrupted migration did not resume");
    }

    private static void MissingOrMalformed()
    {
        using var temp = new TemporaryDirectory();
        Migrate(temp.Path);
        Require(!Directory.Exists(Path.Combine(temp.Path, Current)), "New installs should not create a migration marker");
        var previous = Write(temp.Path, Legacy + ".json", "{broken json");
        Write(Path.Combine(temp.Path, Legacy), "HuntTrain.json", "[]");
        Migrate(temp.Path);
        Require(!File.Exists(Path.Combine(temp.Path, Current + ".json")), "Invalid config was imported");
        Require(File.ReadAllText(previous) == "{broken json", "Damaged original was overwritten");
        Require(File.ReadAllText(Path.Combine(temp.Path, Current, "HuntTrain.json")) == "[]", "Healthy records missing");
    }
}
