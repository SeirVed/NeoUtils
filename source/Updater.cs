using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

internal static class NeoUtilsUpdate
{
    const int PackageLimit = 8 * 1024 * 1024;

    public sealed class Asset
    {
        public string name { get; set; }
        public string browser_download_url { get; set; }
        public string digest { get; set; }
        public int size { get; set; }
    }

    public sealed class Installation
    {
        public string version { get; set; }
        public string sha256 { get; set; }
        public string[] features { get; set; }
        public string source_exe { get; set; }

        public void Write(string path)
        {
            string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(pending,new JavaScriptSerializer().Serialize(this));
                if(File.Exists(path)) File.Replace(pending,path,null);
                else File.Move(pending,path);
            }
            finally { if(File.Exists(pending)) File.Delete(pending); }
        }
    }

    static Installation Installed(string root)
    {
        string path = Path.Combine(root,"neoutils-install.json");
        if(!File.Exists(path) || new FileInfo(path).Length > 4096) return null;
        return new JavaScriptSerializer().Deserialize<Installation>(File.ReadAllText(path));
    }

    // Default for existing manifests; only a simple filename in this installation is allowed.
    internal static string BaselinePath(string root)
    {
        var installation = Installed(root);
        string name = installation == null ? null : installation.source_exe;
        if (String.IsNullOrEmpty(name)) name = "NEOScavenger.exe";
        if (name != Path.GetFileName(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            !String.Equals(Path.GetExtension(name), ".exe", StringComparison.OrdinalIgnoreCase) ||
            String.Equals(name, "NEOScavenger-NeoUtils.exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid original executable filename in installation metadata.");
        return Path.Combine(root,name);
    }

    internal static string CurrentVersion(string root)
    {
        var install = Installed(root);
        return install == null ? null : install.version;
    }

    internal static bool GameRunning(string path)
    {
        foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
        {
            using(process)
            {
                try
                {
                    if(String.Equals(process.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase)) return true;
                }
                catch(System.ComponentModel.Win32Exception) { return true; }
                catch(InvalidOperationException) {}
            }
        }
        return false;
    }

    internal static byte[] Download(Asset asset)
    {
        var request = (HttpWebRequest)WebRequest.Create(asset.browser_download_url);
        request.UserAgent = "NeoUtils updater";
        request.Timeout = request.ReadWriteTimeout = 8000;
        using(var response = (HttpWebResponse)request.GetResponse())
        using(var stream = response.GetResponseStream())
        using(var output = new MemoryStream())
        {
            if(response.ResponseUri.Scheme != Uri.UriSchemeHttps)
                throw new InvalidDataException("Release download did not use HTTPS.");
            var chunk = new byte[16384];
            int count;
            while((count=stream.Read(chunk,0,chunk.Length)) > 0)
            {
                if(output.Length+count > asset.size) throw new InvalidDataException("Release size mismatch.");
                output.Write(chunk,0,count);
            }
            var data = output.ToArray();
            if(data.Length != asset.size || "sha256:"+NeoUtils.Hash(data) != asset.digest)
                throw new InvalidDataException("Release checksum mismatch.");
            return data;
        }
    }

    internal static Asset FindAsset(string repo, string tag, string name, Asset[] assets)
    {
        if (assets == null) return null;
        var matches = assets.Where(a => a.name == name).ToArray();
        if (matches.Length != 1) return null;
        var asset = matches[0];
        string url = "https://github.com/" + repo + "/releases/download/" + tag + "/" + name;
        return String.Equals(asset.browser_download_url, url, StringComparison.OrdinalIgnoreCase) &&
            asset.size > 0 && asset.size <= PackageLimit &&
            Regex.IsMatch(asset.digest ?? "", @"\Asha256:[a-f0-9]{64}\z") ? asset : null;
    }

    internal static Asset EngineAsset(string tag, Asset[] assets)
    {
        if (!Regex.IsMatch(tag ?? "", @"\Av[0-9]+\.[0-9]+\.[0-9]+\z")) return null;
        return FindAsset("SeirVed/NeoUtils", tag, "NeoUtils-" + tag.Substring(1) + "-Windows.zip", assets);
    }

    internal static void AfterGameExit(string root,string tag,Asset[] assets,Func<bool> optedIn,bool automatic = false)
    {
        var asset = EngineAsset(tag, assets);
        if (asset == null) return;
        string version = tag.Substring(1);
        var installed = Installed(root);
        Version current, next;
        if(installed == null || !Version.TryParse(installed.version,out current) ||
           !Version.TryParse(version,out next) || next <= current || installed.features == null ||
           installed.features.Length == 0 || installed.features.Length > 3) return;
        string[] allowed = {"crafting","inventory","saves"};
        if(!installed.features.SequenceEqual(allowed.Where(installed.features.Contains))) return;
        string game = Path.Combine(root,"NEOScavenger-NeoUtils.exe");
        string baseline = BaselinePath(root);
        if(!File.Exists(game) || !File.Exists(baseline) || NeoUtils.Hash(File.ReadAllBytes(game)) != installed.sha256) return;
        if(!optedIn()) return;
        byte[] package = Download(asset);
        byte[] rebuilt, launcher;
        using(var zip = new ZipArchive(new MemoryStream(package),ZipArchiveMode.Read))
        {
            var launchers = zip.Entries.Where(e => e.FullName == "NeoUtils-Launcher.exe").ToArray();
            if (launchers.Length != 1 || launchers[0].Length < 2 || launchers[0].Length > 1024 * 1024)
                throw new InvalidDataException("The verified NeoUtils package lacks a compatible launcher.");
            using(var payload = launchers[0].Open())
            using(var output = new MemoryStream())
            {
                var buffer = new byte[8192];
                int count;
                while((count=payload.Read(buffer,0,buffer.Length))>0)
                {
                    if(output.Length+count>launchers[0].Length) throw new InvalidDataException("Invalid launcher size.");
                    output.Write(buffer,0,count);
                }
                launcher=output.ToArray();
            }
            if(launcher.Length!=launchers[0].Length || launcher[0]!='M' || launcher[1]!='Z')
                throw new InvalidDataException("Invalid NeoUtils launcher.");
            byte[] source = File.ReadAllBytes(baseline);
            string patchName = "patches/" + NeoUtils.PatchDirectory(source) + String.Join("-",installed.features) + ".nsdelta";
            var entry = zip.GetEntry(patchName);
            if(entry == null || entry.Length > PackageLimit) return;
            using(var patch = new MemoryStream())
            {
                using(var payload = entry.Open()) payload.CopyTo(patch);
                patch.Position = 0;
                rebuilt = NeoUtils.Build(source,installed.features,patch);
            }
        }
        while(GameRunning(game))
        {
            if(!optedIn()) return;
            Thread.Sleep(1000);
        }
        using(var gate = new Mutex(false,"NeoUtilsApplyUpdate"))
        {
            if(!gate.WaitOne(5000)) return;
            try
            {
                if(!optedIn() || GameRunning(game) || NeoUtils.Hash(File.ReadAllBytes(game)) != installed.sha256) return;
                EngineUpgrade.Queue(root,version,rebuilt,launcher,automatic);
            }
            finally { gate.ReleaseMutex(); }
        }
    }
}
