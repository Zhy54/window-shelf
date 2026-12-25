using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;

namespace WindowShelf {
internal sealed class LanguagePack {
    public string Id { get; set; }
    public string Name { get; set; }
    public Dictionary<string, string> Messages { get; set; }
    public override string ToString() { return Name; }
}

internal static class L {
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    static readonly LanguagePack English = BuiltIn("en");
    static readonly LanguagePack Chinese = BuiltIn("zh-CN");
    static LanguagePack active = SystemPack();

    static LanguagePack BuiltIn(string id) {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("WindowShelf.languages." + id + ".json"))
        using (var reader = new StreamReader(stream)) return Json.Deserialize<LanguagePack>(reader.ReadToEnd());
    }

    static LanguagePack SystemPack() {
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? Chinese : English;
    }

    public static string DirectoryFor(string dataDirectory) { return Path.Combine(dataDirectory, "languages"); }

    public static string PrepareDirectory(string dataDirectory) {
        string directory = DirectoryFor(dataDirectory);
        Directory.CreateDirectory(directory);
        string example = Path.Combine(directory, "en.json.example");
        if (!File.Exists(example)) {
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("WindowShelf.languages.en.json"))
            using (var file = new FileStream(example, FileMode.CreateNew, FileAccess.Write))
                source.CopyTo(file);
        }
        return directory;
    }

    public static List<LanguagePack> Available(string dataDirectory) {
        var packs = new List<LanguagePack> { Chinese, English };
        string directory = DirectoryFor(dataDirectory);
        try {
            if (!Directory.Exists(directory)) return packs;
            foreach (string file in Directory.EnumerateFiles(directory, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase)) {
                try {
                    if (new FileInfo(file).Length > 262144) continue;
                    var candidate = Json.Deserialize<LanguagePack>(File.ReadAllText(file));
                    if (candidate == null || String.IsNullOrWhiteSpace(candidate.Id) || candidate.Id.Length > 35 ||
                        candidate.Id.Any(c => !Char.IsLetterOrDigit(c) && c != '-') ||
                        String.IsNullOrWhiteSpace(candidate.Name) || candidate.Name.Length > 80 || candidate.Messages == null ||
                        String.Equals(candidate.Id, "system", StringComparison.OrdinalIgnoreCase) ||
                        packs.Any(p => String.Equals(p.Id, candidate.Id, StringComparison.OrdinalIgnoreCase))) continue;
                    packs.Add(candidate);
                } catch (IOException) { } catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { } catch (InvalidOperationException) { }
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return packs;
    }

    public static void Select(string id, string dataDirectory) {
        if (String.Equals(id, "en", StringComparison.OrdinalIgnoreCase)) active = English;
        else if (String.Equals(id, "zh-CN", StringComparison.OrdinalIgnoreCase)) active = Chinese;
        else if (String.IsNullOrWhiteSpace(id) || String.Equals(id, "system", StringComparison.OrdinalIgnoreCase)) active = SystemPack();
        else active = Available(dataDirectory).Find(p => String.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? SystemPack();
    }

    internal static Dictionary<string,string> Export(){return English.Messages.Keys.ToDictionary(key=>key,key=>T(key));}
    public static string T(string key) {
        string value;
        return active.Messages.TryGetValue(key, out value) && !String.IsNullOrWhiteSpace(value) ? value : English.Messages[key];
    }

    public static string TrayText() {
        string value = T("trayText");
        // .NET Framework NotifyIcon.Text is limited to 63 UTF-16 code units.
        return value.Length <= 63 ? value : English.Messages["trayText"];
    }

    public static string F(string key, params object[] args) {
        try { return String.Format(T(key), args); }
        catch (FormatException) { return String.Format(English.Messages[key], args); }
    }
}
}
