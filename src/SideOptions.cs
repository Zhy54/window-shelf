using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WindowShelf {
internal sealed partial class ShelfSettingsForm {
    readonly HashSet<TextBox> invalidColors = new HashSet<TextBox>();
    bool ColorsValid() {
        if (invalidColors.Count==0) return true;
        var input=invalidColors.First();
        tabs.SelectedTab=tabs.TabPages.Cast<TabPage>().First(p=>p.Contains(input));
        input.Focus();
        var status=tabs.SelectedTab.Controls.Find("saveStatus",true).Single();
        status.Text=L.T("badColor");
        return false;
    }
    static void Choice(TableLayoutPanel grid,string label,string[] items,int index,Action<int> change) {
        var list=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=165};
        list.Items.AddRange(items);
        list.SelectedIndex=index;
        list.SelectedIndexChanged+=delegate{change(list.SelectedIndex);};
        Row(grid,label,list);
    }
    ComboBox groupModeOption;
    internal void SyncGroupMode(GroupDisplay mode,string previous,string current) {
        if(originalJson!=previous)return;
        originalJson=current;
        settings.GroupMode=mode;
        groupModeOption.SelectedIndex=(int)mode;
    }
    TabPage CreateSideOptions() {
        var page=new SettingsPage(L.T("sideTab"));
        var stack=Stack();
        page.Controls.Add(WithApplyFooter(stack,L.T("applySide")));
        var grid=Grid();
        Toggle(grid,L.T("reading"),settings.Reading,v=>settings.Reading=v);
        Choice(grid,L.T("neighbours"),new[]{"0","2","4","6"},settings.Neighbours/2,v=>settings.Neighbours=v*2);
        Choice(grid,L.T("groupDisplay"),new[]{L.T("collapseAll"),L.T("expandAll"),L.T("customGroups")},
            (int)settings.GroupMode,v=>settings.GroupMode=(GroupDisplay)v);
        groupModeOption=(ComboBox)grid.GetControlFromPosition(1,2);
        Toggle(grid,L.T("edgeClose"),settings.EdgeClose,v=>settings.EdgeClose=v);
        Toggle(grid,L.T("showGroupCount"),settings.ShowGroupCount,v=>settings.ShowGroupCount=v);
        Choice(grid,L.T("groupIndicator"),new[]{L.T("indicatorNone"),L.T("indicatorTint"),
            L.T("indicatorEdge"),L.T("indicatorBoth")},settings.GroupIndicator,v=>settings.GroupIndicator=v);
        stack.Controls.Add(grid);
        stack.Controls.Add(Note(L.T("sideHelp")));
        grid=Grid();
        Toggle(grid,L.T("rightSide"),settings.RightSide,v=>settings.RightSide=v);
        Number(grid,L.T("railWidth"),settings.RailWidth,72,140,v=>settings.RailWidth=v);
        Toggle(grid,L.T("reserveSpace"),settings.ReserveSpace,v=>settings.ReserveSpace=v);
        Choice(grid,L.T("trayContent"),new[]{L.T("traySolid"),L.T("trayMonth"),L.T("trayTasks")},
            settings.TrayContent,v=>settings.TrayContent=v);
        stack.Controls.Add(grid);
        stack.Controls.Add(Note(L.T("spaceHelp")));
        grid=Grid();
        foreach(var screen in Screen.AllScreens.OrderByDescending(s=>s.Primary)) {
            string key=screen.DeviceName;
            var modes=new[]{"off","all","local"};
            Choice(grid,ShelfForm.ScreenLabel(screen),new[]{L.T("displayOff"),L.T("displayAll"),L.T("displayLocal")},
                Array.IndexOf(modes,ShelfForm.Scope(settings,key,screen.Primary)),v=>settings.Displays[key]=modes[v]);
        }
        stack.Controls.Add(grid);
        stack.Controls.Add(Note(L.T("screenHelp")));
        foreach(var table in stack.Controls.OfType<TableLayoutPanel>()) {
            table.AutoSizeMode=AutoSizeMode.GrowAndShrink;
            table.Padding=new Padding(0,0,0,3);
            for(int row=0;row<table.RowCount;row++)
                table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            foreach(Control control in table.Controls) {
                control.Anchor=AnchorStyles.Left;
                var label=control as Label;
                if(label!=null) {
                    label.MaximumSize=new Size(288,0);
                    label.Margin=new Padding(0,3,12,3);
                } else control.Margin=new Padding(3,2,3,2);
            }
            // The native drop-down gets its final height only after it inherits the page font.
            foreach(var combo in table.Controls.OfType<ComboBox>()) {
                var style=table.RowStyles[table.GetRow(combo)];
                var caption=(Label)table.GetControlFromPosition(0,table.GetRow(combo));
                EventHandler fit=delegate {
                    int height=Math.Max(Math.Max(combo.Height,combo.PreferredHeight)+combo.Margin.Vertical,
                        caption.PreferredHeight+caption.Margin.Vertical);
                    if(style.SizeType==SizeType.Absolute&&style.Height==height)return;
                    style.SizeType=SizeType.Absolute;
                    style.Height=height;
                };
                combo.HandleCreated+=fit;
                combo.SizeChanged+=fit;
                caption.SizeChanged+=fit;
                fit(combo,EventArgs.Empty);
            }
        }
        foreach(var note in stack.Controls.OfType<Label>()) {
            note.Margin=new Padding(0,3,0,7);
            note.MaximumSize=new Size(470,0);
        }
        return page;
    }
}
}
