using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace WindowShelf {
internal static class ShelfThemeTests {
    internal static void Run(string parent, List<string> results) {
        var directory = Path.Combine(parent, "theme-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "settings.json");
        const string legacy = "{\"ExpandedWidth\":333,\"Colors\":{\"Text\":\"#203040\",\"ExternalColor\":7},\"ExternalField\":42}";
        File.WriteAllText(path, legacy);
        var settings = AppSettings.Load(directory, true);
        var themes = settings.Themes;
        var now = new DateTime(2026, 12, 14, 0, 0, 0);
        var original = settings.Colors;
        var day = themes.Items.First(item => item.Id == ShelfThemes.Day).Colors;
        var night = themes.Items.First(item => item.Id == ShelfThemes.Night).Colors;
        Check(ReferenceEquals(themes.Resolve(original, now), original) && original.Text == "#203040" &&
            File.ReadAllText(path) == legacy, "legacy custom colors remain active and loading does not rewrite JSON", results);

        var custom = themes.Add("Studio", null);
        custom.Colors.Header = "#654321";
        var copied = themes.Add("Studio copy", custom.Colors);
        copied.Name = "Early morning";
        copied.Colors.Header = "#123456";
        themes.ManualId = copied.Id;
        Check(custom.Colors.Header == "#654321" && copied.Colors.Header == "#123456" &&
            ReferenceEquals(themes.Resolve(original, now), copied.Colors), "create, duplicate, rename, edit and select independent palettes", results);
        themes.LightId = themes.DarkId = copied.Id;
        themes.Remove(copied);
        Check(themes.ManualId == ShelfThemes.Original && themes.LightId == ShelfThemes.Original &&
            themes.DarkId == ShelfThemes.Original, "deleting an assigned theme resets all affected selections to the original", results);

        themes.LightId = ShelfThemes.Day;
        themes.DarkId = ShelfThemes.Night;
        Func<string, object> appDark = name => name == ShelfThemes.AppModeValue ? 0 : 1;
        themes.Mode = ShelfThemes.WindowsApps;
        Check(ReferenceEquals(themes.Resolve(original, now, appDark), night),
            "Windows apps dark uses dark palette even with Windows system light", results);
        themes.Mode = ShelfThemes.WindowsSystem;
        Check(ReferenceEquals(themes.Resolve(original, now, appDark), day),
            "Windows system light uses light palette even with Windows apps dark", results);
        Check(ReferenceEquals(themes.Resolve(original, now, key => null), original) &&
            ReferenceEquals(themes.Resolve(original, now, key => 4), original),
            "missing and invalid Windows mode use manual selection", results);

        themes.Mode = ShelfThemes.Schedule;
        Func<DateTime, ShelfPalette> at = time => themes.Resolve(original, time, key => { throw new Exception("Unexpected registry read."); });
        Check(ReferenceEquals(at(now.AddHours(20).AddMinutes(-1)), day) &&
            ReferenceEquals(at(now.AddHours(20)), night) && ReferenceEquals(at(now.AddDays(1)), night) &&
            ReferenceEquals(at(now.AddDays(1).AddHours(7).AddMinutes(-1)), night) &&
            ReferenceEquals(at(now.AddDays(1).AddHours(7)), day),
            "overnight schedule changes at inclusive start, survives midnight, ends at light start", results);
        Check(ReferenceEquals(at(now.AddHours(23)), night) && ReferenceEquals(at(now.AddDays(1).AddHours(10)), day) &&
            ReferenceEquals(at(now.AddHours(23)), night),
            "schedule recalculates after a skipped interval and a backward clock adjustment", results);
        themes.DarkStartMinute = 8 * 60;
        themes.LightStartMinute = 12 * 60;
        Check(ReferenceEquals(at(now.AddHours(8)), night) && ReferenceEquals(at(now.AddHours(12)), day) &&
            ReferenceEquals(at(now), day), "schedule within one calendar day", results);
        themes.DarkStartMinute = themes.LightStartMinute;
        Check(ReferenceEquals(at(now), original), "equal times use the manual selection", results);

        var json = new JavaScriptSerializer();
        var restarted = json.Deserialize<AppSettings>(json.Serialize(settings));
        restarted.Normalize();
        Check(restarted.Themes.Items.Any(item => item.Id == custom.Id && item.Colors.Header == "#654321") &&
            !restarted.Themes.Items.Any(item => item.Id == copied.Id) && restarted.Themes.Mode == ShelfThemes.Schedule &&
            restarted.Themes.DarkStartMinute == 720 && restarted.Themes.Resolve(restarted.Colors, now).Text == "#203040",
            "theme IDs, deletion, edits, mode and times persist after reload", results);
        restarted.Themes.DarkStartMinute = -1;
        restarted.Themes.LightStartMinute = 1440;
        restarted.Themes.DarkId = "missing";
        restarted.Themes.Normalize();
        Check(restarted.Themes.DarkStartMinute == 1200 && restarted.Themes.LightStartMinute == 420 &&
            restarted.Themes.DarkId == ShelfThemes.Original, "out-of-range schedule and missing theme references are repaired", results);

        var rowStates = new[] { night.Background, night.Header, night.Active, night.Hover, night.Secondary, night.SecondaryActive };
        double textRatio = rowStates.Min(background => Contrast(night.Text, background));
        double glyphRatio = rowStates.Min(background => new[] { night.Close, night.CloseHover, night.Accent }
            .Min(foreground => Contrast(foreground, background)));
        Check(textRatio >= 4.5 && glyphRatio >= 3.0,
            String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "night text minimum {0:F2}:1; count, close, hover-close and accent minimum {1:F2}:1", textRatio, glyphRatio), results);
        ShelfSettingsForm.VerifyThemePage(directory, results);
    }

    static double Contrast(string foreground, string background) {
        double a = Luminance(ColorTranslator.FromHtml(foreground));
        double b = Luminance(ColorTranslator.FromHtml(background));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    static double Luminance(Color color) {
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }

    static double Linear(byte channel) {
        double value = channel / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    internal static void Check(bool condition, string scenario, List<string> results) {
        if (!condition) throw new InvalidOperationException("FAIL: " + scenario);
        results.Add("PASS: " + scenario);
    }
}

internal sealed partial class ShelfSettingsForm {
    internal static void VerifyThemePage(string directory, List<string> results) {
        using (var form = new ShelfSettingsForm(directory, delegate {})) {
            form.Size = form.MinimumSize;
            form.Show();
            foreach (string language in new[] { "zh-CN", "en" }) {
                L.Select(language, directory);
                form.BuildTabs();
                form.tabs.SelectedIndex = 2;
                Application.DoEvents();
                var page = form.tabs.SelectedTab;
                var mode = (ComboBox)page.Controls.Find("themeMode", true).Single();
                var light = (ComboBox)page.Controls.Find("themeLight", true).Single();
                var dark = (ComboBox)page.Controls.Find("themeDark", true).Single();
                var time = (DateTimePicker)page.Controls.Find("themeDarkStart", true).Single();
                var editor = (ComboBox)page.Controls.Find("themeEditor", true).Single();
                var rename = page.Controls.Find("themeRename", true).Single();
                mode.SelectedIndex = 0;
                ShelfThemeTests.Check(!light.Enabled && !time.Enabled, language + " manual mode disables automatic controls", results);
                mode.SelectedIndex = 1;
                ShelfThemeTests.Check(light.Enabled && dark.Enabled && !time.Enabled,
                    language + " Windows app mode enables theme assignments only", results);
                mode.SelectedIndex = 3;
                time.Value = DateTime.Today.AddHours(22).AddMinutes(15);
                light.SelectedIndex = 1;
                dark.SelectedIndex = 2;
                editor.SelectedIndex = 0;
                ShelfThemeTests.Check(time.Enabled && !rename.Enabled && form.settings.Themes.DarkStartMinute == 1335,
                    language + " schedule time entry and original palette protection", results);
                editor.SelectedIndex = 2;
                ShelfThemeTests.Check(rename.Enabled && page.Controls.Find("themeDelete", true).Single().Enabled,
                    language + " named theme can be edited", results);

                var layout = (TableLayoutPanel)page.Controls[0];
                var viewport = (Panel)layout.GetControlFromPosition(0, 0);
                var footer = layout.GetControlFromPosition(0, 1);
                var stack = (FlowLayoutPanel)viewport.Controls[0];
                var palette = (TableLayoutPanel)stack.Controls[stack.Controls.Count - 1];
                var last = palette.GetControlFromPosition(1, palette.RowCount - 1);
                viewport.ScrollControlIntoView(last);
                Application.DoEvents();
                var bounds = new Rectangle(viewport.PointToClient(last.PointToScreen(Point.Empty)), last.Size);
                ShelfThemeTests.Check(viewport.ClientRectangle.Contains(bounds) && viewport.Bottom <= footer.Top,
                    language + " final color swatch scrolls into view while Apply stays visible at minimum size", results);
                form.CommitAppearance();
                var loaded = AppSettings.Load(directory, false);
                ShelfThemeTests.Check(loaded.Themes.Mode == ShelfThemes.Schedule && loaded.Themes.DarkStartMinute == 1335 &&
                    loaded.Themes.LightId == ShelfThemes.Day && loaded.Themes.DarkId == ShelfThemes.Night &&
                    loaded.Colors.Text == "#203040" && form.ReadJson().Contains("ExternalColor"),
                    language + " theme page saves and reloads alongside legacy colors and extension fields", results);
            }
        }
    }
}

partial class ShelfForm {
    internal void VerifyThemePainting(string directory, List<string> results) {
        L.Select("zh-CN", directory);
        ClientSize = new Size(360, 420);
        settings.Themes.Mode = ShelfThemes.Schedule;
        var dark = new DateTime(2026, 12, 14, 23, 0, 0);
        var light = dark.AddHours(10);
        RefreshTheme(dark);
        active = new IntPtr(3);
        using (var bitmap = new Bitmap(32, 32)) {
            using (var graphics = Graphics.FromImage(bitmap)) {
                graphics.FillRectangle(Brushes.SlateGray, 2, 4, 28, 24);
                graphics.DrawRectangle(Pens.AliceBlue, 4, 6, 23, 19);
                graphics.DrawLine(Pens.AliceBlue, 4, 11, 27, 11);
            }
            Model.Windows = new List<WindowItem> {
                new WindowItem { Id = "a", Group = "a", Title = "主屏 · 普通", Icon = bitmap, Handle = new IntPtr(1) },
                new WindowItem { Id = "b", Group = "b", Title = "主屏 · 悬停", Icon = bitmap, Handle = new IntPtr(2) },
                new WindowItem { Id = "c", Group = "c", Title = "副屏 · 当前窗口", Icon = bitmap, Handle = active, Secondary = true },
                new WindowItem { Id = "d1", Group = "d", App = "混合屏幕组", Title = "主屏窗口", Icon = bitmap, Handle = new IntPtr(4) },
                new WindowItem { Id = "d2", Group = "d", App = "混合屏幕组", Title = "副屏窗口", Icon = bitmap, Handle = new IntPtr(5), Secondary = true }
            };
            Model.Pref.GroupOrder.AddRange(new[] { "a", "b", "c", "d" });
            BuildRows();
            hover = rows.FindIndex(row => row.Group == "b");
            Func<string, int> at = group => rows.First(row => row.Group == group).Bounds.Top + 3;
            using (var image = new Bitmap(Width, Height)) {
                DrawToBitmap(image, ClientRectangle);
                ShelfThemeTests.Check(image.GetPixel(10, 4) == C(palette.Header, "#000000") &&
                    image.GetPixel(10, at("a")) == C(palette.Background, "#000000") &&
                    image.GetPixel(10, at("b")) == C(palette.Hover, "#000000") &&
                    image.GetPixel(10, at("c")) == C(palette.SecondaryActive, "#000000") &&
                    image.GetPixel(10, at("d")) == C(palette.Background, "#000000") &&
                    image.GetPixel(Width - 20, at("d")) == C(palette.Secondary, "#000000"),
                    "night palette reaches the header, idle, hover, active secondary and mixed rows in WinForms painting", results);
                image.Save(Path.Combine(directory, "night-palette-fixture.png"));
            }
            Rename(rows[0]);
            editor.Text = "Unsaved alias";
            RefreshTheme(light);
            ShelfThemeTests.Check(editor.Text == "Unsaved alias" && editor.BackColor == BackColor &&
                editor.ForeColor == C(palette.Text, "#000000") && palette.Background == "#F3F4F6",
                "live day transition recolors an open alias editor and preserves its pending text", results);
            FinishRename(false);
            Model.Windows.Clear();
        }
    }
}
}
