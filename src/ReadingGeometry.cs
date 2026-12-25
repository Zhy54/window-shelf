using System;
using System.Drawing;
using System.Windows.Forms;

namespace WindowShelf {
// All coordinates are physical client pixels. "Left" and "right" are absolute.
// Only Between follows the side on which the title appears.
internal struct ReadingGeometry {
    internal const int Between=0,Left=1,Right=2;
    internal Rectangle Icon,Close,Title;
    internal static int Expanded(int rail,int requested,int room){
        return Math.Max(rail,Math.Min(requested,Math.Max(0,room)));
    }
    internal static Rectangle Strip(bool right,int rail,int full,int top,int bottom){
        if(full<=rail||bottom<=top)return Rectangle.Empty;
        return new Rectangle(right?0:rail,top,full-rail,bottom-top);
    }
    internal static readonly TextFormatFlags TitleFlags=TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|
        TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
    internal static void DrawTitle(Graphics g,string text,Font font,Rectangle rect,Color color){
        if(rect.Width>0)TextRenderer.DrawText(g,text,font,rect,color,TitleFlags);
    }
    internal static bool Release(string downId,string upId,Rectangle down,Rectangle up,Point mouse){
        return downId!=null&&downId==upId&&down==up&&up.Contains(mouse);
    }
    internal static ReadingGeometry Arrange(int total,int rail,bool right,bool visibleTitle,int position,
        bool header,int y,int height,int icon,int requestedClose,int track,float scale) {
        var row=new ReadingGeometry();
        position=PageLayout.NormalizeClose(position);
        total=Math.Max(1,total);rail=Math.Max(1,Math.Min(rail,total));
        int origin=right?total-rail:0;
        int gap=Math.Max(1,(int)Math.Round(2*scale));
        int margin=Math.Max(1,(int)Math.Round(8*scale));
        int near=Math.Max(1,(int)Math.Round(22*scale));
        int safe=Math.Max(1,(int)Math.Round(18*scale));
        int a=origin+(right?track:0),b=origin+rail-(right?0:track);
        int t0=right?0:rail,t1=right?origin:total;
        visibleTitle=visibleTitle&&t1>t0;
        bool outer=right?position==Right:position==Left;
        bool inRail=!header&&(!visibleTitle||outer||t1-t0<safe+2*margin);
        int iconMin=a,iconMax=b;
        if(inRail) {
            bool left=position==Left||(position==Between&&right);
            int space=Math.Max(0,b-a);
            int center=origin+(rail-icon)/2;
            int free=left?center-a:b-center-icon;
            int close=Math.Min(Math.Max(safe,Math.Min(near,free-gap)),space/2);
            if(close>0){
                // Keep the pointer target outside the scroll thumb. Move the icon only
                // when a large icon in a narrow rail leaves too little room for a safe hit.
                if(position==Between&&!visibleTitle) {
                    int inset=Math.Min(Math.Max(0,free-close-gap),margin);
                    if(left)a+=inset;else b-=inset;
                }
                row.Close=new Rectangle(left?a:b-close,y,close,height);
                if(left)iconMin=row.Close.Right+gap;else iconMax=row.Close.Left-gap;
            }
        }
        int size=Math.Max(1,Math.Min(icon,Math.Min(height,iconMax-iconMin)));
        int x=Math.Max(iconMin,Math.Min(iconMax-size,origin+(rail-size)/2));
        row.Icon=new Rectangle(x,y+(height-size)/2,size,size);
        if(visibleTitle){
            if(!header&&!inRail){
                int width=Math.Min(requestedClose,Math.Max(safe,t1-t0-(int)Math.Round(52*scale)));
                bool first=position==Left||(position==Between&&!right);
                row.Close=new Rectangle(first?t0:t1-width,y,width,height);
                if(first)t0+=width;else t1-=width;
            }
            int pad=Math.Min(margin,(t1-t0)/4);
            row.Title=new Rectangle(t0+pad,y,Math.Max(0,t1-t0-2*pad),height);
        }
        return row;
    }
    internal static void Cross(Graphics g,Rectangle area,Color ink,float scale) {
        if(area.Width<3||area.Height<3)return;
        int d=Math.Max(1,Math.Min((int)Math.Round(7*scale),Math.Min(area.Width,area.Height)/3));
        int x=area.Left+area.Width/2,y=area.Top+area.Height/2;
        using(var pen=new Pen(ink,Math.Max(1,(int)Math.Round(2*scale)))){
            g.DrawLine(pen,x-d,y-d,x+d,y+d);
            g.DrawLine(pen,x+d,y-d,x-d,y+d);
        }
    }
}
}
