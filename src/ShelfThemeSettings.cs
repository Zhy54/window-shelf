using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WindowShelf {
internal sealed partial class ShelfSettingsForm {
    sealed class ThemeChoice {
        internal string Id, Caption;
        public override string ToString() { return Caption; }
    }

    static ComboBox ThemeCombo(string name, bool fitThemeNames = true) {
        var combo = new ComboBox { Name = name, DropDownStyle = ComboBoxStyle.DropDownList, Width = 226 };
        if (fitThemeNames) {
            combo.DropDown += delegate {
                int width = combo.Width;
                int padding = 6;
                if (combo.Items.Count > combo.MaxDropDownItems) padding += SystemInformation.VerticalScrollBarWidth;
                using (var graphics = combo.CreateGraphics()) {
                    foreach (object item in combo.Items) {
                        int textWidth = TextRenderer.MeasureText(graphics, combo.GetItemText(item), combo.Font,
                            Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                        width = Math.Max(width, textWidth + padding);
                    }
                }
                combo.DropDownWidth = Math.Min(width, Math.Max(combo.Width, Screen.FromControl(combo).WorkingArea.Width));
            };
        }
        return combo;
    }

    static DateTimePicker ThemeTime(string name, int minute, Action<int> change) {
        var input = new DateTimePicker { Name = name, Width = 110, Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm", ShowUpDown = true, Value = DateTime.Today.AddMinutes(minute) };
        input.ValueChanged += delegate { change(input.Value.Hour * 60 + input.Value.Minute); };
        return input;
    }

    static Button ThemeButton(string key, Action clicked) {
        var button = new Button { Name = key, Text = L.T(key), AutoSize = true };
        button.Click += delegate { clicked(); };
        return button;
    }

    static string ThemeName(ShelfTheme theme) {
        if (!String.IsNullOrWhiteSpace(theme.Name)) return theme.Name;
        if (theme.Id == ShelfThemes.Day) return L.T("themeDayPreset");
        if (theme.Id == ShelfThemes.Night) return L.T("themeNightPreset");
        if (theme.Id == ShelfThemes.Paper) return L.T("themePaperPreset");
        if (theme.Id == ShelfThemes.Graphite) return L.T("themeGraphitePreset");
        if (theme.Id == ShelfThemes.ContrastLight) return L.T("themeContrastLightPreset");
        if (theme.Id == ShelfThemes.ContrastDark) return L.T("themeContrastDarkPreset");
        return theme.Id;
    }

    TabPage CreateThemePage() {
        var themes = settings.Themes;
        var page = new SettingsPage(L.T("themeTab"));
        var stack = Stack();
        page.Controls.Add(WithApplyFooter(stack, L.T("themeApply")));
        var rules = Grid();
        stack.Controls.Add(rules);

        var mode = ThemeCombo("themeMode", fitThemeNames: false);
        mode.Items.AddRange(new object[] {
            new ThemeChoice { Id = ShelfThemes.Manual, Caption = L.T("themeManual") },
            new ThemeChoice { Id = ShelfThemes.WindowsApps, Caption = L.T("themeWindowsApps") },
            new ThemeChoice { Id = ShelfThemes.WindowsSystem, Caption = L.T("themeWindowsSystem") },
            new ThemeChoice { Id = ShelfThemes.Schedule, Caption = L.T("themeSchedule") }
        });
        mode.SelectedItem = mode.Items.Cast<ThemeChoice>().First(choice => choice.Id == themes.Mode);
        Row(rules, L.T("themeMode"), mode);
        var manual = ThemeCombo("themeManual");
        var light = ThemeCombo("themeLight");
        var dark = ThemeCombo("themeDark");
        Row(rules, L.T("themeManualPicker"), manual);
        Row(rules, L.T("themeLight"), light);
        Row(rules, L.T("themeDark"), dark);
        var darkStart = ThemeTime("themeDarkStart", themes.DarkStartMinute, value => themes.DarkStartMinute = value);
        var lightStart = ThemeTime("themeLightStart", themes.LightStartMinute, value => themes.LightStartMinute = value);
        Row(rules, L.T("themeDarkStart"), darkStart);
        Row(rules, L.T("themeLightStart"), lightStart);
        Action updateMode = delegate {
            light.Enabled = dark.Enabled = themes.Mode != ShelfThemes.Manual;
            lightStart.Enabled = darkStart.Enabled = themes.Mode == ShelfThemes.Schedule;
        };
        mode.SelectedIndexChanged += delegate { themes.Mode = ((ThemeChoice)mode.SelectedItem).Id; updateMode(); };
        updateMode();
        stack.Controls.Add(Note(L.T("themeRuleNote")));

        var editor = ThemeCombo("themeEditor");
        var editorGrid = Grid();
        Row(editorGrid, L.T("themeEditor"), editor);
        stack.Controls.Add(editorGrid);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        stack.Controls.Add(actions);
        var colors = Grid();
        stack.Controls.Add(colors);
        ShelfTheme selected = null;
        Action refreshColors = PaletteRows(colors, () => selected == null ? settings.Colors : selected.Colors,
            () => selected != null);
        bool refreshing = false;
        Action<string> refreshLists = id => {
            refreshing = true;
            try {
                var choices = new[] { new ThemeChoice { Id = ShelfThemes.Original, Caption = L.T("themeOriginal") } }
                    .Concat(themes.Items.Select(theme => new ThemeChoice { Id = theme.Id, Caption = ThemeName(theme) })).ToArray();
                foreach (var pair in new[] { Tuple.Create(manual, themes.ManualId), Tuple.Create(light, themes.LightId),
                    Tuple.Create(dark, themes.DarkId), Tuple.Create(editor, id) }) {
                    pair.Item1.Items.Clear();
                    pair.Item1.Items.AddRange(choices);
                    pair.Item1.SelectedItem = choices.First(choice => choice.Id == pair.Item2);
                }
            } finally { refreshing = false; }
            if(editor.Tag!=null)((Action)editor.Tag)();
        };
        manual.SelectedIndexChanged += delegate { if (!refreshing) themes.ManualId = ((ThemeChoice)manual.SelectedItem).Id; };
        light.SelectedIndexChanged += delegate { if (!refreshing) themes.LightId = ((ThemeChoice)light.SelectedItem).Id; };
        dark.SelectedIndexChanged += delegate { if (!refreshing) themes.DarkId = ((ThemeChoice)dark.SelectedItem).Id; };

        Action<string, ShelfPalette> add = (defaultName, source) => {
            if(!ColorsValid())return;
            string name = PromptThemeName(themes, null, defaultName);
            if (name == null) return;
            var added = themes.Add(name, source);
            refreshLists(added.Id);
        };
        actions.Controls.Add(ThemeButton("themeNew", () => add(L.T("themeNewName"), null)));
        actions.Controls.Add(ThemeButton("themeCopy", () => {
            add(L.F("themeCopyName", ((ThemeChoice)editor.SelectedItem).Caption), selected == null ? settings.Colors : selected.Colors);
        }));
        var rename = ThemeButton("themeRename", () => {
            if(!ColorsValid())return;
            string name = PromptThemeName(themes, selected, ThemeName(selected));
            if (name == null) return;
            selected.Name = name;
            refreshLists(selected.Id);
        });
        var delete = ThemeButton("themeDelete", () => {
            if (MessageBox.Show(this, L.F("themeDeleteConfirm", ThemeName(selected)), Text,
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            if(!ColorsValid())return;
            themes.Remove(selected);
            refreshLists(ShelfThemes.Original);
        });
        actions.Controls.Add(rename);
        actions.Controls.Add(delete);
        Action refreshEditor = delegate {
            if (editor.SelectedItem == null) return;
            selected = themes.Items.Find(theme => theme.Id == ((ThemeChoice)editor.SelectedItem).Id);
            rename.Enabled = delete.Enabled = selected != null;
            refreshColors();
        };
        editor.SelectedIndexChanged += delegate {
            if(!refreshing && invalidColors.Any(c=>page.Contains(c))){
                refreshing=true;
                editor.SelectedItem=editor.Items.Cast<ThemeChoice>().First(t=>t.Id==(selected==null?ShelfThemes.Original:selected.Id));
                refreshing=false;
                ColorsValid();
                return;
            }
            if(!refreshing)refreshEditor();
        };
        page.Enter += delegate { if(selected==null&&!invalidColors.Any(c=>page.Contains(c)))refreshEditor(); };
        editor.Tag=refreshEditor;
        refreshLists(themes.ManualId);
        return page;
    }

    string PromptThemeName(ShelfThemes themes, ShelfTheme existing, string suggested) {
        using (var dialog = new Form { Text = L.T("themeName"), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, ShowInTaskbar = false, MinimizeBox = false,
            MaximizeBox = false, AutoScaleMode = AutoScaleMode.Dpi, Font = Font, ClientSize = new Size(370, 93) }) {
            var input = new TextBox { Text = suggested, MaxLength = 60, Dock = DockStyle.Top, AccessibleName = L.T("themeName") };
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom, Height = 42 };
            var cancel = new Button { Text = L.T("themeCancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
            var ok = new Button { Text = L.T("themeOK"), AutoSize = true };
            string name = null;
            ok.Click += delegate {
                string value = input.Text.Trim();
                if (value.Length == 0 || String.Equals(value, L.T("themeOriginal"), StringComparison.CurrentCultureIgnoreCase) ||
                    themes.Items.Any(theme => theme != existing && String.Equals(ThemeName(theme), value, StringComparison.CurrentCultureIgnoreCase))) {
                    MessageBox.Show(dialog, L.T("themeNameError"), dialog.Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                name = value;
                dialog.DialogResult = DialogResult.OK;
            };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            dialog.Padding = new Padding(12);
            dialog.Controls.Add(input);
            dialog.Controls.Add(buttons);
            dialog.AcceptButton = ok;
            dialog.CancelButton = cancel;
            input.SelectAll();
            return dialog.ShowDialog(this) == DialogResult.OK ? name : null;
        }
    }
}
}
