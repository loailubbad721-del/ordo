using System.Diagnostics;
using Microsoft.Win32;

namespace Ordo.App;

/// Finds installed programs by spoken name and opens them, or brings them forward if already running.
public sealed class Apps
{
    sealed record Known(string Words, string Name, string Exe, string Args = "");
    static readonly Known[] Table =
    [
        new("word|microsoft word|ms word|وورد|ورد|الوورد|مايكروسوفت وورد", "Word", "winword", "/w"), new("excel|microsoft excel|اكسل|اكسيل|الاكسل", "Excel", "excel"), new("powerpoint|power point|بوربوينت|باوربوينت|بور بوينت|باور بوينت", "PowerPoint", "powerpnt"),
        new("paint|ms paint|microsoft paint|الرسام|رسام|بينت|الرسم", "Paint", "mspaint"), new("photoshop|adobe photoshop|photo shop|فوتوشوب|الفوتوشوب|فوتو شوب|الفوتو شوب", "Adobe Photoshop", "photoshop"), new("illustrator|adobe illustrator|اليستريتور|الستريتور", "Adobe Illustrator", "illustrator"),
        new("premiere|premiere pro|بريمير|البريمير", "Adobe Premiere Pro", "adobe premiere pro"), new("after effects|افتر افكت|افتر افكتس", "Adobe After Effects", "afterfx"), new("capcut|cap cut|كاب كت", "CapCut", "capcut"),
        new("chrome|google chrome|كروم|جوجل كروم|الكروم", "Google Chrome", "chrome"), new("edge|microsoft edge|ايدج|الايدج", "Microsoft Edge", "msedge"), new("firefox|فايرفوكس|فاير فوكس", "Firefox", "firefox"),
        new("browser|web browser|internet|المتصفح|متصفح|الانترنت|النت", "browser:", ""),
        new("notepad|note pad|المفكره|مفكره|نوت باد|نوتباد", "Notepad", "notepad"), new("calculator|the calculator|الحاسبه|حاسبه|الاله الحاسبه|اله حاسبه", "Calculator", "calculatorapp", ""), new("wordpad|word pad|وورد باد", "WordPad", "wordpad"),
        new("file explorer|explorer|files|my files|الملفات|ملفات|ملفاتي|مستكشف الملفات", "File Explorer", "explorer"), new("downloads|my downloads|التنزيلات|التحميلات", "shell:Downloads", ""), new("documents|my documents|المستندات", "shell:Personal", ""), new("pictures|my pictures|الصور|صوري", "shell:My Pictures", ""),
        new("settings|windows settings|الاعدادات|اعدادات|الضبط", "ms-settings:", ""), new("task manager|مدير المهام|اداره المهام", "Task Manager", "taskmgr"), new("control panel|لوحه التحكم", "Control Panel", "control"),
        new("snipping tool|اداه القص", "Snipping Tool", "snippingtool"), new("camera|الكاميرا|كاميرا", "Camera", "windowscamera"), new("store|microsoft store|المتجر", "Microsoft Store", "winstore.app"), new("spotify|سبوتيفاي", "Spotify", "spotify"),
        new("whatsapp|whats app|واتساب|الواتساب|واتس اب|الواتس|واتس", "WhatsApp", "whatsapp"), new("telegram|تيليجرام|تلجرام|تليجرام|تلغرام", "Telegram", "telegram"), new("discord|ديسكورد", "Discord", "discord"), new("steam|ستيم", "Steam", "steam"), new("vlc|في ال سي", "VLC media player", "vlc"),
        new("visual studio code|vs code|vscode|في اس كود", "Visual Studio Code", "code"), new("claude|كلود", "Claude", "claude"), new("command prompt|cmd|موجه الاوامر", "Command Prompt", "cmd"), new("terminal|windows terminal|التيرمنال", "Terminal", "windowsterminal"), new("outlook|اوتلوك", "Outlook", "olk"),
    ];

    volatile List<(string name, string id)> _all = [];
    public int Count => _all.Count;

    /// "الحاسمة" is close enough to "الحاسبة".
    static Known? Sounds(string f) => f.Length < 5 || !Words.IsArabic(f) ? null
        : Table.SelectMany(k => k.Words.Split('|').Where(w => w.Length >= 5 && w[0] == f[0]).Select(w => (k, m: 1 - (double)Words.Distance(f, w) / Math.Max(f.Length, w.Length)))).Where(x => x.m >= .74).OrderByDescending(x => x.m).Select(x => x.k).FirstOrDefault();

    public bool Knows(string spoken) => Look(spoken) is not null || Installed(spoken) is not null;

