using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;

namespace WindowShelf {
internal sealed class ShelfStartup {
    const string TaskName = "WindowShelf";
    const int InteractiveToken = 3;
    const int Update = 4;
    const int Create = 2;
    const int LogonTrigger = 9;
    const int FileNotFound = unchecked((int)0x80070002);

    public bool Enabled { get; private set; }
    public bool Highest { get; private set; }

    public static bool IsElevated() {
        using (var identity = WindowsIdentity.GetCurrent()) {
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    static dynamic Connect(out dynamic service) {
        service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
        service.Connect();
        return service.GetFolder("\\");
    }

    static dynamic GetTask(dynamic folder, string name) {
        try { return folder.GetTask(name); }
        catch (FileNotFoundException) { return null; }
        catch (COMException ex) { if (ex.ErrorCode != FileNotFound) throw; return null; }
    }

    static bool SameUser(string name, WindowsIdentity identity) {
        try {
            var sid = name.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase)
                ? new SecurityIdentifier(name)
                : (SecurityIdentifier)new NTAccount(name).Translate(typeof(SecurityIdentifier));
            return sid.Equals(identity.User);
        } catch (IdentityNotMappedException) { return false; }
    }

    static void VerifyDefinition(dynamic definition, WindowsIdentity identity) {
        if (definition.Actions.Count != 1 || definition.Triggers.Count != 1 ||
            definition.Principal.LogonType != InteractiveToken ||
            !SameUser((string)definition.Principal.UserId, identity))
            throw new InvalidOperationException(L.T("taskMismatch"));

        dynamic action = definition.Actions.Item(1);
        dynamic trigger = definition.Triggers.Item(1);
        if (action.Type != 0 || !String.IsNullOrWhiteSpace((string)action.Arguments) ||
            trigger.Type != LogonTrigger || !SameUser((string)trigger.UserId, identity))
            throw new InvalidOperationException(L.T("taskMismatch"));

        string startupPath = action.Path;
        string currentPath = Application.ExecutablePath;
        if (!String.Equals(startupPath, currentPath, StringComparison.OrdinalIgnoreCase)) {
            string startupFile = Path.GetFileName(startupPath);
            string currentFile = Path.GetFileName(currentPath);
            bool sameName = String.Equals(startupFile, currentFile, StringComparison.OrdinalIgnoreCase);
            throw new InvalidOperationException(L.F("taskDifferentProgram",
                sameName ? startupPath : startupFile, sameName ? currentPath : currentFile));
        }
    }

    public static ShelfStartup Read() { return Read(TaskName); }

    static ShelfStartup Read(string name) {
        dynamic service;
        dynamic folder = Connect(out service);
        dynamic task = GetTask(folder, name);
        if (task == null) return new ShelfStartup();
        dynamic definition = task.Definition;
        using (var identity = WindowsIdentity.GetCurrent()) VerifyDefinition(definition, identity);
        return new ShelfStartup { Enabled = task.Enabled && definition.Triggers.Item(1).Enabled,
            Highest = definition.Principal.RunLevel == 1 };
    }

    public static int ApplyFromCommandLine(string enabledText, string highestText, string requesterSid) {
        if ((enabledText != "0" && enabledText != "1") || (highestText != "0" && highestText != "1")) return 2;
        using (var identity = WindowsIdentity.GetCurrent()) if (identity.User.Value != requesterSid) return 2;
        try { Apply(TaskName, enabledText == "1", highestText == "1"); return 0; }
        catch (COMException ex) { return ex.ErrorCode == unchecked((int)0x80070005) ? 5 : 1; }
        catch (UnauthorizedAccessException) { return 5; }
        catch (Exception) { return 1; }
    }

    static void Apply(string name, bool enabled, bool highest) {
        dynamic service;
        dynamic folder = Connect(out service);
        dynamic task = GetTask(folder, name);
        if (task == null && !enabled) return;
        using (var identity = WindowsIdentity.GetCurrent()) {
            dynamic definition;
            if (task != null) {
                definition = task.Definition;
                VerifyDefinition(definition, identity);
            } else {
                definition = service.NewTask(0);
                definition.RegistrationInfo.Description = "Window Shelf: start after interactive sign-in.";
                definition.Principal.UserId = identity.Name;
                definition.Principal.LogonType = InteractiveToken;
                dynamic trigger = definition.Triggers.Create(LogonTrigger);
                trigger.UserId = identity.Name;
                trigger.Delay = "PT30S";
                dynamic action = definition.Actions.Create(0);
                action.Path = Application.ExecutablePath;
                action.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
                definition.Settings.DisallowStartIfOnBatteries = false;
                definition.Settings.StopIfGoingOnBatteries = false;
                definition.Settings.ExecutionTimeLimit = "PT0S";
                definition.Settings.MultipleInstances = 2;
            }
            definition.Settings.Enabled = enabled;
            if (enabled) definition.Triggers.Item(1).Enabled = true;
            definition.Principal.RunLevel = highest ? 1 : 0;
            folder.RegisterTaskDefinition(name, definition, task == null ? Create : Update,
                identity.Name, null, InteractiveToken, null);
        }
    }

    public static void VerifyRoundTrip() {
        string name = "WindowShelf-selftest-" + Guid.NewGuid().ToString("N");
        try {
            Apply(name, true, IsElevated());
            var state = Read(name);
            if (!state.Enabled || state.Highest != IsElevated()) throw new InvalidOperationException("Task registration did not read back.");
            Apply(name, false, false);
            state = Read(name);
            if (state.Enabled || state.Highest) throw new InvalidOperationException("Disabled task still reads as active or elevated.");
        } finally {
            dynamic service;
            dynamic folder = Connect(out service);
            if (GetTask(folder, name) != null) folder.DeleteTask(name, 0);
        }
    }
}
}
