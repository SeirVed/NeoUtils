using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

internal static class EngineUpgrade
{
    const string Game = "NEOScavenger-NeoUtils.exe";
    const string Manifest = "neoutils-install.json";
    const string Backups = "neoutils-update-backups";
    const string Worker = "NeoUtils-UpgradeWorker.exe";
    internal const string FinishArgument = "--finish-engine-upgrade";
    static readonly string[] Helpers = {
        "NeoUtils-Launcher.exe", "fscommand/NeoUtilsStartup.exe", "fscommand/NeoUtilsCheck.exe",
        "fscommand/NeoUtilsUpdateAll.exe", "fscommand/NeoUtilsToggleCheck.exe", "fscommand/NeoUtilsToggleInstall.exe"
    };
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

    public sealed class Plan
    {
        public int parent { get; set; }
        public long parentStart { get; set; }
        public string oldManifestHash { get; set; }
        public string movieHash { get; set; }
        public string launcherHash { get; set; }
        public string version { get; set; }
        public bool automatic { get; set; }
    }

    static void RejectLink(string path)
    {
        if ((File.Exists(path) || Directory.Exists(path)) &&
            (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Linked NeoUtils files or folders cannot be upgraded.");
    }

    internal static void Queue(string root, string version, byte[] movie, byte[] launcher, bool automatic)
    {
        string destination = Path.Combine(root, Backups);
        RejectLink(destination);
        Directory.CreateDirectory(destination);
        string staging = Path.Combine(destination, "engine-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        var parent = Process.GetCurrentProcess();
        var plan = new Plan { parent=parent.Id, parentStart=parent.StartTime.ToUniversalTime().Ticks,
            oldManifestHash=NeoUtils.Hash(File.ReadAllBytes(Path.Combine(root,Manifest))),
            movieHash=NeoUtils.Hash(movie), launcherHash=NeoUtils.Hash(launcher),
            version=version, automatic=automatic };
        File.WriteAllBytes(Path.Combine(staging,"engine.bin"),movie);
        File.WriteAllBytes(Path.Combine(staging,"launcher.bin"),launcher);
        File.WriteAllText(Path.Combine(staging,"plan.json"),Json.Serialize(plan));
        string worker = Path.Combine(staging,Worker);
        File.Copy(parent.MainModule.FileName,worker);
        Process.Start(new ProcessStartInfo(worker,FinishArgument) {
            UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=staging });
    }

    internal static bool AllowedBySettings(string root, bool automatic)
    {
        if (!automatic) return true;
        string path = Path.Combine(root,"neoutils-launcher.json");
        if (!File.Exists(path)) return false;
        var settings = Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(path));
        object value;
        return settings != null && settings.TryGetValue("installAfterExit",out value) && value is bool && (bool)value;
    }

    internal static void Finish(string workerPath)
    {
        if (!String.Equals(Path.GetFileName(workerPath),Worker,StringComparison.OrdinalIgnoreCase)) return;
        var staging = new DirectoryInfo(Path.GetDirectoryName(workerPath));
        if (!Regex.IsMatch(staging.Name,@"\Aengine-[0-9a-f]{32}\z") || staging.Parent == null ||
            !String.Equals(staging.Parent.Name,Backups,StringComparison.OrdinalIgnoreCase) || staging.Parent.Parent == null) return;
        string root = staging.Parent.Parent.FullName;
        string planPath = Path.Combine(staging.FullName,"plan.json");
        try
        {
            RejectLink(root);
            RejectLink(staging.Parent.FullName);
            RejectLink(staging.FullName);
            RejectLink(planPath);
            var plan = Json.Deserialize<Plan>(File.ReadAllText(planPath));
            try
            {
                using (var parent = Process.GetProcessById(plan.parent))
                    if (parent.StartTime.ToUniversalTime().Ticks == plan.parentStart && !parent.WaitForExit(30000))
                        throw new IOException("The earlier updater is still running. Retry Check Now.");
            }
            catch (ArgumentException) {}
            using (var gate = new Mutex(false,"NeoUtilsApplyUpdate"))
            {
                bool locked;
                try { locked = gate.WaitOne(10000); }
                catch (AbandonedMutexException) { locked = true; }
                if (!locked) throw new IOException("Another engine update is in progress.");
                try
                {
                    if (!AllowedBySettings(root,plan.automatic)) return;
                    Apply(root,staging.FullName,plan);
                    File.Move(planPath,Path.Combine(staging.FullName,"completed.json"));
                }
                finally { gate.ReleaseMutex(); }
            }
        }
        catch (Exception error)
        {
            File.AppendAllText(Path.Combine(root,"neoutils-update.log"),
                "Engine helper upgrade: " + error.Message + Environment.NewLine);
        }
    }

    internal static void Apply(string root,string staging,Plan plan)
    {
        string game = Path.Combine(root,Game);
        string manifest = Path.Combine(root,Manifest);
        if (NeoUtilsUpdate.GameRunning(game) || NeoUtilsUpdate.GameRunning(NeoUtilsUpdate.BaselinePath(root)))
            throw new IOException("The game reopened. Close it and retry the update.");
        RejectLink(Path.Combine(root,"fscommand"));
        foreach (var path in Helpers.Concat(new[] { Game, Manifest })) RejectLink(Path.Combine(root,path));
        foreach (var file in new[]{"engine.bin","launcher.bin"}) RejectLink(Path.Combine(staging,file));
        var previous=File.ReadAllBytes(manifest);
        if (NeoUtils.Hash(previous)!=plan.oldManifestHash) throw new IOException("The installation changed before the update.");
        var current=Json.Deserialize<NeoUtilsUpdate.Installation>(System.Text.Encoding.UTF8.GetString(previous));
        if (new Version(plan.version)<=new Version(current.version) ||
            NeoUtils.Hash(File.ReadAllBytes(game))!=current.sha256)
            throw new IOException("The engine version or executable changed before the update.");
        var movie=File.ReadAllBytes(Path.Combine(staging,"engine.bin"));
        var launcher=File.ReadAllBytes(Path.Combine(staging,"launcher.bin"));
        if (NeoUtils.Hash(movie)!=plan.movieHash || NeoUtils.Hash(launcher)!=plan.launcherHash)
            throw new IOException("The staged update checksum does not match.");
        var next=new NeoUtilsUpdate.Installation {version=plan.version,features=current.features,source_exe=current.source_exe,sha256=plan.movieHash};
        var files=new Dictionary<string,byte[]>();
        files.Add(Game,movie);
        foreach(var name in Helpers) files.Add(name,launcher);
        files.Add(Manifest,System.Text.Encoding.UTF8.GetBytes(Json.Serialize(next)));
        var backups=Path.Combine(staging,"previous");
        var changed=new List<string>();
        var present=new HashSet<string>();
        try
        {
            foreach(var name in new[]{Game}.Concat(Helpers).Concat(new[]{Manifest}))
            {
                var target=Path.Combine(root,name);
                var saved=Path.Combine(backups,name);
                var temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    File.WriteAllBytes(temp,files[name]);
                    if(File.Exists(target))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(saved));
                        File.Replace(temp,target,saved);
                        present.Add(name);
                    }
                    else File.Move(temp,target);
                    changed.Add(name);
                }
                finally { if(File.Exists(temp)) File.Delete(temp); }
            }
        }
        catch
        {
            changed.Reverse();
            foreach(var name in changed)
            {
                var target=Path.Combine(root,name);
                if(present.Contains(name)) File.Replace(Path.Combine(backups,name),target,null);
                else File.Delete(target);
            }
            throw;
        }
    }
}
