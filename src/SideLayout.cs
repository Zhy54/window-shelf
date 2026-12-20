using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WindowShelf {
partial class ShelfForm {
    bool InlineGroup(string group) {
        if(!Model.Pref.Pinned)return false;
        if(settings.GroupMode!=GroupDisplay.Custom)return settings.AllMembers;
        return (Model.Pref.CustomDefaultOpen??false)!=Model.Pref.CustomExceptions.Contains(group);
    }
    bool Reading { get { return settings.Reading && !Model.Pref.Pinned && !hoverExpanded; } }
    bool Narrow { get { return Reading || ClientSize.Width <= IconRailWidth(); } }
    int RailX { get { return settings.RightSide ? Width-IconRailWidth() : 0; } }
    int TextLeft { get { return settings.RightSide ? 0 : IconRailWidth(); } }
    int TextRight { get { return settings.RightSide ? RailX : Width; } }
    int OpenRows;
    string pressedClose,readingGroup;
    bool nearScreenEdge,pressedAtEdge;
    Rectangle strip;
    bool resizingStrip;
    string ReadingTitle(ShelfRow r) {
        if(r.Header)return Model.GroupLabel(r.Group)+(settings.ShowGroupCount?"  ("+Model.Children(r.Group).Count+")":"");
        var w=r.Window;
        return String.IsNullOrEmpty(w.Alias)||w.Alias==w.Title?w.Title:w.Label+"  ·  "+w.Title;
    }
    bool InStrip(ShelfRow r) {
        return !r.Child && strip.Height>0 && r.Bounds.Bottom>strip.Top && r.Bounds.Top<strip.Bottom;
    }
    void ReadAt(int index) {
        if(!Reading || index<0 || index>=rows.Count || rows[index].Child || dragging || editor!=null || openMenus>0) {
            ClearStrip();
            return;
        }
        readingGroup=rows[index].Group;
        UpdateStrip();
    }
    void UpdateStrip() {
        if(resizingStrip || readingGroup==null)return;
        if(!Reading){ ClearStrip(); return; }
        var parents=rows.Where(r=>!r.Child).ToList();
        int at=parents.FindIndex(r=>r.Group==readingGroup);
        if(at<0){ ClearStrip();return; }
        int radius=settings.Neighbours/2;
        int top=Math.Max(headerHeight,parents[Math.Max(0,at-radius)].Bounds.Top);
        int bottom=Math.Min(Height,parents[Math.Min(parents.Count-1,at+radius)].Bounds.Bottom);
        if(bottom<=top || parents[at].Bounds.Bottom<=headerHeight || parents[at].Bounds.Top>=Height){ ClearStrip();return; }
        int available=Screen.FromControl(this).Bounds.Width-IconRailWidth();
        int width=parents.Where(r=>r.Bounds.Bottom>top&&r.Bounds.Top<bottom)
            .Max(r=>TextRenderer.MeasureText(ReadingTitle(r),r.Header?bold:regular,
                new Size(int.MaxValue,int.MaxValue),TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine).Width);
        width=Math.Max(1,Math.Min(available,width+S(24)+S(settings.CloseButtonWidth)));
        var next=new Rectangle(settings.RightSide?0:IconRailWidth(),top,width,bottom-top);
        if(strip==next && Width==IconRailWidth()+width)return;
        resizingStrip=true;
        try {
            strip=next;
            int full=IconRailWidth()+width;
            var mask=new Region(new Rectangle(settings.RightSide?width:0,0,IconRailWidth(),Height));
            mask.Union(strip);
            Bounds=new Rectangle(settings.RightSide?Right-full:Left,Top,full,Height);
            Region=mask;
            foreach(var row in parents)row.Bounds=new Rectangle(0,row.Bounds.Y,Width,rowHeight);
            Invalidate();
        } finally { resizingStrip=false; }
    }
    void ClearStrip() {
        if(resizingStrip)return;
        readingGroup=null;
        if(strip.IsEmpty)return;
        resizingStrip=true;
        try {
            strip=Rectangle.Empty;
            int w=IconRailWidth();
            Bounds=new Rectangle(settings.RightSide?Right-w:Left,Top,w,Height);
            Region=null;
            foreach(var r in rows.Where(r=>!r.Child))r.Bounds=new Rectangle(0,r.Bounds.Y,w,rowHeight);
            Invalidate();
        } finally { resizingStrip=false; }
    }
    bool KeepCompact(Point point) {
        if(!Narrow)return false;
        if(pressedClose!=null||down>=0||dragging)return true;
        if(!settings.EdgeClose)return false;
        int at=Hit(point);
        return at>=0&&CloseRect(rows[at]).Contains(point);
    }
    Rectangle RailClose(ShelfRow row) {
        if(!settings.EdgeClose||Model.Pref.Pinned||row.Child||row.Header)return Rectangle.Empty;
        int width=Math.Min(S(22),Math.Max(0,(IconRailWidth()-S(settings.IconSize))/2));
        if(width<S(10))return Rectangle.Empty;
        return new Rectangle(settings.RightSide?Width-width:0,row.Bounds.Top,width,rowHeight);
    }
    bool AtRailClose(ShelfRow row) {
        return !RailClose(row).IsEmpty && (!InStrip(row)||nearScreenEdge);
    }
    Rectangle CloseRect(ShelfRow row) {
        if(row.Header)return Rectangle.Empty;
        if(AtRailClose(row))return RailClose(row);
        if(Narrow&&!InStrip(row))return Rectangle.Empty;
        int width=S(settings.CloseButtonWidth);
        int gap=settings.EdgeClose||InStrip(row)?0:S(2);
        return new Rectangle(settings.RightSide?gap:Width-width-gap,row.Bounds.Top,width,rowHeight);
    }
    Rectangle ReadingLabel(ShelfRow row) {
        int space=row.Header?0:S(settings.CloseButtonWidth);
        return new Rectangle(strip.Left+S(10)+(settings.RightSide?space:0),row.Bounds.Top,
            Math.Max(0,strip.Width-S(18)-space),rowHeight);
    }
    void PaintClose(Graphics g,ShelfRow r,bool over) {
        if(!over||dragging||editor!=null)return;
        var rect=CloseRect(r);
        if(rect.IsEmpty)return;
        int size=Math.Min(S(7),rect.Width/3);
        int cx=rect.X+rect.Width/2,cy=rect.Y+rect.Height/2;
        if(!AtRailClose(r)&&(settings.EdgeClose||InStrip(r)))cx=settings.RightSide?size+S(5):Width-size-S(5);
        using(var pen=new Pen(C(palette.CloseHover,"#A53841"),Math.Max(1,S(2)))) {
            g.DrawLine(pen,cx-size,cy-size,cx+size,cy+size);
            g.DrawLine(pen,cx+size,cy-size,cx-size,cy+size);
        }
    }
    Rectangle IconRect(ShelfRow r) {
        int size=S(settings.IconSize);
        int x=RailX+(IconRailWidth()-size)/2;
        if(DetailRow(r))x=settings.RightSide?TextRight-S(settings.ChildIndent)-size:TextLeft+S(settings.ChildIndent);
        else if(r.Child)x+=(settings.RightSide?-1:1)*Math.Min(S(settings.ChildIndent),Math.Max(0,(IconRailWidth()-size)/2-S(3)));
        return new Rectangle(x,r.Bounds.Top+(rowHeight-size)/2,size,size);
    }
    int LabelX(ShelfRow r) {
        if(settings.RightSide)return r.Header||AtRailClose(r)?S(8):S(settings.CloseButtonWidth+5);
        return DetailRow(r)?IconRect(r).Right+S(5):IconRailWidth()+S(r.Header?17:8);
    }
    int LabelEnd(ShelfRow r) {
        if(settings.RightSide)return DetailRow(r)?IconRect(r).Left-S(5):TextRight-S(r.Header?17:6);
        return Width-S(r.Header||AtRailClose(r)?8:settings.CloseButtonWidth+5);
    }
    void GroupMark(Graphics g,ShelfRow row) {
        var color=C(palette.GroupLine,"#507BA4");
        if(row.Inline) {
            bool last=row.Child && Model.Children(row.Group).Last()==row.Window;
            int x=settings.RightSide?Width-S(10):S(10);
            int mid=row.Bounds.Top+rowHeight/2;
            using(var tint=new SolidBrush(Color.FromArgb(row.Header?58:25,color)))
                g.FillRectangle(tint,0,row.Bounds.Top,Width,rowHeight);
            using(var line=new Pen(color,Math.Max(2,S(3)))) {
                g.DrawLine(line,x,row.Header?mid:row.Bounds.Top,x,last?mid:row.Bounds.Bottom);
                g.DrawLine(line,x,mid,x+(settings.RightSide?-1:1)*S(9),mid);
            }
            if(last)using(var line=new Pen(color))g.DrawLine(line,0,row.Bounds.Bottom-1,Width,row.Bounds.Bottom-1);
        } else if(DetailRow(row)) {
            using(var tint=new SolidBrush(Color.FromArgb(32,color)))g.FillRectangle(tint,row.Bounds);
            using(var line=new Pen(color,Math.Max(2,S(3)))) {
                int x=settings.RightSide?TextRight-S(2):TextLeft+S(2);
                g.DrawLine(line,x,row.Bounds.Top,x,row.Bounds.Bottom);
            }
        }
    }
    string GroupTip(string group) {
        var label=Model.GroupLabel(group);
        if(!settings.ShowGroupCount)return label;
        var members=Model.Children(group);
        return label+L.F("groupCount",members.Count,members.Count(w=>w.Secondary));
    }
    void PaintGroupCue(Graphics g,ShelfRow row) {
        if(settings.GroupIndicator==0)return;
        var color=C(palette.GroupCue,"#008578");
        int gap=Math.Max(1,S(2));
        if((settings.GroupIndicator&1)!=0) {
            // Tint only the icon rail to retain the existing monitor and hover colors.
            using(var brush=new SolidBrush(Color.FromArgb(72,color)))
                g.FillRectangle(brush,RailX,row.Bounds.Top+gap,IconRailWidth(),rowHeight-2*gap);
        }
        if((settings.GroupIndicator&2)!=0) {
            int edge=Math.Max(2,S(4));
            using(var brush=new SolidBrush(color))
                g.FillRectangle(brush,settings.RightSide?Width-edge:0,row.Bounds.Top+gap,edge,rowHeight-2*gap);
        }
    }
    void Badge(Graphics g,ShelfRow row,int count) {
        var color=C(palette.GroupBadge,"#386799");
        int w=Math.Max(S(18),TextRenderer.MeasureText(count.ToString(),small).Width+S(2));
        var icon=IconRect(row);
        int x=settings.RightSide?Math.Max(RailX,icon.Left-w+S(2)):Math.Min(RailX+IconRailWidth()-w,icon.Right-S(2));
        var box=new Rectangle(x,row.Bounds.Top+S(2),w,S(18));
        using(var brush=new SolidBrush(color))g.FillEllipse(brush,box);
        TextRenderer.DrawText(g,count.ToString(),small,box,color.GetBrightness()>.58?Color.Black:Color.White,
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
    }
}
}
