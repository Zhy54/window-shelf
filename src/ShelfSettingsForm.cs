using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace WindowShelf {
// Batch child layout while WinForms propagates tab visibility to every descendant.
internal sealed class SettingsPage : TabPage {
    Size measured;
    Font measuredFont;
    public SettingsPage(string text):base(text){}
    static void Batch(Control parent,List<Control> pending) {
        parent.SuspendLayout();
        pending.Add(parent);
        foreach(Control c in parent.Controls)
            if(c is Panel || c is GroupBox)Batch(c,pending);
    }
    protected override void SetVisibleCore(bool value) {
        if(value==Visible){base.SetVisibleCore(value);return;}
        var pending=new List<Control>();
        Batch(this,pending);
        try {base.SetVisibleCore(value);}
        finally {
            bool resized=value && (measured!=ClientSize || measuredFont!=Font || !IsHandleCreated);
            for(int i=pending.Count-1;i>=0;i--)pending[i].ResumeLayout(resized);
            if(value&&IsHandleCreated){measured=ClientSize;measuredFont=Font;}
        }
    }
}

internal sealed partial class ShelfSettingsForm : Form {
    readonly string settingsPath;
    readonly string dataDirectory;
    readonly Action reload;
    readonly AppSettings settings;
    readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(17, 6) };
    CheckBox startup, highest;
    Button applyStartup;
    Label startupStatus;
    string originalJson;
    ShelfStartup startupState;
    bool updatingStartup, buildingTabs, readingStartup;
    DateTime retryStartupAfter;
    int startupGeneration;
    readonly List<Control> buildingPanels=new List<Control>();
    T Prepare<T>(T panel) where T:Control {
        panel.SuspendLayout();
        buildingPanels.Add(panel);
        return panel;
    }

    public ShelfSettingsForm(string dataDirectory, Action reload) {
        this.dataDirectory = dataDirectory;
        settingsPath = Path.Combine(dataDirectory, "settings.json");
        this.reload = reload;
        originalJson = ReadJson();
        settings = AppSettings.Load(dataDirectory, false);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Microsoft YaHei UI", 10);
        ClientSize = new Size(625, 594);
        MinimumSize = new Size(530, 410);
        Controls.Add(tabs);
        preload.Tick+=PreloadTick;
        Shown+=delegate{preload.Start();};
        Disposed+=delegate{preload.Dispose();pendingHandles.Clear();};
        BuildTabs();
        tabs.SelectedIndexChanged += async delegate {
            if (!buildingTabs && tabs.SelectedIndex==1 && startupState==null &&
                !updatingStartup && !readingStartup && DateTime.UtcNow>=retryStartupAfter)
                await RefreshStartup();
        };
        FormClosing += delegate(object sender, FormClosingEventArgs e) { if (updatingStartup) e.Cancel = true; };
    }

    // Realize the larger hidden pages between input events. Keep each slice short,
    // never select a tab, and leave the task scheduler untouched until requested.
    readonly System.Windows.Forms.Timer preload=new System.Windows.Forms.Timer {Interval=16};
    readonly Queue<Control> pendingHandles=new Queue<Control>();
    void QueueInputs(Control parent){
        pendingHandles.Enqueue(parent);
        foreach(Control child in parent.Controls) QueueInputs(child);
    }
    void PreloadTick(object sender,EventArgs e){
        if(!Visible||IsDisposed||Disposing){preload.Stop();return;}
        var watch=Stopwatch.StartNew();
        while(pendingHandles.Count>0&&watch.ElapsedMilliseconds<5){
            var c=pendingHandles.Dequeue();
            if(!c.IsDisposed&&!c.IsHandleCreated){var handle=c.Handle;}
        }
        if(pendingHandles.Count==0)preload.Stop();
    }
    void BuildTabs() {
        preload.Stop();
        pendingHandles.Clear();
        buildingTabs = true;
        tabs.SuspendLayout();
        try {
            Text = L.T("settingsTitle");
            foreach (TabPage page in tabs.TabPages.Cast<TabPage>().ToArray()) page.Dispose();
            startupGeneration++;
            startupState=null;
            readingStartup=false;
            retryStartupAfter=DateTime.MinValue;
            tabs.TabPages.Add(CreateAppearance());
            tabs.TabPages.Add(CreateStartup());
            tabs.TabPages.Add(CreateThemePage());
            tabs.TabPages.Add(CreateSideOptions());
            tabs.TabPages.Add(CreateAbout());
        } finally {
            for(int i=buildingPanels.Count-1;i>=0;i--)buildingPanels[i].ResumeLayout(true);
            buildingPanels.Clear();
            tabs.ResumeLayout();
            buildingTabs = false;
        }
        QueueInputs(tabs.TabPages[2]);
        QueueInputs(tabs.TabPages[3]);
        if(Visible)preload.Start();
    }

    FlowLayoutPanel Stack() {
        return Prepare(new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, AutoScrollMargin = new Size(0, 18),
            FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(14), BackColor = SystemColors.Window });
    }

    TableLayoutPanel Grid() {
        var table = Prepare(new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0) });
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        return table;
    }

    static void Row(TableLayoutPanel table, string label, Control input) {
        int row = table.RowCount++;
        table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 5, 18, 5) }, 0, row);
        input.AccessibleName = label;
        table.Controls.Add(input, 1, row);
    }

    static Label Note(string text) {
        return new Label { Text = text, AutoSize = true, MaximumSize = new Size(465, 0),
            Margin = new Padding(0, 6, 0, 10), ForeColor = SystemColors.ControlText };
    }

    static NumericUpDown Number(TableLayoutPanel grid, string label, int value, int min, int max, Action<int> change) {
        var input = new NumericUpDown { Minimum = min, Maximum = max, Value = value, Width = 120 };
        input.ValueChanged += delegate { change((int)input.Value); };
        Row(grid, label, input);
        return input;
    }

    TabPage CreateAppearance() {
        var page = new SettingsPage(L.T("appearance"));
        var stack = Stack();
        page.Controls.Add(WithApplyFooter(stack, L.T("applyAppearance")));

        var grid = Grid();
        AddLanguageChoice(grid);
        Number(grid, L.T("width"), settings.ExpandedWidth, 220, 800, value => settings.ExpandedWidth = value);
        var fontSize = Number(grid, L.T("fontSize"), settings.FontSize, 10, 28, value => settings.FontSize = value);
        var rowHeight = Number(grid, L.T("rowHeight"), settings.RowHeight, 28, 96, value => settings.RowHeight = value);
        Number(grid, L.T("headerHeight"), settings.HeaderHeight, 28, 64, value => settings.HeaderHeight = value);
        var font = new TextBox { Text = settings.FontFamily, Width = 180 };
        font.TextChanged += delegate { settings.FontFamily = font.Text; };
        Row(grid, L.T("font"), font);
        var icons = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
        icons.Items.AddRange(new object[] { 16, 32, 48 });
        icons.SelectedItem = settings.IconSize;
        icons.SelectedIndexChanged += delegate { settings.IconSize = (int)icons.SelectedItem; };
        Row(grid, L.T("iconSize"), icons);
        Action updateRowHeight = delegate {
            rowHeight.Minimum = Math.Max(settings.IconSize + 12, settings.FontSize + 16);
        };
        updateRowHeight();
        fontSize.ValueChanged += delegate { updateRowHeight(); };
        icons.SelectedIndexChanged += delegate { updateRowHeight(); };
        Number(grid, L.T("hoverExpand"), settings.HoverExpandDelayMs, 0, 3000, value => settings.HoverExpandDelayMs = value);
        Number(grid, L.T("hoverCollapse"), settings.HoverCollapseDelayMs, 100, 5000, value => settings.HoverCollapseDelayMs = value);
        Number(grid, L.T("refreshInterval"), settings.RefreshIntervalMs, 300, 5000, value => settings.RefreshIntervalMs = value);
        Number(grid, L.T("topInset"), settings.TopInset, 0, 500, value => settings.TopInset = value);
        Number(grid, L.T("childIndent"), settings.ChildIndent, 0, 24, value => settings.ChildIndent = value);
        Number(grid, L.T("closeWidth"), settings.CloseButtonWidth, 32, 64, value => settings.CloseButtonWidth = value);
        Toggle(grid, L.T("showStart"), settings.ShowStartButton, value => settings.ShowStartButton = value);
        Toggle(grid, L.T("showSearch"), settings.ShowSearchButton, value => settings.ShowSearchButton = value);
        Toggle(grid, L.T("centerList"), settings.CenterList, value => settings.CenterList = value);
        stack.Controls.Add(grid);
        stack.Controls.Add(Note(L.T("compactWidthNote")));

        var palette = Grid();
        PaletteRows(palette, () => settings.Colors, () => true);
        stack.Controls.Add(palette);
        return page;
    }

    TableLayoutPanel WithApplyFooter(FlowLayoutPanel stack, string label) {
        var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = SystemColors.Window };
        stack.Dock = DockStyle.Top;
        stack.AutoScroll = false;
        stack.AutoSize = true;
        stack.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        stack.SizeChanged += delegate { viewport.AutoScrollMinSize = new Size(0, stack.Height); };
        viewport.Controls.Add(stack);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8), WrapContents = false };
        var apply = new Button { Text = label, AutoSize = true };
        apply.Click += delegate { SaveAppearance(); };
        footer.Controls.Add(apply);
        footer.Controls.Add(new Label {Name="saveStatus", AutoSize=true, Margin=new Padding(4,8,8,2)});
        layout.Controls.Add(viewport, 0, 0);
        layout.Controls.Add(footer, 0, 1);
        return layout;
    }

    void AddLanguageChoice(TableLayoutPanel grid) {
        var language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
        language.Items.Add(new LanguagePack { Id = "system", Name = L.T("systemLanguage") });
        foreach (var pack in L.Available(dataDirectory)) language.Items.Add(pack);
        language.SelectedIndex = 0;
        for (int i = 1; i < language.Items.Count; i++) {
            if (String.Equals(((LanguagePack)language.Items[i]).Id, settings.Language, StringComparison.OrdinalIgnoreCase)) {
                language.SelectedIndex = i;
                break;
            }
        }
        language.SelectedIndexChanged += delegate { settings.Language = ((LanguagePack)language.SelectedItem).Id; };
        Row(grid, L.T("language"), language);
        var folder = new Button { Text = L.T("languageFolder"), AutoSize = true };
        folder.Click += delegate {
            try {
                string path = L.PrepareDirectory(dataDirectory);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            } catch (Exception ex) { Notify(ex.Message, MessageBoxIcon.Warning); }
        };
        Row(grid, "", folder);
        folder.AccessibleName = folder.Text;
    }

    static void Toggle(TableLayoutPanel grid, string label, bool value, Action<bool> change) {
        var input = new CheckBox { AutoSize = true, Checked = value };
        input.CheckedChanged += delegate { change(input.Checked); };
        Row(grid, label, input);
    }

    Action PaletteRows(TableLayoutPanel grid, Func<ShelfPalette> palette, Func<bool> canEdit) {
        Action refresh = delegate {};
        foreach (string name in new[] { "Background", "Header", "Text", "Active", "Hover",
            "Secondary", "SecondaryActive", "Accent", "Close", "CloseHover", "GroupLine", "GroupBadge", "GroupCue" })
            refresh += ColorRow(grid, L.T("color" + name), name, palette, canEdit);
        return refresh;
    }

    Action ColorRow(TableLayoutPanel grid, string label, string fieldName, Func<ShelfPalette> palette, Func<bool> canEdit) {
        FieldInfo field = typeof(ShelfPalette).GetField(fieldName);
        var controls = Prepare(new FlowLayoutPanel { AutoSize = true, AutoSizeMode=AutoSizeMode.GrowAndShrink, WrapContents=false, Margin = Padding.Empty });
        var button = new Button { Width = 42, Height = 30, UseVisualStyleBackColor = false,
            FlatStyle = FlatStyle.Flat, AccessibleName = label };
        var input = new TextBox { Width = 92, Anchor = AnchorStyles.Left, AccessibleName = label };
        controls.Controls.Add(button);
        controls.Controls.Add(input);

        bool refreshing = false;
        Action refresh = delegate {
            refreshing = true;
            Color color = ShelfPalette.Parse((string)field.GetValue(palette()), (string)field.GetValue(new ShelfPalette()));
            button.Enabled = canEdit();
            button.BackColor = color;
            input.ReadOnly = !button.Enabled;
            input.BackColor = SystemColors.Window;
            input.ForeColor = SystemColors.WindowText;
            input.Text = Hex(color);
            refreshing = false;
        };
        refresh();

        input.Name="hex"+fieldName;
        input.Disposed+=delegate {invalidColors.Remove(input);};
        input.TextChanged += delegate {
            if (refreshing || input.ReadOnly) return;
            string hex = input.Text.Trim();
            if (hex.StartsWith("#", StringComparison.Ordinal)) hex = hex.Substring(1);
            int rgb;
            if (hex.Length != 6 || !Int32.TryParse(hex, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out rgb)) {
                invalidColors.Add(input);
                input.BackColor=Color.MistyRose;
                input.ForeColor=Color.Maroon;
                return;
            }
            invalidColors.Remove(input);
            input.BackColor=SystemColors.Window;
            input.ForeColor=SystemColors.WindowText;
            Color color = Color.FromArgb(255, Color.FromArgb(rgb));
            field.SetValue(palette(), Hex(color));
            button.BackColor = color;
        };
        input.Leave += delegate { if(!invalidColors.Contains(input))refresh(); };
        button.Click += delegate {
            using (var picker = new ColorDialog { FullOpen = true, Color = button.BackColor }) {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                invalidColors.Remove(input);
                field.SetValue(palette(), Hex(picker.Color));
                refresh();
            }
        };
        Row(grid, label, controls);
        return refresh;
    }

    static string Hex(Color color) { return String.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B); }

    string ReadJson() { return File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : null; }

    void SaveAppearance() {
        try {
            if (!ColorsValid()) return;
            string previous = AppSettings.Load(dataDirectory, false).Language;
            CommitAppearance();
            if (!String.Equals(previous, settings.Language, StringComparison.OrdinalIgnoreCase)) {
                int selected = tabs.SelectedIndex;
                BuildTabs();
                tabs.SelectedIndex = selected;
            }
            var status = tabs.SelectedTab.Controls.Find("saveStatus",true).FirstOrDefault();
            if(status!=null)status.Text=L.T("appearanceSaved")+"  "+DateTime.Now.ToString("HH:mm:ss");
        } catch (Exception ex) {
            Notify(L.T("appearanceError") + ex.Message, MessageBoxIcon.Error);
        }
    }

    void CommitAppearance() {
        if (invalidColors.Count!=0) throw new InvalidOperationException(L.T("badColor"));
        string temporary = null;
        try {
            if (ReadJson() != originalJson) throw new InvalidOperationException(L.T("settingsConflict"));
            var serializer = new JavaScriptSerializer();
            var saved = originalJson == null ? new Dictionary<string, object>() : serializer.Deserialize<Dictionary<string, object>>(originalJson);
            if (saved == null) saved = new Dictionary<string, object>();
            settings.Normalize();
            var changes = serializer.Deserialize<Dictionary<string, object>>(serializer.Serialize(settings));
            object previousColors;
            if (saved.TryGetValue("Colors", out previousColors) && previousColors is Dictionary<string, object>) {
                var colors = (Dictionary<string, object>)previousColors;
                foreach (var pair in (Dictionary<string, object>)changes["Colors"]) colors[pair.Key] = pair.Value;
                changes["Colors"] = colors;
            }
            foreach (var pair in changes) saved[pair.Key] = pair.Value;
            string json = serializer.Serialize(saved);
            if (json != originalJson) {
                temporary = settingsPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(temporary, json, new UTF8Encoding(false));
                if (originalJson == null) File.Move(temporary, settingsPath);
                else File.Replace(temporary, settingsPath, null);
                originalJson = json;
            }
            L.Select(settings.Language, dataDirectory);
            reload();
        } finally {
            if (temporary != null && File.Exists(temporary)) try { File.Delete(temporary); } catch (IOException) { }
        }
    }

    TabPage CreateStartup() {
        var page = new TabPage(L.T("startup"));
        startup = new CheckBox { Text = L.T("startAtLogin"), AutoSize = true };
        highest = new CheckBox { Text = L.T("startElevated"), AutoSize = true };
        applyStartup = new Button { Text = L.T("applyStartup"), AutoSize = true };
        startupStatus = new Label { AutoSize = true, MaximumSize = new Size(465, 0) };
        var stack = Stack();
        stack.Controls.Add(Note(ShelfStartup.IsElevated() ? L.T("runningElevated") : L.T("runningStandard")));
        stack.Controls.Add(startup);
        stack.Controls.Add(highest);
        stack.Controls.Add(Note(L.T("startupPermissionNote")));
        stack.Controls.Add(applyStartup);
        stack.Controls.Add(startupStatus);
        startup.CheckedChanged += delegate { highest.Enabled = startup.Enabled && startup.Checked; };
        applyStartup.Click += async delegate { await ChangeStartup(); };
        startup.Enabled=highest.Enabled=applyStartup.Enabled=false;
        page.Controls.Add(stack);
        return page;
    }

    async Task RefreshStartup() {
        int generation=startupGeneration;
        readingStartup=true;
        startup.Enabled=highest.Enabled=applyStartup.Enabled=false;
        startupStatus.Text=L.T("startupReading");
        try {
            var current=await Task.Run(()=>ShelfStartup.Read());
            if(IsDisposed||Disposing||generation!=startupGeneration)return;
            startupState=current;
            startup.Enabled=applyStartup.Enabled=true;
            startup.Checked=current.Enabled;
            highest.Checked=current.Highest;
            highest.Enabled=startup.Checked;
            startupStatus.Text=L.T(current.Enabled?"startupEnabled":"startupDisabled");
        } catch(Exception ex) {
            if(IsDisposed||Disposing||generation!=startupGeneration)return;
            startupState=null;
            retryStartupAfter=DateTime.UtcNow.AddSeconds(30);
            startupStatus.Text=L.T("startupReadError")+ex.Message;
        } finally {
            if(generation==startupGeneration)readingStartup=false;
        }
    }

    async Task ChangeStartup() {
        if (startupState == null || updatingStartup || readingStartup) return;
        bool enabled = startup.Checked, admin = highest.Checked;
        if (enabled == startupState.Enabled && admin == startupState.Highest) return;
        bool elevate = !ShelfStartup.IsElevated() && (admin || startupState.Highest);
        updatingStartup = true;
        startup.Enabled = highest.Enabled = applyStartup.Enabled = tabs.TabPages[0].Enabled = false;
        startupStatus.Text = L.T("startupApplying");
        string message;
        try {
            string sid;
            using (var identity = WindowsIdentity.GetCurrent()) sid = identity.User.Value;
            string args = "--update-startup " + (enabled ? "1" : "0") + " " + (admin ? "1" : "0") + " " + sid;
            int code = await Task.Run(() => RunStartupHelper(args, elevate));
            if (code == 5 && !elevate && !ShelfStartup.IsElevated()) code = await Task.Run(() => RunStartupHelper(args, true));
            var current = await Task.Run(()=>ShelfStartup.Read());
            message = code == 0 && current.Enabled == enabled && current.Highest == admin
                ? L.T("startupSaved") : L.T("startupSaveError");
        } catch (Win32Exception ex) {
            message = ex.NativeErrorCode == 1223 ? L.T("uacCancelled") : ex.Message;
        } catch (Exception ex) {
            message = ex.Message;
        }
        if(IsDisposed||Disposing)return;
        try {await RefreshStartup();}
        finally {
            updatingStartup = false;
            if(!IsDisposed&&!Disposing)tabs.TabPages[0].Enabled = true;
        }
        if(!IsDisposed&&!Disposing)startupStatus.Text += "\n" + message;
    }

    static int RunStartupHelper(string args, bool elevate) {
        var start = new ProcessStartInfo(Application.ExecutablePath, args) { UseShellExecute = true };
        if (elevate) start.Verb = "runas";
        using (var child = Process.Start(start)) { child.WaitForExit(); return child.ExitCode; }
    }

    TabPage CreateAbout() {
        var page = new SettingsPage(L.T("about"));
        var stack = Stack();
        var version = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(typeof(ShelfSettingsForm).Assembly,
            typeof(AssemblyInformationalVersionAttribute));
        var product = Note("Window Shelf  " + version.InformationalVersion);
        product.Font = new Font(Font, FontStyle.Bold);
        stack.Controls.Add(product);
        stack.Controls.Add(Note(L.T("aboutCredit")));
        const string repository = "https://github.com/Zhy54/window-shelf";
        var link = new LinkLabel { Text = L.T("projectLink"), AutoSize = true };
        link.LinkClicked += delegate {
            try { Process.Start(new ProcessStartInfo(repository) { UseShellExecute = true }); }
            catch (Exception ex) { Notify(ex.Message, MessageBoxIcon.Warning); }
        };
        stack.Controls.Add(link);
        using (var reader = new StreamReader(typeof(ShelfSettingsForm).Assembly.GetManifestResourceStream("WindowShelf.LICENSE"))) {
            stack.Controls.Add(new TextBox { Text = reader.ReadToEnd().Replace("\r\n", "\n").Replace("\n", "\r\n"),
                Width = 420, Height = 255, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical });
        }
        page.Controls.Add(stack);
        return page;
    }

    void Notify(string message, MessageBoxIcon icon) { MessageBox.Show(this, message, Text, MessageBoxButtons.OK, icon); }

    internal static void VerifyRoundTrip(string parent) {
        string directory = Path.Combine(parent, "appearance-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "settings.json"), "{\"ExternalField\":7,\"Colors\":{\"ExternalColor\":\"#123456\"}}");
        bool reloaded = false;
        using (var form = new ShelfSettingsForm(directory, () => reloaded = true)) {
            var tabs = (TabControl)form.Controls[0];
            if (tabs.TabPages.Count != 5 || !form.settings.ShowStartButton || !form.settings.ShowSearchButton)
                throw new InvalidOperationException("Existing settings did not load the new controls and defaults.");
            form.settings.ExpandedWidth = 365;
            form.settings.ShowStartButton = false;
            form.settings.ShowSearchButton = false;
            form.settings.Colors.Header = "#454647";
            form.CommitAppearance();
            var saved = AppSettings.Load(directory, false);
            string raw = form.ReadJson();
            if (!reloaded || saved.ExpandedWidth != 365 || saved.ShowStartButton || saved.ShowSearchButton ||
                saved.Colors.Header != "#454647" || !raw.Contains("ExternalField") || !raw.Contains("ExternalColor"))
                throw new InvalidOperationException("Appearance did not round-trip.");

            Directory.CreateDirectory(L.DirectoryFor(directory));
            File.WriteAllText(Path.Combine(L.DirectoryFor(directory), "example.json"),
                "{\"Id\":\"demo\",\"Name\":\"Test Language\",\"Messages\":{\"settingsTitle\":\"Custom settings\",\"windowCount\":\"{99}\",\"trayText\":\"" + new string('a', 64) + "\"}}");
            File.WriteAllText(Path.Combine(L.DirectoryFor(directory), "invalid.json"), "{broken");
            form.BuildTabs();
            var layout = (TableLayoutPanel)tabs.TabPages[0].Controls[0];
            var viewport = (Panel)layout.GetControlFromPosition(0, 0);
            var stack = (FlowLayoutPanel)viewport.Controls[0];
            var firstGrid = (TableLayoutPanel)stack.Controls[0];
            var language = (ComboBox)firstGrid.GetControlFromPosition(1, 0);
            var custom = language.Items.Cast<LanguagePack>().Single(pack => pack.Id == "demo");
            language.SelectedItem = custom;
            form.CommitAppearance();
            form.BuildTabs();
            if (form.Text != "Custom settings" || tabs.TabPages[0].Text != "Appearance" || L.F("windowCount", 2) != "Windows  2" || L.TrayText().Length > 63 ||
                AppSettings.Load(directory, false).Language != "demo")
                throw new InvalidOperationException("Custom language or fallback did not round-trip.");
            form.Size = form.MinimumSize;
            form.Show();
            foreach (string id in new[] { "zh-CN", "en" }) {
                form.settings.Language = id;
                form.CommitAppearance();
                form.BuildTabs();
                Application.DoEvents();
                if (form.Text != (id == "en" ? "Window Shelf Settings" : "Window Shelf 设置"))
                    throw new InvalidOperationException("Built-in language did not refresh the Settings window.");
                layout = (TableLayoutPanel)tabs.TabPages[0].Controls[0];
                viewport = (Panel)layout.GetControlFromPosition(0, 0);
                stack = (FlowLayoutPanel)viewport.Controls[0];
                var palette = (TableLayoutPanel)stack.Controls[stack.Controls.Count - 1];
                Control lastLabel = palette.GetControlFromPosition(0, palette.RowCount - 1);
                viewport.AutoScrollPosition = new Point(0, viewport.DisplayRectangle.Height);
                Application.DoEvents();
                var labelBounds = new Rectangle(viewport.PointToClient(lastLabel.PointToScreen(Point.Empty)), lastLabel.Size);
                var footer = layout.GetControlFromPosition(0, 1);
                if (!viewport.ClientRectangle.Contains(labelBounds) || viewport.Bottom > footer.Top ||
                    lastLabel.Height < lastLabel.GetPreferredSize(Size.Empty).Height)
                    throw new InvalidOperationException(String.Format("The last appearance row is clipped in {0}: row {1}; viewport {2}; body {3}; footer {4}; preferred {5}; scroll {6}; scrolling range {7}.",
                        id, labelBounds, viewport.ClientRectangle, viewport.Bounds, footer.Bounds, lastLabel.GetPreferredSize(Size.Empty), viewport.AutoScrollPosition, viewport.DisplayRectangle));
            }
        }
    }
}
}
