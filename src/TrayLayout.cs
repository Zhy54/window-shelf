using System;
using System.Drawing;

namespace WindowShelf {
// Client coordinates. The notification area only cuts into the icon column.
// The controls and widget use the bottom of the reserved desktop strip.
internal struct TrayLayout {
    internal Rectangle Footer,Widget,Notch;
    internal int ListBottom;
    internal bool Docked {get{return !Footer.IsEmpty;}}
    internal bool SameContent(TrayLayout other) {
        return Footer==other.Footer && Widget==other.Widget && ListBottom==other.ListBottom;
    }
}

internal sealed class TrayLayoutGuide {
    int clearance;
    Rectangle lastBounds;
    float lastScale;
    internal TrayLayout Arrange(Rectangle bounds,Rectangle bar,Rectangle slot,bool right,
        int trayTop,int content,float scale,int minimumList) {
        var layout=new TrayLayout();
        int height=bounds.Height,rail=bar.Width;
        int width=bounds.Width-rail;
        int unit=(int)Math.Round(32*scale);
        int controls=width<4*unit?3*unit:2*unit;
        var strip=new Rectangle(right?bounds.Left:bar.Right,bounds.Top,width,height);
        if(slot.IsEmpty || width<unit*2 || !slot.Contains(strip) ||
            height<minimumList+controls || trayTop-bounds.Top<minimumList) {
            clearance=0;
            return layout;
        }
        int x=right?0:rail;
        int available=height-minimumList-controls;
        // A common height keeps the controls in place when switching widgets.
        bool calendar=content==1 && width>=Math.Round(147*scale) && available>=Math.Round(183*scale);
        bool tasks=content==2 && width>=Math.Round(108*scale) && available>=2*unit+(int)Math.Round(24*scale);
        int widget=calendar||tasks?Math.Min(available,8*unit):0;
        if(widget>0)layout.Widget=new Rectangle(x,height-widget,width,widget);
        layout.Footer=new Rectangle(x,height-widget-controls,width,controls);

        // Keep one status icon's worth of free space above the tray. Reclaim
        // space only after a much larger contraction. A microphone switching
        // on and off must not recenter rows or change the current page.
        int occupied=Math.Max(0,bounds.Bottom-trayTop);
        int guard=(int)Math.Round(48*scale);
        if(bounds!=lastBounds || lastScale!=scale || clearance==0 ||
           occupied>clearance || clearance-occupied>3*guard)
            clearance=occupied+guard;
        lastBounds=bounds;lastScale=scale;
        layout.ListBottom=Math.Min(layout.Footer.Top,Math.Max(minimumList,height-clearance));
        if(occupied>0)layout.Notch=new Rectangle(right?width:0,height-occupied,rail,occupied);
        return layout;
    }
}
}
