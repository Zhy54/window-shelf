using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace WindowShelf {
partial class ShelfForm {
    // The taskbar may sit above the overflow popup while it slides out. Only
    // the rail needs to be above Explorer during those frames.
    sealed class RailCover : Form {
        internal RailCover(){
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;
            TopMost=true;
            DoubleBuffered=true;
            BackgroundImageLayout=ImageLayout.None;
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {get{
            var c=base.CreateParams;c.ExStyle|=0x08000080;return c;
        }}
        protected override void Dispose(bool disposing){
            if(disposing && BackgroundImage!=null){
                var image=BackgroundImage;BackgroundImage=null;image.Dispose();
            }
            base.Dispose(disposing);
        }
    }
    RailCover railCover;
    bool restoringOrder;
    IntPtr overflow;
    void ReleaseRail(){
        var old=railCover;railCover=null;overflow=IntPtr.Zero;
        if(old!=null){
            if(old.Visible)Native.SetWindowPos(old.Handle,IntPtr.Zero,0,0,0,0,0x297);
            old.Dispose();
        }
    }
    protected override void OnVisibleChanged(EventArgs e){
        if(!Visible)ReleaseRail();
        base.OnVisibleChanged(e);
    }
    internal Rectangle CoverArea(){
        var area=Rectangle.Intersect(Bounds,taskRect);
        if(!cover || area.Width<=0 || area.Height<=0)return Rectangle.Empty;
        area.Height=Math.Min(area.Bottom,trayLayout.Notch.IsEmpty?trayRect.Top:Top+trayLayout.Notch.Top)-area.Top;
        return area.Height>0?area:Rectangle.Empty;
    }
    internal Bitmap PaintRail(Rectangle area){
        area.Offset(-Left,-Top);
        using(var full=new Bitmap(Width,Height)){
            DrawToBitmap(full,ClientRectangle);
            return full.Clone(area,full.PixelFormat);
        }
    }
    void PrepareRail(Rectangle area){
            var image=PaintRail(area);
            railCover=new RailCover{BackgroundImage=image,Bounds=area};
            if(Region!=null){
                var region=Region.Clone();
                region.Translate(Left-area.Left,Top-area.Top);
                region.Intersect(new Rectangle(Point.Empty,area.Size));
                railCover.Region=region;
            }
    }
    void FastRail(){
        if(!restoringOrder && railCover!=null && railCover.Visible && Native.IsAbove(taskbarHandle,Handle))
            Native.KeepAboveTaskbar(railCover.Handle,taskbarHandle);
    }
    void ProtectRail(IntPtr popup,bool closing){
        var area=CoverArea();
        if(area.IsEmpty){ReleaseRail();return;}
        if(railCover==null || railCover.Bounds!=area){
            ReleaseRail();
            PrepareRail(area);
            railCover.Show();
            if(!closing)Native.SetWindowPos(railCover.Handle,Handle,0,0,0,0,0x213);
            railCover.Update();
        }
        overflow=popup;
        if(closing)Native.KeepAboveTaskbar(railCover.Handle,taskbarHandle);
        else if(Native.IsAbove(railCover.Handle,Handle))
            Native.SetWindowPos(railCover.Handle,Handle,0,0,0,0,0x213);
    }
    void RestoreOrder(){
        RestoreOrderFor(Native.FindWindow(Native.OverflowClass,null));
    }
    void RestoreOrderFor(IntPtr popup){
        if(restoringOrder)return;
        restoringOrder=true;
        try{
            bool closing;
            if(taskbarHandle!=IntPtr.Zero && Native.OverflowVisible(Handle,taskbarHandle,popup,out closing)){
                if(!closing)Native.KeepAboveTaskbar(Handle,taskbarHandle);
                ProtectRail(popup,closing);
            }else{
                Native.KeepAboveTaskbar(Handle,taskbarHandle);
                if(railCover!=null && (!Native.IsWindow(taskbarHandle) || !Native.IsWindowVisible(taskbarHandle)
                    || Native.IsAbove(Handle,taskbarHandle))){
                    ReleaseRail();
                    // Destroying a topmost tool window can re-promote the active bar.
                    Native.KeepAboveTaskbar(Handle,taskbarHandle);
                }
            }
        }finally{restoringOrder=false;}
    }
    const string OneDriveClass="OneDriveReactNativeWin32WindowClass";
    IntPtr flyoutWindow;
    Rectangle flyoutBounds;
    readonly FlyoutClip shelfClip=new FlyoutClip();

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
    }
    void ApplyShelfClip() {
        var rail=strip.IsEmpty?Rectangle.Empty:new Rectangle(RailX,0,IconRailWidth(),Height);
        shelfClip.Apply(this,Host.flyoutBounds,rail,strip,Host.searchPanel,trayLayout.Notch);
    }
}

// Cut only the intersection out of our own HWNDs. Win32 uses the same region
// for rendering and hit testing. Never raise, activate or modify another app.
sealed class FlyoutClip {
    Rectangle cut,searchCut,rail,strip,tray;
    Size size;
    internal static Rectangle Cut(Rectangle area,Rectangle panel) {
        Rectangle overlap=Rectangle.Intersect(area,panel);
        if(overlap.Width<=0||overlap.Height<=0)return Rectangle.Empty;
        overlap.Offset(-area.Left,-area.Top);
        return overlap;
    }
    internal static Region Mask(Rectangle client,Rectangle overlap,Rectangle second,Rectangle iconRail,Rectangle titles,Rectangle notch=default(Rectangle)) {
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
        if(!notch.IsEmpty) {
            if(mask==null)mask=new Region(client);
            mask.Exclude(notch);
        }
        return mask;
    }
    public void Apply(Form form,Rectangle panel,Rectangle iconRail,Rectangle titles,Rectangle search,Rectangle notch) {
        var overlap=Cut(form.Bounds,panel);
        var second=Cut(form.Bounds,search);
        bool same=cut==overlap&&searchCut==second&&rail==iconRail&&strip==titles&&size==form.ClientSize;
        if(same&&notch==tray)return;
        var old=tray;
        form.Region=Mask(form.ClientRectangle,overlap,second,iconRail,titles,notch);
        tray=notch;
        searchCut=second;
        cut=overlap;rail=iconRail;strip=titles;size=form.ClientSize;
        if(same&&!old.IsEmpty&&!notch.IsEmpty)form.Invalidate(Rectangle.Union(old,notch));
        else form.Invalidate();
    }
}
}
