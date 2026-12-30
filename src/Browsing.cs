using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WindowShelf {
// A continuous list has a single content coordinate space; preview children stay in their own column.
sealed class ListViewport {
    public int Offset,Limit,Height;
    int remainder;
    public void Reset(){Offset=0;remainder=0;}
    public void Measure(int content,int available) {
        Height=Math.Max(0,available);
        Limit=Math.Max(0,content-Height);
        Offset=Clamp(Offset);
    }
    internal int Clamp(int next){return Math.Max(0,Math.Min(Limit,next));}
    internal int Wheel(int delta,decimal pages) {
        decimal distance=-(decimal)delta*Height*pages/120m;
        return Clamp(Offset+(int)Math.Round(distance,MidpointRounding.AwayFromZero));
    }
    internal int PageDelta(int wheel) {
        remainder-=wheel;
        int pages=remainder/120;
        remainder%=120;
        return pages;
    }
    internal Rectangle Thumb(Rectangle track,int minimum) {
        if(Limit==0||Height==0||track.Width<=0||track.Height<=0)return Rectangle.Empty;
        int length=Math.Min(track.Height,Math.Max(minimum,(int)((long)track.Height*Height/(Height+Limit))));
        int y=track.Top+(int)Math.Round((double)(track.Height-length)*Offset/Limit);
        return new Rectangle(track.Left,y,track.Width,length);
    }
    internal int Drag(int y,Rectangle track,int thumbHeight,int grip) {
        int travel=track.Height-thumbHeight;
        return travel<=0?Offset:Clamp((int)Math.Round((double)(y-grip-track.Top)*Limit/travel));
    }
    internal static List<ShelfRow> Arrange(List<ShelfRow> source,int capacity,bool continuous,ref int page,out int pageCount) {
        if(continuous){page=0;pageCount=1;return source;}
        var pages=TaskViews.Pages(source,capacity);
        pageCount=pages.Count;
        page=Math.Max(0,Math.Min(page,pageCount-1));
        return pages[page];
    }
}
partial class ShelfForm {
    readonly ListViewport viewport=new ListViewport();
    bool thumbDrag;
    int grip;
    void ResetList(){page=0;viewport.Reset();}
    Rectangle Track {
        get {
            if(!settings.ContinuousScroll||viewport.Limit==0)return Rectangle.Empty;
            int width=Math.Max(5,S(8));
            return new Rectangle(RightEdge?RailX:RailX+IconRailWidth()-width,headerHeight,width,ListBottom-headerHeight);
        }
    }
    void DrawScroll(Graphics g) {
        var thumb=viewport.Thumb(Track,S(24));
        if(thumb.IsEmpty)return;
        using(var ink=new SolidBrush(Color.FromArgb(thumbDrag?240:155,C(palette.Accent,"#56759A"))))
            g.FillRectangle(ink,Rectangle.Inflate(thumb,-Math.Max(1,S(2)),0));
    }
    void ScrollTo(int next) {
        if(editor!=null)FinishRename(true);
        next=viewport.Clamp(next);
        if(next==viewport.Offset)return;
        viewport.Offset=next;ClearGroupHover();ClearStrip();BuildRows();Invalidate();
    }
    bool GrabTrack(MouseEventArgs e) {
        var track=Track;
        if(e.Button!=MouseButtons.Left||!track.Contains(e.Location))return false;
        var thumb=viewport.Thumb(track,S(24));
        grip=thumb.Contains(e.Location)?e.Y-thumb.Top:thumb.Height/2;
        thumbDrag=true;Capture=true;down=-1;pressedClose=null;pressedWindowId=null;
        ScrollTo(viewport.Drag(e.Y,track,thumb.Height,grip));Invalidate();return true;
    }
    protected override void OnMouseCaptureChanged(EventArgs e) {
        if(!Capture)thumbDrag=false;
        base.OnMouseCaptureChanged(e);
    }
    void WheelAt(Point point,int delta) {
        if(delta==0||thumbDrag)return;
        int hit=Hit(point);
        if(hit>=0&&DetailRow(rows[hit])) {
            ScrollAt(point,(int)Math.Round(-(double)delta*rowHeight*3/120));
        } else if(settings.ContinuousScroll) {
            ScrollTo(viewport.Wheel(delta,settings.WheelPages));
        } else SetPage(page+viewport.PageDelta(delta));
    }
    void CompactMenu(string group,Point click) {
        var menu=MakeMenu();
        foreach(var member in Model.Children(group)) {
            var item=member;
            menu.Items.Add(Caption(item.Label),null,delegate{ActivateWindow(item);});
        }
        ShowShelfMenu(menu,click);
    }
    static class MenuFonts {
        internal static readonly Font Regular=new Font("Microsoft YaHei UI",12,FontStyle.Regular,GraphicsUnit.Point);
    }
    static void ApplyMenuStyle(ToolStrip strip) {
        var popupFont=MenuFonts.Regular;
        strip.Font=popupFont;
        foreach(ToolStripItem entry in strip.Items) {
            if(entry is ToolStripSeparator)continue;
            entry.Font=popupFont;
            entry.Padding=new Padding(3,3,4,3);
            var nested=entry as ToolStripDropDownItem;
            if(nested!=null&&nested.HasDropDownItems)ApplyMenuStyle(nested.DropDown);
        }
    }
    // Preserve the Beta 2 row-menu adjustment for every root menu. Native submenus stay
    // attached to their parent item, never to the original pointer.
    static void PositionPopup(ContextMenuStrip menu,Point click,Rectangle screen) {
        if(menu.IsDisposed||!menu.IsHandleCreated||!menu.Visible)return;
        Native.RECT rect;
        if(!Native.GetWindowRect(menu.Handle,out rect))return;
        TaskViews.AdjustPopup(click,screen,rect.Rect,
            at=>Native.SetWindowPos(menu.Handle,IntPtr.Zero,at.X,at.Y,0,0,0x15));
    }
    void PreparePopup(ContextMenuStrip menu,Point click) {
        ApplyMenuStyle(menu);
        var screen=Screen.FromPoint(click).Bounds;
        menu.Opened+=delegate{
            PositionPopup(menu,click,screen);
            if(!menu.IsDisposed&&menu.IsHandleCreated)
                menu.BeginInvoke(new Action(()=>PositionPopup(menu,click,screen)));
        };
        menu.Closed+=delegate{
            if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(()=>menu.Dispose()));
        };
    }
}
}
