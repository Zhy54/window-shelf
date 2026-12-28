using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;
namespace WindowShelf;
public sealed partial class Shell {
    GroupItem editor;
    int lastGroupVersion;
    string assign="";
    PersonPicture preview;
    static async void Picture(PersonPicture picture,string data){
        try {
            if(string.IsNullOrEmpty(data)){picture.ProfilePicture=null;return;}
            using var stream=new InMemoryRandomAccessStream();
            using(var writer=new DataWriter(stream)){writer.WriteBytes(Convert.FromBase64String(data));await writer.StoreAsync();writer.DetachStream();}
            stream.Seek(0);var bmp=new BitmapImage();
            await bmp.SetSourceAsync(stream);picture.ProfilePicture=bmp;
        }catch{picture.ProfilePicture=null;}
    }
    void DrawAvatar(){if(preview!=null&&editor!=null)Picture(preview,editor.Avatar);}
    async void OpenGroup(string key,string owner="",bool remove=false) {
        if(editor!=null){
            Select(1);Message(T("groupBusy"));return;
        }
        var existing=groups.Custom.FirstOrDefault(g=>g.Key==key);
        if(key!=""&&existing==null){Message(T("editConflict"));return;}
        Select(1);
        if(remove){
            var revision=groups.Groups;
            if(existing!=null&&await Confirm(F("confirmRemoveGroup",existing.Name))){
                if(groups.Groups!=revision){Message(T("editConflict"));return;}
                Send(new Request{Action="remove",Key=key});
            }
            return;
        }
        lastGroupVersion=groups.Groups;
        editor=existing==null?new GroupItem():new GroupItem{Key=key,Name=existing.Name,Apps=existing.Apps,Avatar=existing.Avatar};
        assign=owner;Replace(1,true);Message("");
    }
    StackPanel GroupsPage(){
        if(editor!=null)return Editor();
        var stack=Stack(8);
        Add(stack,Note(T("groupImmediate")));
        Add(stack,Flow(new[]{Btn("newGroup",()=>OpenGroup(""),true),Btn("appRefresh",()=>{
            lastList=true;Send(new Request{Action="list"});
        })}));
        if(groups.Custom.Length==0)Add(stack,Surface(Note(T("emptyGroups"))));
        foreach(var g in groups.Custom){
            var block=Stack(12);
            var grid=new Grid{ColumnSpacing=14};
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            var image=new PersonPicture{Width=46,Height=46,DisplayName=g.Name};Picture(image,g.Avatar);
            Add(grid,image);
            var info=Stack(5);Grid.SetColumn(info,1);
            Add(info,Txt(g.Name,17,true));Add(info,Note(g.Apps==""?T("manualGroup"):g.Apps.Replace("\n","   ·   ")));
            Add(grid,info);grid.DoubleTapped+=(_,_)=>OpenGroup(g.Key);
            Add(block,grid);
            Add(block,Flow(new[]{Btn("editGroup",()=>OpenGroup(g.Key)),Btn("removeGroup",()=>OpenGroup(g.Key,"",true))}));
            Add(stack,Surface(block));
        }
        Section(stack,"neverList","blockedHint");
        Toggle(stack,"neverAll",groups.NeverAll,on=>Send(new Request{Action="never",Flag=on}),track:false);
        var app=Input(stack,"runningApp","",_=>{},false);
        if(groups.Running.Length>0)Choice(stack,"appChoose",new[]{T("appChoose")}.Concat(groups.Running).ToArray(),0,
            i=>{if(i>0)app.Text=groups.Running[i-1];},track:false);
        Add(stack,Btn("blockApp",()=>Send(new Request{Action="exclude",Value=app.Text,Flag=true})));
        foreach(var id in groups.Excluded){
            var row=Stack(8);Add(row,Txt(id));Add(row,Btn("allowGroup",()=>Send(new Request{Action="exclude",Value=id})));
            Add(stack,Surface(row));
        }
        return stack;
    }
    StackPanel Editor(){
        var stack=Stack(10);
        Add(stack,Btn("closeEditor",CancelGroup));
        var current=editor;
        var name=Input(stack,"groupName",editor.Name,v=>current.Name=v,false);name.MaxLength=60;
        preview=new PersonPicture{DisplayName=editor.Name,Width=64,Height=64,HorizontalAlignment=HorizontalAlignment.Center};
        name.TextChanged+=(_,_)=>preview.DisplayName=name.Text;
        DrawAvatar();
        var avatar=Stack(12);Add(avatar,preview);
        Add(avatar,Flow(new[]{Btn("pickAvatar",async ()=>{
            try {
                var path=await Pick(".jpg",".jpeg",".png",".bmp");
                if(path!=null&&current==editor)Send(new Request{Action="avatar",Path=path});
            }catch{Message(T("badAvatar"));}
        }),Btn("clearAvatar",()=>{current.Avatar="";DrawAvatar();})}));
        Add(stack,Surface(avatar));
        var panel=Stack(10);Add(panel,Txt(T("ruleHint")));
        var rules=new TextBox{Text=editor.Apps,AcceptsReturn=true,MinHeight=124,TextWrapping=TextWrapping.Wrap,FontSize=16};
        NameOf(rules,T("ruleHint"));rules.TextChanged+=(_,_)=>current.Apps=rules.Text;
        Add(panel,rules);
        void Append(params string[] names) {
            rules.Text=string.Join("\n",rules.Text.Split(new[]{'\r','\n',';',',','；','，'},StringSplitOptions.TrimEntries|
                StringSplitOptions.RemoveEmptyEntries).Concat(names).Distinct(StringComparer.OrdinalIgnoreCase));
        }
        Add(panel,Btn("officePreset",()=>{if(string.IsNullOrWhiteSpace(name.Text))name.Text="Office";Append("WINWORD.exe","EXCEL.exe","POWERPNT.exe");}));
        Add(stack,Surface(panel));
        var apps=groups.Running;
        if(apps.Length>0)Choice(stack,"addApp",new[]{T("appChoose")}.Concat(apps).ToArray(),0,i=>{if(i>0)Append(apps[i-1]);},track:false);
        Add(stack,Flow(new[]{Btn("localSave",()=>{
            if(lastGroupVersion!=groups.Groups){Message(T("editConflict"));return;}
            Send(new Request{Action="put",Item=current,Assign=assign});
        },true),Btn("localCancel",CancelGroup)}));
        return stack;
    }
    async void CancelGroup(){
        if(editor==null)return;
        var original=groups.Custom.FirstOrDefault(g=>g.Key==editor.Key)??new GroupItem();
        if((editor.Name!=original.Name||editor.Apps!=original.Apps||editor.Avatar!=original.Avatar)&&
            !await Confirm(T("groupDiscard"),"groupDiscardAction","keepEditing"))return;
        editor=null;Message("");Replace(1,true);
    }
}
