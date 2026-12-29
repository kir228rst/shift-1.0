using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

public enum PlayState { Check, Ready, Download }

// Local availability is checked without starting a game or contacting a store.
public static class Availability {
    static bool HasHandler(string scheme) {
        try {
            var key = @"HKEY_CLASSES_ROOT\" + scheme + @"\shell\open\command";
            var command = Registry.GetValue(key,"","") as string;
            if (string.IsNullOrWhiteSpace(command)) return false;
            var path = Regex.Match(command.TrimStart(), "^\"?([^\"]+?\\.exe)(?:\"|\\s|$)", RegexOptions.IgnoreCase);
            return path.Success && File.Exists(Environment.ExpandEnvironmentVariables(path.Groups[1].Value));
        } catch { return false; }
    }

    static bool LocalTarget(string file) {
        if (!File.Exists(file) || !Library.Local(file)) return false;
        if (!file.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)) return true;
        object shell = null, link = null;
        try {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            shell = Activator.CreateInstance(type);
            link = type.InvokeMember("CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,null,shell,new object[]{ file });
            var target = link.GetType().InvokeMember("TargetPath",System.Reflection.BindingFlags.GetProperty,null,link,null) as string;
            return !string.IsNullOrWhiteSpace(target) && File.Exists(Environment.ExpandEnvironmentVariables(target));
        } catch { return false; }
        finally {
            if (link != null) System.Runtime.InteropServices.Marshal.ReleaseComObject(link);
            if (shell != null) System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
        }
    }

    static string Inspect(Game game) {
        if (game.Platform == "Windows")
            return LocalTarget(game.Target) ? null : "Проверьте файл или ярлык";
        if (game.Platform == "Epic Games") {
            if (!HasHandler("com.epicgames.launcher")) return "Проверьте клиент Epic Games";
            if (!File.Exists(game.Icon) || !Directory.Exists(game.Folder) ||
                !string.Equals(Path.GetExtension(game.Icon),".exe",StringComparison.OrdinalIgnoreCase))
                return "Проверьте файлы в Epic Games";
            return null;
        }
        if (game.Platform == "Steam") {
            if (!HasHandler("steam")) return "Проверьте клиент Steam";
            if (!game.Installed) return null;
            if (!Directory.Exists(game.Folder) || !File.Exists(game.Manifest))
                return "Проверьте файлы в Steam";
            try {
                string data = File.ReadAllText(game.Manifest);
                var flags = Regex.Match(data,"\"StateFlags\"\\s*\"(\\d+)\"",RegexOptions.IgnoreCase);
                if (flags.Groups[1].Value != "4") return "Проверьте обновления в Steam";
                if (!Directory.EnumerateFileSystemEntries(game.Folder).Any()) return "Проверьте файлы в Steam";
            } catch { return "Проверьте установку в Steam"; }
            return null;
        }
        return "Проверьте установку";
    }

    public static void Check(Game game) {
        string issue = Inspect(game);
        game.State = issue!=null ? PlayState.Check : game.Installed ? PlayState.Ready :
            game.Platform=="Steam" ? PlayState.Download : PlayState.Check;
        game.Status = game.State==PlayState.Ready ? "Готово к запуску" :
            game.State==PlayState.Download ? "Нужна установка" : issue ?? "Обновите библиотеку";
    }
}

internal sealed class PlayFilter {
    public PlayState? Scope = PlayState.Ready;
    public bool AllTags, Favorites;
    public List<string> Tags = new List<string>();
    public string Exclude;
    public const string Untagged = "Без тегов";

    public PlayFilter Copy() {
        var copy = (PlayFilter)MemberwiseClone();
        copy.Tags = new List<string>(Tags);
        return copy;
    }

    public static string[] GameTags(Game g) {
        return (g.E.Types ?? "").Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries)
            .Select(t=>t.Trim()).Where(t=>t.Length>0).Distinct(StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
    public static IEnumerable<string> Keys(Game g) {
        string[] labels = GameTags(g);
        return labels.Length==0 ? new[]{Untagged} : labels;
    }
    public int Hits(Game g) {
        return Tags.Count==0 ? 0 : Tags.Intersect(Keys(g),StringComparer.CurrentCultureIgnoreCase).Count();
    }
    public bool Eligible(Game g) {
        return !g.Tool && !g.E.Hidden && g.Id!=Exclude && (!Favorites || g.E.Star);
    }
    public bool TagsMatch(Game g) {
        if (Tags.Count==0) return true;
        int n=Hits(g);
        return AllTags ? n==Tags.Count : n>0;
    }
    public bool Includes(Game g) {
        return Eligible(g) && (Scope==null || Scope==g.State) && TagsMatch(g);
    }
    public List<Game> Results(IEnumerable<Game> library) {
        return library.Where(Includes).OrderByDescending(Hits)
            .ThenByDescending(g=>g.State==PlayState.Ready).ThenBy(g=>g.Name).ToList();
    }
}

// Shuffle each group once, preferring games matching more of the selected tags.
// Even when the next cycle starts, it never immediately repeats the previous game.
internal sealed class PickDeck {
    readonly Random random = new Random();
    readonly Queue<Game> deck = new Queue<Game>();
    public List<Game> Matches = new List<Game>();
    public Game Current;
    PlayFilter filter;
    public void Reset(IEnumerable<Game> games, PlayFilter criteria, Game avoid) {
        filter = criteria;
        Matches = criteria.Results(games);
        deck.Clear();
        Current = avoid;
        Next();
    }
    public void Next() {
        if (Matches.Count == 0) { Current=null; return; }
        if (deck.Count == 0) {
            var order = Matches.OrderByDescending(g=>filter.Hits(g))
                .ThenByDescending(g=>g.State==PlayState.Ready).ThenBy(g=>random.Next()).ToList();
            if (order.Count>1 && order[0]==Current) {
                var old = order[0];
                order.RemoveAt(0);
                order.Add(old);
            }
            foreach (Game g in order) deck.Enqueue(g);
        }
        Current=deck.Dequeue();
    }
}
