using System;
using Microsoft.UI.Xaml.Controls;

namespace WindowShelf;
public sealed partial class Shell {
    ToggleSwitch signIn,asAdmin;
    Button saveStartup;
    TextBlock startupStatus,currentPrivilege;
    int startupRevision;
    bool readingStartup,knownStartup,savedSignIn,savedAdmin;

    void StartupPanel(Panel stack) {
        Section(stack,"startup");
        currentPrivilege=Note("");
        Add(stack,currentPrivilege);
        signIn=Toggle(stack,"startAtLogin",false,_=>UpdateStartup(),track:false);
        asAdmin=Toggle(stack,"startElevated",false,_=>UpdateStartup(),"startupPermissionNote",track:false);
        saveStartup=Btn("applyStartup",()=>RequestStartup(true));
        Add(stack,saveStartup);
        startupStatus=Note("");
        Add(stack,startupStatus);
        RequestStartup(false);
    }

    void UpdateStartup(){
        if(signIn==null||asAdmin==null||saveStartup==null)return;
        signIn.IsEnabled=knownStartup&&!readingStartup&&!disconnected;
        asAdmin.IsEnabled=signIn.IsEnabled&&signIn.IsOn;
        saveStartup.IsEnabled=signIn.IsEnabled&&
            (signIn.IsOn!=savedSignIn||signIn.IsOn&&asAdmin.IsOn!=savedAdmin);
    }

    void RequestStartup(bool save) {
        knownStartup=false;
        readingStartup=true;
        UpdateStartup();
        startupStatus.Text=T(save?"startupApplying":"startupReading");
        try {
            channel.Send(new Request{Action=save?"saveStartup":"readStartup",
                Revision=++startupRevision,StartEnabled=signIn.IsOn,
                StartHighest=signIn.IsOn&&asAdmin.IsOn});
        } catch {Disconnected();}
    }

    void StartupResult(Packet p) {
        if(p.Revision!=startupRevision)return;
        currentPrivilege.Text=T(p.Elevated?"runningElevated":"runningStandard");
        if(p.StartKnown){
            savedSignIn=signIn.IsOn=p.StartEnabled;
            savedAdmin=asAdmin.IsOn=p.StartHighest;
        }
        knownStartup=p.StartKnown;
        readingStartup=false;
        startupStatus.Text=!string.IsNullOrEmpty(p.Error)?p.Error:
            !string.IsNullOrEmpty(p.Value)?p.Value:T(p.StartEnabled?"startupEnabled":"startupDisabled");
        UpdateStartup();
    }
}
