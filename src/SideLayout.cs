using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WindowShelf {
partial class ShelfForm {
    bool InlineGroup(string group) {
        if(!Pinned)return false;
        if(settings.GroupMode!=GroupDisplay.Custom)return settings.AllMembers;
        return (Model.Pref.CustomDefaultOpen??false)!=Model.Pref.CustomExceptions.Contains(group);
    }
    bool Reading { get { return Reads && !Pinned && !hoverExpanded; } }
    bool Narrow { get { return Reading || ClientSize.Width <= IconRailWidth(); } }
    int RailX { get { return RightEdge ? Width-IconRailWidth() : 0; } }
    int TextLeft { get { return RightEdge ? 0 : IconRailWidth(); } }
    int TextRight { get { return RightEdge ? RailX : Width; } }
    int OpenRows;
    ShelfRow pressedClose;
    string readingGroup;
    Rectangle pressedCloseBounds;
    Rectangle strip;
    bool resizingStrip;
    string ReadingTitle(ShelfRow r) {
        if(r.Header)return Model.GroupLabel(r.Group)+(settings.ShowGroupCount?"  ("+r.Members.Count+")":"");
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
        int bottom=Math.Min(ListBottom,parents[Math.Min(parents.Count-1,at+radius)].Bounds.Bottom);
        if(bottom<=top || parents[at].Bounds.Bottom<=headerHeight || parents[at].Bounds.Top>=ListBottom){ ClearStrip();return; }
        int full=ExpandedPixels;
        var next=ReadingGeometry.Strip(RightEdge,IconRailWidth(),full,top,bottom);
        if(next.IsEmpty){ClearStrip();return;}
        if(strip==next && Width==full)return;
        resizingStrip=true;
        try {
            strip=next;
            Bounds=new Rectangle(RightEdge?Right-full:Left,Top,full,Height);
            ApplyShelfClip();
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
            Bounds=new Rectangle(RightEdge?Right-w:Left,Top,w,Height);
            ApplyShelfClip();
            foreach(var r in rows.Where(r=>!r.Child))r.Bounds=new Rectangle(0,r.Bounds.Y,w,rowHeight);
            Invalidate();
        } finally { resizingStrip=false; }
    }
    bool KeepCompact(Point point) {
        if(!Narrow)return false;
        if(point.Y>=ListBottom)return true;
        if(pressedClose!=null||down>=0||dragging)return true;
        if(!settings.EdgeClose)return false;
        int at=Hit(point);
        return at>=0&&CloseRect(rows[at]).Contains(point);
    }
    Rectangle RailClose(ShelfRow row) {
        if(!settings.EdgeClose||Pinned||row.Child)return Rectangle.Empty;
        int width=Math.Min(S(22),Math.Max(0,(IconRailWidth()-S(settings.IconSize))/2));
        if(width<S(10))return Rectangle.Empty;
        return new Rectangle(RightEdge?Width-width:0,row.Bounds.Top,width,rowHeight);
    }
    bool AtRailClose(ShelfRow row) {
        return !CustomNarrow&&!RailClose(row).IsEmpty;
    }
    bool CustomNarrow {get{return Reading||CompactOnly&&Narrow;}}
    ReadingGeometry NarrowRow(ShelfRow row) {
        return ReadingGeometry.Arrange(Width,IconRailWidth(),RightEdge,Reading&&InStrip(row),
            Reading?settings.ReadingClosePosition:settings.CompactClosePosition,row.Bounds.Top,
            rowHeight,S(settings.IconSize),S(settings.CloseButtonWidth),Track.Width,scale);
    }
    Rectangle CloseRect(ShelfRow row) {
        if(CustomNarrow)return NarrowRow(row).Close;
        if(AtRailClose(row))return RailClose(row);
        if(Narrow&&!InStrip(row))return Rectangle.Empty;
        int width=S(settings.CloseButtonWidth);
        int gap=settings.EdgeClose||InStrip(row)?0:S(2);
        return new Rectangle(RightEdge?gap:Width-width-gap,row.Bounds.Top,width,rowHeight);
    }
    Rectangle ReadingLabel(ShelfRow row) {
        return NarrowRow(row).Title;
    }
    void PaintClose(Graphics g,ShelfRow r,bool over) {
        if(!over||dragging||editor!=null)return;
        var rect=CloseRect(r);
        if(rect.IsEmpty)return;
        if(CustomNarrow){ReadingGeometry.Cross(g,rect,C(palette.CloseHover,"#A53841"),scale);return;}
        int size=Math.Min(S(7),rect.Width/3);
        int cx=rect.X+rect.Width/2,cy=rect.Y+rect.Height/2;
        if(!AtRailClose(r)&&(settings.EdgeClose||InStrip(r)))cx=RightEdge?size+S(5):Width-size-S(5);
        using(var pen=new Pen(C(palette.CloseHover,"#A53841"),Math.Max(1,S(2)))) {
            g.DrawLine(pen,cx-size,cy-size,cx+size,cy+size);
            g.DrawLine(pen,cx+size,cy-size,cx-size,cy+size);
        }
    }
    Rectangle IconRect(ShelfRow r) {
        if(CustomNarrow&&!r.Child)return NarrowRow(r).Icon;
        int size=S(settings.IconSize);
        int x=RailX+(IconRailWidth()-size)/2;
        if(DetailRow(r))x=RightEdge?TextRight-S(settings.ChildIndent)-size:TextLeft+S(settings.ChildIndent);
        else if(r.Child)x+=(RightEdge?-1:1)*Math.Min(S(settings.ChildIndent),Math.Max(0,(IconRailWidth()-size)/2-S(3)));
        return new Rectangle(x,r.Bounds.Top+(rowHeight-size)/2,size,size);
    }
    int LabelX(ShelfRow r) {
        if(RightEdge)return AtRailClose(r)?S(8):S(settings.CloseButtonWidth+5);
        return DetailRow(r)?IconRect(r).Right+S(5):IconRailWidth()+S(r.Header?17:8);
    }
    int LabelEnd(ShelfRow r) {
        if(RightEdge)return DetailRow(r)?IconRect(r).Left-S(5):TextRight-S(r.Header?17:6);
        return Width-S(AtRailClose(r)?8:settings.CloseButtonWidth+5);
    }
    void GroupMark(Graphics g,ShelfRow row) {
        if(!row.Inline&&!row.Child)return;
        var color=C(palette.GroupLine,"#507BA4");
        if(row.Inline) {
            bool last=row.Child && row.Members[row.Members.Count-1]==row.Window;
            int x=RightEdge?Width-S(10):S(10);
            int mid=row.Bounds.Top+rowHeight/2;
            using(var tint=new SolidBrush(Color.FromArgb(row.Header?58:25,color)))
                g.FillRectangle(tint,0,row.Bounds.Top,Width,rowHeight);
            using(var line=new Pen(color,Math.Max(2,S(3)))) {
                g.DrawLine(line,x,row.Header?mid:row.Bounds.Top,x,last?mid:row.Bounds.Bottom);
                g.DrawLine(line,x,mid,x+(RightEdge?-1:1)*S(9),mid);
            }
            if(last)using(var line=new Pen(color))g.DrawLine(line,0,row.Bounds.Bottom-1,Width,row.Bounds.Bottom-1);
        } else if(DetailRow(row)) {
            using(var tint=new SolidBrush(Color.FromArgb(32,color)))g.FillRectangle(tint,row.Bounds);
            using(var line=new Pen(color,Math.Max(2,S(3)))) {
                int x=RightEdge?TextRight-S(2):TextLeft+S(2);
                g.DrawLine(line,x,row.Bounds.Top,x,row.Bounds.Bottom);
            }
        }
    }
    string GroupTip(string group) {
        var label=Model.GroupLabel(group);
        var members=Model.Children(group);
        if(settings.ShowGroupCount) {
            label+=L.F("groupCount",members.Count,members.Count(w=>w.Secondary));
        }
        return label+"\n× "+L.F("closeGroup",members.Count);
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
                g.FillRectangle(brush,RightEdge?Width-edge:0,row.Bounds.Top+gap,edge,rowHeight-2*gap);
        }
    }
    void Badge(Graphics g,ShelfRow row,int count) {
        var color=C(palette.GroupBadge,"#386799");
        int w=Math.Max(S(18),TextRenderer.MeasureText(count.ToString(),small).Width+S(2));
        var icon=IconRect(row);
        int x=RightEdge?Math.Max(RailX,icon.Left-w+S(2)):Math.Min(RailX+IconRailWidth()-w,icon.Right-S(2));
        // Keep the count on the icon side of a compact close target.
        var close=CloseRect(row);
        if(!close.IsEmpty) {
            if(close.Left>=icon.Right)x=Math.Min(x,close.Left-w);
            else if(close.Right<=icon.Left)x=Math.Max(x,close.Right);
        }
        var box=new Rectangle(x,row.Bounds.Top+S(2),w,S(18));
        using(var brush=new SolidBrush(color))g.FillEllipse(brush,box);
        TextRenderer.DrawText(g,count.ToString(),small,box,color.GetBrightness()>.58?Color.Black:Color.White,
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
    }
}
}
