using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Ordo.App;

public sealed class Settings
{
    public bool Mic { get; set; }                 // both permissions start off until the user gives them
    public bool Control { get; set; }
    public bool WakeOn { get; set; }
    public string WakePhrase { get; set; } = "Hey Watan";
    public bool Speak { get; set; } = true;
    public bool KeepListening { get; set; } = true;
    public bool Floating { get; set; } = true;
    public string Shortcut { get; set; } = "Ctrl+Alt+Space";
    public string Speech { get; set; } = "auto";  // auto, ar, en
    public string Ui { get; set; } = "auto";
    public bool Smart { get; set; }               // sends commands to Google; off until the user gives a key
    public string SmartKey { get; set; } = "";    // encrypted for this Windows user
    public bool SeeScreen { get; set; }
    public double? X { get; set; }
    public double? Y { get; set; }
    public bool Welcomed { get; set; }

    static string _dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ORDO");
    static string FilePath => Path.Combine(_dir, "settings.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Settings Load(string? dir)
    {
        if (dir is not null) _dir = dir;
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); } catch { return new(); }
    }

    public event Action? Changed;
    public void Save()
    {
        try { Directory.CreateDirectory(_dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json)); } catch (IOException) { }
        Changed?.Invoke();
    }

    public static void Log(string line)
    {
        try { Directory.CreateDirectory(_dir); var f = Path.Combine(_dir, "errors.log"); if (new FileInfo(f) is { Exists: true, Length: > 300_000 }) File.Delete(f); File.AppendAllText(f, $"{DateTime.Now:s} {line}\n"); } catch { }
    }

    bool? _arabic;
    public bool Arabic => Ui == "ar" || (Ui != "en" && (_arabic ??= DetectArabic()));
    static bool DetectArabic() =>
        System.Globalization.CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "ar" || System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName == "ar"
        || System.Windows.Forms.InputLanguage.InstalledInputLanguages.Cast<System.Windows.Forms.InputLanguage>().Any(l => l.Culture.TwoLetterISOLanguageName == "ar");

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool StartsWithWindows
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("ORDO") is string; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue("ORDO", $"\"{Environment.ProcessPath}\" --background"); else k.DeleteValue("ORDO", false);
        }
    }
}
