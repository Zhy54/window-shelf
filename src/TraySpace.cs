using System;
using System.Drawing;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace WindowShelf {
static class LocalFile {
    public static void Save(string file,string expected,string value) {
        var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllText(temp,value,new UTF8Encoding(false));
            if((File.Exists(file)?File.ReadAllText(file):null)!=expected)throw new IOException(L.T("settingsConflict"));
            if(expected==null)File.Move(temp,file);
            else File.Replace(temp,file,null);
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
}
sealed class LocalTask {
    public string Text;
    public bool Done;
}
sealed class TaskBook {
    readonly string path;
    string original;
    public List<LocalTask> Items=new List<LocalTask>();
    public bool Failed;
    public event Action Changed;
    public TaskBook(string folder) {
        path=Path.Combine(folder,"local-tasks.json");
        if(!File.Exists(path))return;
        try {
            original=File.ReadAllText(path);
            var loaded=new JavaScriptSerializer().Deserialize<List<LocalTask>>(original);
            if(loaded==null||loaded.Any(x=>x==null||String.IsNullOrWhiteSpace(x.Text)))throw new InvalidDataException();
            Items=loaded;
        } catch {Failed=true;}
    }
    public void Put(int index,string text,bool done) {
        if(Failed)throw new InvalidDataException(L.T("localError"));
        var updated=new List<LocalTask>(Items);
        if(text==null)updated.RemoveAt(index);
        else {
            if(String.IsNullOrWhiteSpace(text))return;
            var task=new LocalTask{Text=text.Trim(),Done=done};
            if(index<0)updated.Add(task);
            else updated[index]=task;
        }
        string json=new JavaScriptSerializer().Serialize(updated);
        LocalFile.Save(path,original,json);
        original=json;Items=updated;
        if(Changed!=null)Changed();
    }
}
partial class ShelfForm {
    Rectangle reservedSlot;
    TraySpace space;
    TaskBook tasks;
    readonly TrayLayoutGuide trayGuide=new TrayLayoutGuide();
    TrayLayout trayLayout;
    void HideSpace(){if(space!=null)space.Hide();}
    // Keep this HWND and its search editor still. Only the rail's cutout
    // changes when a notification icon appears or disappears.
    void PlaceBody(int width) {
        int top=taskRect.Top+S(settings.TopInset);
        int bottom=trayRect.Top-(cover?S(3):0);
        var rect=new Rectangle(RightEdge?anchor-width:anchor,top,width,taskRect.Bottom-top);
        var next=trayGuide.Arrange(rect,taskRect,cover&&Reserves&&Pinned?reservedSlot:Rectangle.Empty,
            RightEdge,bottom,settings.TrayContent,scale,headerHeight+rowHeight);
        if(!next.Docked)rect.Height=bottom-top;
        bool changed=Bounds!=rect||!trayLayout.SameContent(next);
        trayLayout=next;
        if(Bounds!=rect)Bounds=rect;
        if(changed){BuildRows();PlaceEditor();Invalidate();}
        ApplyShelfClip();
        UpdateSpace();
    }
    void UpdateSpace(){
        var area=trayLayout.Widget;
        if(area.IsEmpty){HideSpace();return;}
        if(space==null||space.IsDisposed) {
            space=new TraySpace();
            Controls.Add(space);
        }
        if(settings.TrayContent==2&&Host.tasks==null)Host.tasks=new TaskBook(Path.GetDirectoryName(statePath));
        space.Configure(area,settings.TrayContent,scale,palette,Host.tasks);
        if(!space.Visible)space.Show();
    }
}
// A child shares the shelf's OneDrive, Windows Search and tray exclusions.
sealed class TraySpace : Control {
    int mode,scroll;
    DateTime today=DateTime.Today;
    internal DateTime month=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
    float scale=1;
    ShelfPalette palette;
    TaskBook book;
    Font normal,strong;
    readonly ToolTip help=new ToolTip();
    public TraySpace() {
        SetStyle(ControlStyles.Selectable,false);
        TabStop=false;DoubleBuffered=true;ResizeRedraw=true;
        MouseWheel+=delegate(object sender,MouseEventArgs e){
            if(Tasks)ScrollBy(-Math.Sign(e.Delta));
            if(Calendar)Jump(-Math.Sign(e.Delta));
            var handled=e as HandledMouseEventArgs;
            if(handled!=null)handled.Handled=true;
        };
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        base.WndProc(ref m);
    }
    int S(int n){return (int)Math.Round(n*scale);}
    int Line {get{return S(32);}}
    bool Calendar {get{return mode==1&&Width>=S(147)&&Height>=S(183);}}
    bool Tasks {get{return mode==2&&Width>=S(108)&&Height>=Line*2&&book!=null;}}
    bool Paging {get{return Tasks&&book.Items.Count>(Height-Line)/Line;}}
    int Page {get{return Math.Max(1,(Height-Line-(Paging?S(24):0))/Line);}}
    Color Ink {get{return ShelfPalette.Parse(palette.Text,"#303844");}}
    Color Accent {get{return ShelfPalette.Parse(palette.Accent,"#56759A");}}
    void RefreshTasks(){if(!IsDisposed){ScrollBy(0);Invalidate();}}
    internal void Configure(Rectangle bounds,int content,float dpi,ShelfPalette colors,TaskBook tasks) {
        bool resize=Bounds!=bounds;
        if(resize)Bounds=bounds;
        if(!resize&&palette==colors&&scale==dpi&&mode==content&&tasks==book&&today==DateTime.Today)return;
        if(book!=tasks) {
            if(book!=null)book.Changed-=RefreshTasks;
            book=tasks;
            if(book!=null)book.Changed+=RefreshTasks;
        }
        if(today!=DateTime.Today && month.Year==today.Year&&month.Month==today.Month)
            month=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
        today=DateTime.Today;
        if(normal==null||scale!=dpi) {
            if(normal!=null){normal.Dispose();strong.Dispose();}
            normal=new Font("Microsoft YaHei UI",14*dpi,FontStyle.Regular,GraphicsUnit.Pixel);
            strong=new Font("Microsoft YaHei UI",14*dpi,FontStyle.Bold,GraphicsUnit.Pixel);
        }
        scale=dpi;mode=content;palette=colors;
        BackColor=ShelfPalette.Parse(colors.Background,"#F3F4F6");
        help.SetToolTip(this,null);
        if(Tasks)ScrollBy(0);
        Invalidate();
    }
    void LabelAt(Graphics g,string text,Rectangle box,bool bold,Color ink,bool left=false) {
        TextRenderer.DrawText(g,text,bold?strong:normal,box,ink,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|
            TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|
            (left?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter));
    }
    void Rule(Graphics g,int y) {using(var p=new Pen(Color.FromArgb(75,Accent)))g.DrawLine(p,S(7),y,Width-S(7),y);}
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        if(palette==null)return;
        if(Calendar)DrawCalendar(e.Graphics);
        if(Tasks)DrawTasks(e.Graphics);
    }
    void DrawCalendar(Graphics g) {
        int side=S(24);
        LabelAt(g,"‹",new Rectangle(0,0,side,Line),true,Accent);
        LabelAt(g,"›",new Rectangle(Width-side,0,side,Line),true,Accent);
        LabelAt(g,month.ToString(L.T("localMonth"),CultureInfo.InvariantCulture),new Rectangle(side,0,Width-2*side,Line),true,Ink);
        var days=L.T("localWeek").Split(' ');
        int offset=((int)month.DayOfWeek+6)%7;
        int count=DateTime.DaysInMonth(month.Year,month.Month);
        int weeks=(offset+count+6)/7;
        int grid=Height-Line-S(6),cell=grid/(weeks+1);
        for(int col=0;col<7;col++) {
            int x=col*Width/7,w=(col+1)*Width/7-x;
            LabelAt(g,days.Length==7?days[col]:"MTWTFSS"[col].ToString(),new Rectangle(x,Line,w,cell),true,Accent);
            for(int row=0;row<weeks;row++) {
                int number=row*7+col-offset+1;
                if(number<1||number>count)continue;
                int y=Line+grid*(row+1)/(weeks+1);
                var box=new Rectangle(x,y,w,Line+grid*(row+2)/(weeks+1)-y);
                bool current=month.AddDays(number-1)==today;
                if(current)using(var brush=new SolidBrush(Accent)){
                    int d=Math.Min(w,box.Height)-S(1);
                    g.FillEllipse(brush,box.X+(w-d)/2,box.Y+(box.Height-d)/2,d,d);
                }
                LabelAt(g,number.ToString(),box,current,current?(Accent.GetBrightness()>.6?Color.Black:Color.White):Ink);
            }
        }
    }
    void Jump(int delta){
        if(delta==0)month=new DateTime(today.Year,today.Month,1);
        else if((delta>0&&month.Year<9999)||(delta<0&&month.Year>1))month=month.AddMonths(delta);
        Invalidate();
    }
    void ScrollBy(int delta) {
        if(!Tasks)return;
        scroll=Math.Max(0,Math.Min(scroll+delta,book.Items.Count-Page));
        Invalidate();
    }
    void DrawTasks(Graphics g) {
        if(book.Failed){LabelAt(g,L.T("localError"),ClientRectangle,false,Ink);return;}
        LabelAt(g,L.T("trayTasks"),new Rectangle(S(9),0,Width-Line-S(9),Line),true,Ink,true);
        LabelAt(g,"＋",new Rectangle(Width-Line,0,Line,Line),true,Accent);
        if(book.Items.Count==0)LabelAt(g,L.T("localAdd"),new Rectangle(0,Line,Width,Line),false,Accent);
        for(int i=0;i<Page&&i+scroll<book.Items.Count;i++) {
            var task=book.Items[i+scroll];
            int y=Line*(i+1);
            var box=new Rectangle(S(8),y+(Line-S(14))/2,S(14),S(14));
            using(var pen=new Pen(Accent,Math.Max(1,S(1))))g.DrawRectangle(pen,box);
            if(task.Done)LabelAt(g,"✓",new Rectangle(0,y,S(30),Line),true,Accent);
            LabelAt(g,task.Text,new Rectangle(S(30),y,Width-S(36),Line),false,task.Done?Accent:Ink,true);
        }
        if(Paging) {
            int y=Height-S(24);
            Rule(g,y);
            LabelAt(g,"‹",new Rectangle(0,y,Line,S(24)),true,Accent);
            LabelAt(g,"›",new Rectangle(Width-Line,y,Line,S(24)),true,Accent);
            LabelAt(g,(scroll+1)+"–"+Math.Min(scroll+Page,book.Items.Count)+" / "+book.Items.Count,new Rectangle(Line,y,Width-2*Line,S(24)),false,Ink);
        }
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e);
        int index=e.Y/Line-1;
        string text=Tasks&&index>=0&&index<Page&&index+scroll<book.Items.Count?book.Items[index+scroll].Text:
            Calendar&&e.Y<Line&&e.X>=S(24)&&e.X<Width-S(24)?L.T("localToday"):"";
        if(help.GetToolTip(this)!=text)help.SetToolTip(this,text);
    }
    protected override void OnMouseClick(MouseEventArgs e){
        base.OnMouseClick(e);
        if(e.Button!=MouseButtons.Left)return;
        if(Calendar&&e.Y<Line)Jump(e.X<S(24)?-1:e.X>=Width-S(24)?1:0);
        if(!Tasks||book.Failed)return;
        try {
            if(Paging&&e.Y>=Height-S(24)){ScrollBy(e.X<Width/2?-Page:Page);return;}
            if(e.Y<Line||book.Items.Count==0){Edit(-1);return;}
            int i=e.Y/Line-1;
            if(i>=Page||i+scroll>=book.Items.Count)return;
            i+=scroll;
            var task=book.Items[i];
            if(e.X<S(30))book.Put(i,task.Text,!task.Done);
            else Edit(i);
        } catch(Exception ex){MessageBox.Show(this,L.T("localError")+"\n"+ex.Message,"Window Shelf");}
    }
    void Edit(int i) {
        var item=i<0?null:book.Items[i];
        using(var dialog=new Form{Text=L.T(i<0?"localAdd":"localEdit"),ClientSize=new Size(375,100),StartPosition=FormStartPosition.CenterScreen,
            FormBorderStyle=FormBorderStyle.FixedDialog,ShowInTaskbar=false,TopMost=true,MaximizeBox=false,MinimizeBox=false,Font=normal}) {
            var text=new TextBox{Text=item==null?"":item.Text,Left=12,Top=12,Width=350,MaxLength=1000};
            var save=new Button{Text=L.T("localSave"),Bounds=new Rectangle(191,56,80,30),DialogResult=DialogResult.OK};
            var cancel=new Button{Text=L.T("localCancel"),Bounds=new Rectangle(282,56,80,30),DialogResult=DialogResult.Cancel};
            var remove=new Button{Text=L.T("localDelete"),Bounds=new Rectangle(12,56,80,30),Visible=item!=null};
            remove.Click+=delegate{
                if(MessageBox.Show(dialog,L.T("localConfirm"),dialog.Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
                    dialog.DialogResult=DialogResult.Yes;
            };
            text.TextChanged+=delegate{save.Enabled=!String.IsNullOrWhiteSpace(text.Text);};
            save.Enabled=item!=null;
            dialog.Controls.AddRange(new Control[]{text,save,cancel,remove});
            dialog.AcceptButton=save;dialog.CancelButton=cancel;
            var result=dialog.ShowDialog(this);
            if(result==DialogResult.Yes)book.Put(i,null,false);
            if(result==DialogResult.OK) {
                book.Put(i,text.Text,item!=null&&item.Done);
                if(i<0)ScrollBy(book.Items.Count);
            }
        }
    }
    internal void TestClick(int x,int y){OnMouseClick(new MouseEventArgs(MouseButtons.Left,1,x,y,0));}
    protected override void Dispose(bool disposing) {
        if(disposing) {
            if(book!=null)book.Changed-=RefreshTasks;
            help.Dispose();
            if(normal!=null){normal.Dispose();strong.Dispose();}
        }
        base.Dispose(disposing);
    }
}
}
