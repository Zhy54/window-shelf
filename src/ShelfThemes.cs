using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using Microsoft.Win32;

namespace WindowShelf {
public sealed class ShelfTheme {
    public string Id;
    public string Name;
    public ShelfPalette Colors = new ShelfPalette();
}

public sealed class ShelfThemes {
    public const string Original = "original";
    public const string Day = "day";
    public const string Night = "night";
    internal const string Paper = "warm-paper";
    internal const string Graphite = "graphite";
    internal const string ContrastLight = "contrast-light";
    internal const string ContrastDark = "contrast-dark";
    public const string Manual = "manual";
    public const string WindowsApps = "windows-apps";
    public const string WindowsSystem = "windows-system";
    public const string Schedule = "schedule";

    const int CurrentPresetRevision = 1;
    const string WindowsColorKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    internal const string AppModeValue = "AppsUseLightTheme";
    internal const string SystemModeValue = "SystemUsesLightTheme";
    public string Mode = Manual;
    public string ManualId = Original, LightId = Day, DarkId = Night;
    public int DarkStartMinute = 20 * 60, LightStartMinute = 7 * 60;
    public int PresetRevision;
    public List<ShelfTheme> Items = new List<ShelfTheme> {
        new ShelfTheme { Id = Day },
        new ShelfTheme { Id = Night, Colors = new ShelfPalette {
            Background = "#252932", Header = "#2D333E", Text = "#E0E6EF", Border = "#5D6A7D",
            Active = "#3B4655", Hover = "#323B49", Secondary = "#334459", SecondaryActive = "#425973",
            Accent = "#A7C1E1", Close = "#BCC9DA", CloseHover = "#F0AAAF"
        }}
    };

    static ShelfTheme[] AdditionalPresets() {
        return new[] {
            new ShelfTheme { Id = Paper, Colors = new ShelfPalette {
                Background = "#F5EFDF", Header = "#E9DEC7", Text = "#392F26",
                Active = "#E4D3AD", Hover = "#EEE2CB", Secondary = "#DFE7D8", SecondaryActive = "#CDDDBF",
                Accent = "#775219", Close = "#5D4C38", CloseHover = "#972E34"
            }},
            new ShelfTheme { Id = Graphite, Colors = new ShelfPalette {
                Background = "#242426", Header = "#2D2C30", Text = "#F0EBE5",
                Active = "#48413A", Hover = "#353337", Secondary = "#323D38", SecondaryActive = "#40574B",
                Accent = "#EDB780", Close = "#D4C9BE", CloseHover = "#FF9EA7"
            }},
            new ShelfTheme { Id = ContrastLight, Colors = new ShelfPalette {
                Background = "#FFFFFF", Header = "#E8E8E8", Text = "#000000",
                Active = "#FFDA61", Hover = "#EEEEEE", Secondary = "#D6EEFF", SecondaryActive = "#A9DBFF",
                Accent = "#003080", Close = "#202020", CloseHover = "#8F0010"
            }},
            new ShelfTheme { Id = ContrastDark, Colors = new ShelfPalette {
                Background = "#000000", Header = "#161616", Text = "#FFFFFF",
                Active = "#303000", Hover = "#242424", Secondary = "#00283D", SecondaryActive = "#00445C",
                Accent = "#FFE34D", Close = "#F0F0F0", CloseHover = "#FF8C9B"
            }}
        };
    }

    internal void Normalize() {
        if (Mode != WindowsApps && Mode != WindowsSystem && Mode != Schedule) Mode = Manual;
        var seen = new HashSet<string>(StringComparer.Ordinal) { Original };
        Items = (Items ?? new List<ShelfTheme>()).Where(theme =>
            theme != null && !String.IsNullOrWhiteSpace(theme.Id) && seen.Add(theme.Id)).ToList();
        if (PresetRevision < CurrentPresetRevision) {
            Items.AddRange(AdditionalPresets().Where(theme => seen.Add(theme.Id)));
            PresetRevision = CurrentPresetRevision;
        }
        foreach (var theme in Items) {
            if (theme.Colors == null) theme.Colors = new ShelfPalette();
        }
        ManualId = AvailableId(ManualId);
        LightId = AvailableId(LightId);
        DarkId = AvailableId(DarkId);
        if (DarkStartMinute < 0 || DarkStartMinute >= 1440) DarkStartMinute = 20 * 60;
        if (LightStartMinute < 0 || LightStartMinute >= 1440) LightStartMinute = 7 * 60;
    }

    string AvailableId(string id) {
        return Items.Any(theme => theme.Id == id) ? id : Original;
    }

    internal ShelfTheme Add(string name, ShelfPalette source) {
        var theme = new ShelfTheme {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            Colors = source == null ? new ShelfPalette() : source.Copy()
        };
        Items.Add(theme);
        return theme;
    }

    internal void Remove(ShelfTheme theme) {
        Items.Remove(theme);
        Normalize();
    }

    internal ShelfPalette Resolve(ShelfPalette original, DateTime now) {
        return Resolve(original, now, ReadWindowsValue);
    }

    internal ShelfPalette Resolve(ShelfPalette original, DateTime now, Func<string, object> windowsValue) {
        string id = ManualId;
        if (Mode == Schedule && DarkStartMinute != LightStartMinute) {
            int minute = now.Hour * 60 + now.Minute;
            bool dark = DarkStartMinute < LightStartMinute
                ? minute >= DarkStartMinute && minute < LightStartMinute
                : minute >= DarkStartMinute || minute < LightStartMinute;
            id = dark ? DarkId : LightId;
        } else if (Mode == WindowsApps || Mode == WindowsSystem) {
            var value = windowsValue(Mode == WindowsApps ? AppModeValue : SystemModeValue);
            if (value is int && ((int)value == 0 || (int)value == 1))
                id = (int)value == 0 ? DarkId : LightId;
        }
        var theme = Items.Find(item => item.Id == id);
        return theme == null ? original : theme.Colors;
    }

    static object ReadWindowsValue(string value) {
        try {
            using (var key = Registry.CurrentUser.OpenSubKey(WindowsColorKey, false))
                return key == null ? null : key.GetValue(value);
        } catch (IOException) { return null; }
        catch (SecurityException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }
}
}
