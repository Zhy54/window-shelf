using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace WindowShelf {
static class TaskViews {
    internal static string ScreenTag(string device,string[] screens) {
        const string prefix=@"\\.\DISPLAY";
        int actual;
        if(device!=null&&device.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&
            Int32.TryParse(device.Substring(prefix.Length),out actual)&&actual>0)return "D"+actual;
        return "D"+(Array.IndexOf(screens,device)+1);
    }
    internal static string Target(string selection,string configured,string device,string[] connected) {
        if(configured=="off")return "off";
        if(selection=="all")return "all";
        if(selection=="local")return device;
        if(selection!=null&&connected.Contains(selection))return selection;
        return configured=="local"?device:configured;
    }
    internal static List<WindowItem> Select(List<WindowItem> windows,string target,string query,Preferences pref) {
        if(target=="off")return new List<WindowItem>();
        if(String.IsNullOrWhiteSpace(query))return windows.Where(w=>target=="all"||w.Display==target).ToList();
        var words=query.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        return windows.Where(w=>{
            string label;
            pref.GroupAliases.TryGetValue(w.Group,out label);
            var group=pref.Rules.Find(w.Group);
            string file=Path.GetFileName(w.Path);
            string friendly=String.Equals(file,"POWERPNT.EXE",StringComparison.OrdinalIgnoreCase)?"PowerPoint":null;
            var names=new[]{w.Title,w.Alias,w.App,file,friendly,label,group==null?null:group.Name};
            return words.All(word=>names.Any(name=>name!=null&&name.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0));
        }).ToList();
    }
    internal static List<ShelfRow> Rows(ShelfModel model,bool searching,bool pinned,string detail,string peek,Func<string,bool> expand) {
        var rows=new List<ShelfRow>(model.Windows.Count);
        foreach(var group in model.MemberGroups()) {
            var g=group.Key;
            var members=model.OrderedMembers(g,group);
            bool grouped=!searching&&(members.Count>1||model.Pref.Rules.Find(g)!=null);
            bool inline=grouped&&expand(g);
            if(grouped) {
                rows.Add(new ShelfRow{Group=g,Header=true,Inline=inline,Members=members});
                if(!inline&&(pinned?g!=detail:model.Pref.Collapsed.Contains(g)&&!(g==detail&&g==peek)))continue;
            }
            foreach(var w in members)rows.Add(new ShelfRow{Group=g,Window=w,Child=grouped,Inline=inline,Members=grouped?members:null});
        }
        return rows;
    }
    // Detail previews occupy the adjacent column. Only rows in the main column consume slots.
    internal static List<List<ShelfRow>> Pages(List<ShelfRow> source,int capacity) {
        var page=new List<ShelfRow>();
        var pages=new List<List<ShelfRow>>{page};
        int used=0;
        foreach(var row in source) {
            if(row.Child&&!row.Inline){page.Add(row);continue;}
            if(used>=capacity||(capacity>=2&&used==capacity-1&&row.Header&&row.Inline)) {
                page=new List<ShelfRow>();pages.Add(page);used=0;
                if(row.Child&&capacity>=2) {
                    page.Add(new ShelfRow{Header=true,Group=row.Group,Inline=true,Members=row.Members});
                    used++;
                }
            }
            page.Add(row);used++;
        }
        return pages;
    }
    internal static bool AdjustPopup(Point click,Rectangle screen,Rectangle actual,Func<Point,bool> move) {
        var desired=MenuPoint(click,actual.Size,screen);
        return actual.Location==desired||move(desired);
    }
    internal static Point MenuPoint(Point click,Size size,Rectangle bounds) {
        int left=click.X+size.Width<=bounds.Right?click.X:click.X-size.Width;
        int top=click.Y+size.Height<=bounds.Bottom?click.Y:click.Y-size.Height;
        return new Point(Math.Max(bounds.Left,Math.Min(left,bounds.Right-size.Width)),
            Math.Max(bounds.Top,Math.Min(top,bounds.Bottom-size.Height)));
    }
}
sealed class FooterButton {
    public string Text,Action;
    public Rectangle Bounds;
    public bool Selected,Disabled;
}
sealed class FooterLayout {
    public int Bottom;
    public Rectangle Search,Clear;
    public List<FooterButton> Buttons=new List<FooterButton>();
    internal static int Height(int height,int header,int row,int unit) {
        int available=height-header-row;
        return available>=unit*2?unit*2:available>=unit?unit:0;
    }
    internal static FooterLayout Build(int x,int width,int height,int footer,int unit,bool compact,int page,int pages,
                                       string device,string target,string[] screens,bool searching,string all,string local,string search,bool docked=false) {
        var plan=new FooterLayout{Bottom=height-footer};
        if(footer==0||width<=0)return plan;
        int y=plan.Bottom;
        int high=footer>=unit*2?unit:footer;
        int small=Math.Max(1,unit*3/4);
        bool thin=compact||(!docked&&width<unit*6);
        bool stacked=docked&&footer>=3*unit;
        bool shortNav=docked&&width<unit*6;
        Action<string,string,int,int,bool,bool> add=(label,action,start,len,active,disabled)=>{
            if(len>0)plan.Buttons.Add(new FooterButton{Text=label,Action=action,Bounds=new Rectangle(x+start,y,len,high),
                Selected=active,Disabled=disabled});
        };
        if(thin) {
            if(pages>1) {
                int edge=width/3;
                add("<","prev",0,edge,false,page==0);
                add((page+1).ToString(),"pages",edge,width-2*edge,true,false);
                add(">","next",width-edge,edge,false,page==pages-1);
            } else add(searching?search:target=="all"?all:target==device?local:TaskViews.ScreenTag(target,screens),"screens",0,width,true,searching);
        } else {
            var others=screens.Where(s=>s!=device).ToArray();
            int numbers=pages<=1?0:shortNav?1:Math.Min(3,pages);
            int reserve=stacked?0:shortNav?unit*9/4:3*unit;
            int slot=Math.Min(unit,(width-reserve)/Math.Max(1,numbers+2));
            int center=numbers==0||stacked?0:slot*(numbers+2);
            int margin=(width-center)/2;
            if(searching) {
                add(search,"screens",0,Math.Min(margin,unit*3),true,true);
            } else {
                add(target=="all"?all:local,"scope",0,Math.Min(margin,unit*3),target==device||target=="all",false);
                int count=Math.Max(1,margin/small);
                for(int i=0;i<others.Length&&i<count;i++) {
                    bool more=i==count-1&&others.Length>count;
                    int len=Math.Min(unit,margin/Math.Min(others.Length,count));
                    add(more?"…":TaskViews.ScreenTag(others[i],screens),more?"screens":"device:"+others[i],
                        width-len*(Math.Min(others.Length,count)-i),len,more?Array.IndexOf(others,target)>=i:target==others[i],false);
                }
            }
            if(numbers>0) {
                if(stacked){y+=unit;margin=(width-3*slot)/2;}
                add("<","prev",margin,slot,false,page==0);
                int start=Math.Max(0,Math.Min(pages-numbers,page-numbers/2));
                for(int i=0;i<numbers;i++) {
                    int n=i+start;
                    add((n+1).ToString(),shortNav?"pages":"page:"+n,margin+slot*(i+1),slot,n==page,false);
                }
                add(">","next",margin+slot*(numbers+1),slot,false,page==pages-1);
            }
        }
        if(footer>=unit*2) {
            y=height-unit;
            if(thin) {
                int left=pages>1?width/2:0;
                if(left>0)add(searching?"◎":target=="all"?all:target==device?local:TaskViews.ScreenTag(target,screens),"screens",0,left,true,searching);
                add("","query",left,width-left,false,false);
            } else {
                plan.Search=new Rectangle(x+unit/4,y+2,width-unit-unit/4,unit-4);
                plan.Clear=new Rectangle(x+width-unit,y,unit,unit);
            }
        }
        return plan;
    }
}
}
