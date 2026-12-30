namespace Ordo;

/// What is in front when a step runs. Process is the exe name without ".exe".
public sealed record Scene(string Process = "", string Target = "", bool TypedJustNow = false, string Title = "");

/// Decides which steps need a spoken or clicked "yes" first.
public static class Guard
{
    static readonly string[] Risky =
    [
        "send", "delete", "remove", "erase", "format", "uninstall", "buy", "pay", "purchase", "order", "checkout", "place order", "submit", "publish", "post", "tweet", "transfer", "confirm",
        "sign out", "log out", "discard", "dont save", "reset", "clear all", "empty recycle bin", "shut down", "restart", "replace", "overwrite", "deactivate", "unsubscribe", "share",
        "ارسال", "ارسل", "حذف", "احذف", "ازاله", "مسح", "شراء", "اشتر", "دفع", "ادفع", "طلب", "اطلب", "نشر", "انشر", "تحويل", "تاكيد", "الغاء التثبيت", "تسجيل الخروج", "عدم الحفظ", "تجاهل", "اعاده تعيين", "استبدال", "مشاركه", "الغاء الاشتراك"
    ];
    static readonly HashSet<string> Chats = ["whatsapp", "whatsapp.root", "telegram", "slack", "ms-teams", "teams", "discord", "outlook", "olk", "messenger", "skype", "signal"];
    static readonly string[] ChatSites = ["WhatsApp", "Messenger", "Telegram", "Instagram", "Discord", "Slack", "Microsoft Teams", "واتساب"];
    static readonly HashSet<string> Shells = ["cmd", "powershell", "pwsh", "windowsterminal", "conhost", "openconsole", "regedit"];

    public static bool RiskyName(string name)
    {
        var n = " " + Words.Fold(name) + " ";
        return Risky.Any(r => n.Contains(" " + r + " "));
    }

    /// Null when the step is safe; otherwise the question to ask.
    public static Say? Question(Command c, Scene s)
    {
        var app = s.Process.ToLowerInvariant();
        switch (c.Kind)
        {
            case Kind.Shutdown: return new("أطفي الكمبيوتر؟", "Shut down the computer?");
            case Kind.Restart: return new("أعيد تشغيل الكمبيوتر؟", "Restart the computer?");
            case Kind.SignOut: return new("أسجّل خروجك من ويندوز؟", "Sign you out of Windows?");
            case Kind.EmptyBin: return new("أفضّي سلة المحذوفات؟ ما بترجع الملفات.", "Empty the recycle bin? The files can't be restored.");
            case Kind.Delete: return new("أحذف المحدّد؟", "Delete what's selected?");
            case Kind.Open when RiskyName(c.Arg): return new($"أفتح \"{c.Arg}\"؟", $"Open \"{c.Arg}\"?");
            case Kind.Press when c.Arg is "enter" or "space" && RiskyName(s.Target): return new($"أضغط على \"{s.Target}\"؟", $"Click \"{s.Target}\"?");
            case Kind.Click or Kind.DoubleClick or Kind.Number when RiskyName(s.Target): return new($"أضغط على \"{s.Target}\"؟", $"Click \"{s.Target}\"?");
            case Kind.Press:
                var keys = c.Arg.Split('+');
                if (c.Arg == "send") return new("أرسلها؟", "Send it?");
                if (keys[^1] == "delete") return new("أحذف المحدّد؟", "Delete what's selected?");
                if (c.Arg == "ctrl+enter" || (c.Arg is "enter" or "alt+s" && Chats.Contains(app)) || (c.Arg == "enter" && ChatSites.Any(x => s.Title.Contains(x, StringComparison.OrdinalIgnoreCase)))) return new("أرسلها؟", "Send it?");
                if (keys[^1] == "enter" && Chats.Contains(app)) return new("أرسلها؟", "Send it?");
                if (keys[^1] == "enter" && Shells.Contains(app)) return new("أنفّذ هالأمر؟", "Run this command?");
                if (app == "olk" || app == "outlook") if (c.Arg is "alt+s" or "ctrl+enter") return new("أرسلها؟", "Send it?");
                return null;
            case Kind.Type when Shells.Contains(app) && c.Arg.Contains('\n'): return new("أنفّذ هالأمر؟", "Run this command?");
            default: return null;
        }
    }
}
