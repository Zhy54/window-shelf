using System;
using System.Collections.Generic;
using System.Linq;

namespace WindowShelf {
    // The status file is diagnostic. Keep its exact schema and a low-rate liveness signal.
    internal sealed class StatusGate {
        DateTime last;
        object value;
        object[] lines,fixtures;
        internal bool HeartbeatPending(DateTime now){return value!=null&&now>=last&&(now-last).TotalSeconds<30;}
        internal bool Due(DateTime now,object next,object[] rows,object[] tests) {
            return !HeartbeatPending(now) || !value.Equals(next)
                || !lines.SequenceEqual(rows) || !fixtures.SequenceEqual(tests);
        }
        internal void Written(DateTime now,object next,object[] rows,object[] tests) {
            last=now;value=next;lines=rows;fixtures=tests;
        }
    }

    internal sealed class CatalogChanges {
        sealed class Entry {
            internal readonly WindowItem Item;
            readonly string group,display,alias,app,path;
            readonly object icon;
            readonly bool secondary;
            internal string Title;
            internal Entry(WindowItem w){
                Item=w;group=w.Group;display=w.Display;alias=w.Alias;app=w.App;path=w.Path;
                icon=w.Icon;secondary=w.Secondary;Title=w.Title;
            }
            internal bool Matches(WindowItem w){
                return Item==w && group==w.Group && display==w.Display && alias==w.Alias &&
                    app==w.App && path==w.Path && ReferenceEquals(icon,w.Icon) && secondary==w.Secondary;
            }
        }
        string screens;
        readonly Dictionary<string,Entry> index=new Dictionary<string,Entry>();
        internal readonly HashSet<string> Titles=new HashSet<string>();
        internal bool Layout {get;private set;}
        internal CatalogChanges Compare(List<WindowItem> items,string displays){
            Titles.Clear();
            Layout=screens!=displays || index.Count!=items.Count;
            if(!Layout)foreach(var w in items){
                Entry old;
                if(!index.TryGetValue(w.Id,out old)||!old.Matches(w)){Layout=true;break;}
                if(old.Title!=w.Title){Titles.Add(w.Id);old.Title=w.Title;}
            }
            if(Layout){
                screens=displays;index.Clear();Titles.Clear();
                foreach(var w in items)index[w.Id]=new Entry(w);
            }
            return this;
        }
    }
}
