namespace WindowShelf {
public sealed class DisplayOptions {
    public int Side,Layout,Space,BeforePin;
    internal bool Right(AppSettings settings){return Side==0?settings.RightSide:Side==2;}
    internal bool Reserve(AppSettings settings){return Space==0?settings.ReserveSpace:Space==1;}
    internal int Mode(AppSettings settings,Preferences pref){return Layout==0?settings.DefaultMode(pref):Layout;}
    internal bool Pinned(AppSettings settings,Preferences pref){return Mode(settings,pref)==3;}
    internal bool Read(AppSettings settings){return Layout==0?(settings.DefaultLayout==0?settings.Reading:settings.DefaultLayout==2):Layout==2;}
    internal bool HoverOpens(AppSettings settings,Preferences pref){return Mode(settings,pref)==1;}
    internal DisplayOptions Toggled(AppSettings settings,Preferences pref) {
        var next=(DisplayOptions)MemberwiseClone();
        int fallback=settings.DefaultMode(pref);
        if(Pinned(settings,pref))
            next.Layout=BeforePin==1||BeforePin==2||BeforePin==4?BeforePin:fallback!=3?fallback:settings.Reading?2:1;
        else {next.BeforePin=Mode(settings,pref);next.Layout=3;}
        return next;
    }
    internal void Normalize() {
        if(Side<0||Side>2)Side=0;
        if(Layout<0||Layout>4)Layout=0;
        if(Space<0||Space>2)Space=0;
    }
}
}
