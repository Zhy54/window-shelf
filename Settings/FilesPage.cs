using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage.Pickers;

namespace WindowShelf;
public sealed partial class Shell {
    StackPanel FilesPage(){
        var page=Stack(10);
        Section(page,"jsonGuide","jsonHint");
        Add(page,Flow(new[]{
            Btn("jsonHelp",()=>Send(new Request{Action="help"})),
            Btn("jsonFolder",()=>Send(new Request{Action="folder"}))
        },190));
        var location=Note(Path.Combine(state.SettingsFolder,"settinghelp.md"));
        location.IsTextSelectionEnabled=true;Add(page,location);
        Add(page,Txt("settings.json",19,true));
        Add(page,Note(T("jsonNote")));
        Add(page,Flow(new[]{
            Btn("jsonPatch",()=>FileAction("jsonPatch"),true),
            Btn("jsonEdit",()=>FileAction("jsonEdit")),
            Btn("jsonImport",()=>FileAction("jsonImport"))
        },165));
        Section(page,"jsonExportTitle","jsonExportNote");
        Add(page,Flow(new[]{
            Btn("jsonExport",()=>ExportCopy(false),true),
            Btn("jsonDraft",()=>ExportCopy(true))
        },190));
        Add(page,Note(T("jsonDraftNote")));
        return page;
    }
    async void ExportCopy(bool draft){
        if(dialog||busy)return;
        dialog=true;
        try{
            // A folder picker never creates or truncates the user's selected settings.json.
            var picker=new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add("*");
            var folder=await picker.PickSingleFolderAsync();
            if(folder==null)return;
            if(string.IsNullOrWhiteSpace(folder.Path)||Path.TrimEndingDirectorySeparator(folder.Path)
                .Equals(Path.TrimEndingDirectorySeparator(state.SettingsFolder),StringComparison.OrdinalIgnoreCase)){
                Message(T("jsonDest"));return;
            }
            var path=await ConfigJson.ExportCopyAsync(folder.Path,baseline,cfg,draft);
            FileNotice(T(draft?"jsonDraftSaved":"jsonSaved")+" · "+path);
        }catch(Exception ex){Message(ex.Message);}
        finally{dialog=false;}
    }
    void FileNotice(string text){
        ErrorBar.Severity=InfoBarSeverity.Informational;
        ErrorBar.Message=text;ErrorBar.IsOpen=true;
    }
    async void FileAction(string action){
        if(dialog||busy)return;
        if(editor!=null||invalid.Count!=0){Message(T("jsonFix"));return;}
        dialog=true;
        try{
            int revision=state.Revision;
            string text=action=="jsonEdit"?ConfigJson.Export(cfg):"";
            if(action=="jsonImport"){
                var path=await Pick(".json");
                if(path==null)return;
                if(new FileInfo(path).Length>ConfigJson.Limit){Message(T("jsonLimit"));return;}
                text=await File.ReadAllTextAsync(path,new System.Text.UTF8Encoding(false,true));
            }
            var input=new TextBox{Text=text,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
                FontFamily=new FontFamily("Consolas"),FontSize=14,IsSpellCheckEnabled=false,
                IsTextPredictionEnabled=false,PlaceholderText="{\"ExpandedWidth\": 360}"};
            NameOf(input,T(action));
            input.Height=Math.Clamp(Root.ActualHeight-300,110,400);
            ScrollViewer.SetVerticalScrollBarVisibility(input,ScrollBarVisibility.Auto);
            var content=Stack(8);
            Add(content,input);
            var warning=Note("");Add(content,warning);
            var box=new ContentDialog{XamlRoot=Root.XamlRoot,Title=T(action),Content=content,
                PrimaryButtonText=T("jsonStage"),CloseButtonText=T("localCancel")};
            AppSettings next=null;
            string[] fields=Array.Empty<string>();
            box.PrimaryButtonClick+=(_,e)=>{
                try{next=ConfigJson.Stage(cfg,input.Text,out fields);}
                catch(Exception ex){e.Cancel=true;warning.Text=T("jsonBad")+" · "+ex.Message;}
            };
            if(await box.ShowAsync()!=ContentDialogResult.Primary)return;
            if(revision!=state.Revision||busy||editor!=null){Message(T("settingsConflict"));return;}
            if(fields.Length==0){FileNotice(T("jsonSame"));return;}
            state.Data=next;ResetPages();Select(5);Edit();
            FileNotice(T("jsonReview")+" · "+string.Join(", ",fields)+
                (fields.Contains("DeckZPath")?"\n"+T("jsonPath"):""));
        }catch(Exception ex){Message(ex.Message);}
        finally{dialog=false;}
    }
}