    static Known? Look(string spoken)
    {
        var f = Words.Fold(spoken);
        return Table.FirstOrDefault(k => k.Words.Split('|').Contains(f)) ?? Sounds(f) ?? (f.StartsWith("ال") ? Table.FirstOrDefault(k => k.Words.Split('|').Contains(f[2..])) : null);
    }

    /// Everything the Start menu can open, desktop and Store apps alike.
    public void Refresh()
    {
        var t = new Thread(() =>
        {
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!; var list = new List<(string, string)>();
                foreach (dynamic i in shell.NameSpace("shell:AppsFolder").Items()) list.Add(((string)i.Name, (string)i.Path));
                _all = list;
            }
            catch (Exception e) { Settings.Log("apps: " + e.Message); }
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(8000);
    }

    public (string name, string id)? Installed(string wanted)
    {
        var best = _all.Select(a => (a, s: Words.Match(wanted, a.name) - (Words.Fold(a.name).Contains("uninstall") ? .5 : 0))).OrderByDescending(x => x.s).ThenBy(x => x.a.name.Length).FirstOrDefault();
        return best.s >= .6 ? best.a : null;
    }

    public static IntPtr Running(string spoken)
    {
        var k = Look(spoken); var best = IntPtr.Zero; var top = .6;
        foreach (var w in Native.Windows())
        {
            var exe = Native.ProcessName(w); var title = Native.Title(w);
            if (k is { Exe.Length: > 0 } && exe.Equals(k.Exe, StringComparison.OrdinalIgnoreCase) && (k.Exe != "explorer" || Native.Class(w) == "CabinetWClass")) return w;
            if (k?.Name == "browser:" && Browsers.Contains(exe.ToLowerInvariant())) return w;
            var s = Math.Max(Words.Match(k?.Name ?? spoken, title), Words.Match(k?.Name ?? spoken, exe)); if (s > top) { top = s; best = w; }
        }
        return best;
    }

    public static readonly HashSet<string> Browsers = ["chrome", "msedge", "firefox", "brave", "opera", "vivaldi"];

    static string? AppPath(string exe)
    {
        foreach (var root in (RegistryKey[])[Registry.CurrentUser, Registry.LocalMachine]) { using var k = root.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\App Paths\{exe}.exe"); if (k?.GetValue("") is string p && p.Length > 0) return p.Trim('"'); }
        return null;
    }

    static void Start(string file, string args = "") => Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true })?.Dispose();

    /// The name that was opened and its window, or null if nothing by that name is installed.
    public (string name, IntPtr window)? Open(string spoken, CancellationToken ct)
    {
        var k = Look(spoken); var open = Running(spoken);
        if (open != IntPtr.Zero) { Native.Activate(open); return (k?.Name.TrimEnd(':') is { } n && !n.Contains(':') ? n : spoken, open); }
        var before = Native.Windows().ToHashSet(); string name;
        if (k?.Name == "browser:") { name = "browser"; Start("https://www.google.com"); }
        else if (k is not null && (k.Name.StartsWith("shell:") || k.Name == "ms-settings:")) { name = spoken; if (k.Name[0] == 's') Start("explorer.exe", k.Name); else Start(k.Name); }
        else if (k is { Args.Length: > 0 } && AppPath(k.Exe) is string path) { name = k.Name; Start(path, k.Args); }
        else
        {
            var hit = Installed(k?.Name ?? spoken); if (hit is null) { Refresh(); hit = Installed(k?.Name ?? spoken); }
            if (hit is { } h) { name = h.name; Start("explorer.exe", "shell:AppsFolder\\" + h.id); }
            else if (k is { Exe.Length: > 0 }) { name = k.Name; try { Start(AppPath(k.Exe) ?? k.Exe + ".exe"); } catch (System.ComponentModel.Win32Exception) { return null; } }
            else return null;
        }
        for (var i = 0; i < 150; i++)
        {
            if (ct.WaitHandle.WaitOne(200)) ct.ThrowIfCancellationRequested();
            var fresh = Native.Windows().Where(w => !before.Contains(w)).ToList();
            var w = fresh.FirstOrDefault(w => k is { Exe.Length: > 0 } ? Native.ProcessName(w).Equals(k.Exe, StringComparison.OrdinalIgnoreCase) || Words.Match(k.Name, Native.Title(w)) > .6 : true);
            if (w == IntPtr.Zero && i > 20) w = fresh.FirstOrDefault();
            if (w == IntPtr.Zero || Native.Bounds(w).Width < 200) continue;                 // skip splash screens
            ct.WaitHandle.WaitOne(700); if (!Native.IsWindow(w)) continue;
            Native.Activate(w); ct.ThrowIfCancellationRequested(); return (name, w);
        }
        return (name, IntPtr.Zero);
    }
}
