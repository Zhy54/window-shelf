using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace WindowShelf {
partial class ShelfForm {
    const string OneDriveClass="OneDriveReactNativeWin32WindowClass";
    IntPtr flyoutWindow;
    Rectangle flyoutBounds;
    readonly FlyoutClip shelfClip=new FlyoutClip();
    readonly FlyoutClip trayClip=new FlyoutClip();

    internal static bool OneDrivePanel(string name,string cls,long style) {
        // The tray flyout is an unowned WS_EX_TOOLWINDOW. Leave settings and sync dialogs alone.
        return cls==OneDriveClass && (style&0x80)!=0 &&
            String.Equals(name,"OneDrive",StringComparison.OrdinalIgnoreCase);
    }
    static bool PanelBounds(IntPtr h,out Rectangle bounds) {
        bounds=Rectangle.Empty;
        if(h==IntPtr.Zero || !Native.IsWindowVisible(h) || Native.IsIconic(h) ||
            Native.Class(h)!=OneDriveClass || Native.Cloaked(h))return false;
        var name=Path.GetFileNameWithoutExtension(Native.PathOf(Native.Pid(h)));
        Native.RECT r;
        if(!OneDrivePanel(name,OneDriveClass,Native.GetWindowLongPtr(h,-20).ToInt64()) ||
           !Native.GetWindowRect(h,out r) || r.R<=r.L || r.B<=r.T)return false;
        bounds=r.Rect;
        return true;
    }
    void RefreshFlyout(IntPtr candidate) {
        Rectangle bounds;
        if(PanelBounds(candidate,out bounds))flyoutWindow=candidate;
        else if(candidate==flyoutWindow || !PanelBounds(flyoutWindow,out bounds))flyoutWindow=IntPtr.Zero;
        if(flyoutBounds==bounds)return;
        flyoutBounds=bounds;
        ClipView();
        foreach(var view in mirrors.Values)view.ClipView();
    }
    void ClipView() {
        if(Visible)ApplyShelfClip();
        if(space!=null&&!space.IsDisposed&&space.Visible)
            trayClip.Apply(space,Host.flyoutBounds,Rectangle.Empty,Rectangle.Empty,Host.searchPanel);
    }
    void ApplyShelfClip() {
        var rail=strip.IsEmpty?Rectangle.Empty:new Rectangle(RailX,0,IconRailWidth(),Height);
        shelfClip.Apply(this,Host.flyoutBounds,rail,strip,Host.searchPanel);
    }
}

// Cut only the intersection out of our own HWNDs. Win32 uses the same region
// for rendering and hit testing. Never raise, activate or modify another app.
sealed class FlyoutClip {
    Rectangle cut,searchCut,rail,strip;
    Size size;
    internal static Rectangle Cut(Rectangle area,Rectangle panel) {
        Rectangle overlap=Rectangle.Intersect(area,panel);
        if(overlap.Width<=0||overlap.Height<=0)return Rectangle.Empty;
        overlap.Offset(-area.Left,-area.Top);
        return overlap;
    }
    internal static Region Mask(Rectangle client,Rectangle overlap,Rectangle second,Rectangle iconRail,Rectangle titles) {
        Region mask=null;
        if(!titles.IsEmpty) {
            mask=new Region(iconRail);
            mask.Union(titles);
        }
        if(!overlap.IsEmpty) {
            if(mask==null)mask=new Region(client);
            mask.Exclude(overlap);
        }
        if(!second.IsEmpty) {
            if(mask==null)mask=new Region(client);
            mask.Exclude(second);
        }
        return mask;
    }
    public void Apply(Form form,Rectangle panel,Rectangle iconRail,Rectangle titles,Rectangle search) {
        var overlap=Cut(form.Bounds,panel);
        var second=Cut(form.Bounds,search);
        if(cut==overlap&&searchCut==second&&rail==iconRail&&strip==titles&&
            ((overlap.IsEmpty&&second.IsEmpty)||size==form.ClientSize))return;
        form.Region=Mask(form.ClientRectangle,overlap,second,iconRail,titles);
        searchCut=second;
        cut=overlap;rail=iconRail;strip=titles;size=form.ClientSize;
        form.Invalidate();
    }
}
}
