using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal static class Launcher
{
    const string VersionLabel = "0.2.10";
    const string DefaultRepository = "SeirVed/NeoUtils";
    static readonly Regex Repository = new Regex(@"\A[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\z");
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

    public sealed class Settings
    {
        public bool checkOnLaunch { get; set; }
        public bool installAfterExit { get; set; }
        public List<Mod> modLinks { get; set; }
    }

    public sealed class Mod
    {
        public string name { get; set; }
        public string version { get; set; }
        public string github { get; set; }
        public string registration { get; set; }
        public string path { get; set; }
        public string latest { get; set; }
        public string url { get; set; }
        public string status { get; set; }
        public string asset { get; set; }
        public string action { get; set; }
    }

    public sealed class Release
    {
        public string tag_name { get; set; }
        public bool draft { get; set; }
        public bool prerelease { get; set; }
        public NeoUtilsUpdate.Asset[] assets { get; set; }
    }

    static bool SafeRepository(string slug)
    {
        return slug != null && slug.Length <= 160 && Repository.IsMatch(slug)
            && slug.Split('/').All(part => part != "." && part != "..");
    }

    static Version ParseVersion(string value)
    {
        Version version;
        if (!System.Version.TryParse((value ?? "").TrimStart('v', 'V'), out version)) return null;
        return new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
    }

    static T Read<T>(string path) where T : class
    {
        if (!File.Exists(path) || new FileInfo(path).Length > 65536) return null;
        try { return Json.Deserialize<T>(File.ReadAllText(path)); }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    static Dictionary<string, string> ModRegistration(string path)
    {
        var vars = new Dictionary<string, string>();
        if (!File.Exists(path)) return vars;
        foreach (string pair in File.ReadAllText(path).Replace("\r", "").Replace("\n", "").Split('&'))
        {
            int eq = pair.IndexOf('=');
            if (eq > 0) vars[pair.Substring(0, eq)] = Uri.UnescapeDataString(pair.Substring(eq + 1));
        }
        return vars;
    }

    static IEnumerable<Mod> RegisteredMods(string root)
    {
        var values = ModRegistration(Path.Combine(root, "getmods.php"));
        string countText;
        int count;
        if (!values.TryGetValue("nRows", out countText) || !int.TryParse(countText, out count)) yield break;
        for (int i = 0; i < Math.Min(256, count); i++)
        {
            string folder, name;
            if (!values.TryGetValue("strModURL" + i, out folder) ||
                !values.TryGetValue("strModName" + i, out name)) continue;
            Mod mod = null;
            string full = Path.GetFullPath(Path.Combine(root, folder));
            if (full.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                mod = Read<Mod>(Path.Combine(full, "neoutils-update.json"));
            if (mod == null) mod = new Mod();
            if (String.IsNullOrWhiteSpace(mod.name)) mod.name = name;
            mod.registration = name;
            mod.path = folder;
            yield return mod;
        }
    }

    static Release Latest(string slug)
    {
        var request = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + slug + "/releases/latest");
        request.UserAgent = "NeoUtils/" + VersionLabel;
        request.Accept = "application/vnd.github+json";
        request.Timeout = request.ReadWriteTimeout = 2500;
        request.AllowAutoRedirect = false;
        using (var response = request.GetResponse())
        using (var input = response.GetResponseStream())
        using (var reader = new StreamReader(input))
        {
            var chars = new char[65537];
            int count = reader.ReadBlock(chars, 0, chars.Length);
            if (count == chars.Length) throw new InvalidDataException("Release response is too large.");
            return new JavaScriptSerializer().Deserialize<Release>(new string(chars, 0, count));
        }
    }

    static string RepositoryFromLink(string value)
    {
        string input = value.Trim();
        if(SafeRepository(input)) return input;
        Uri uri;
        if(!Uri.TryCreate(input,UriKind.Absolute,out uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !String.Equals(uri.Host,"github.com",StringComparison.OrdinalIgnoreCase) ||
            !uri.IsDefaultPort || uri.UserInfo.Length != 0) return null;
        var parts = uri.AbsolutePath.Trim('/').Split('/');
        if(parts.Length < 2 || (parts.Length > 2 && parts[2] != "releases")) return null;
        string slug = parts[0] + "/" + parts[1];
        if(slug.EndsWith(".git",StringComparison.OrdinalIgnoreCase)) slug = slug.Substring(0,slug.Length-4);
        return SafeRepository(slug) ? slug : null;
    }

    static bool MatchesRegistration(Mod link,Mod mod)
    {
        return link.registration == mod.registration && link.path == mod.path;
    }

    static List<Mod> UpdateRows(string root, Settings settings)
    {
        var neo = new Mod { name = "NeoUtils", registration = "", path = "",
            version = NeoUtilsUpdate.CurrentVersion(root) ?? VersionLabel, github = DefaultRepository };
        var mods = RegisteredMods(root).ToList();
        foreach (Mod mod in mods)
        {
            var link = (settings.modLinks ?? new List<Mod>()).FirstOrDefault(value => MatchesRegistration(value,mod));
            if(link == null) continue;
            if (mod.asset != null && String.Equals(mod.github, link.github, StringComparison.OrdinalIgnoreCase)) continue;
            mod.asset = null;
            mod.github = link.github;
            mod.version = link.version;
        }
        return new[] {neo}.Concat(mods).ToList();
    }

    static string StatusField(string key, string value)
    {
        return "&" + key + "=" + Uri.EscapeDataString(value ?? "");
    }

    static void WriteStatus(string root, List<Mod> mods, Settings settings)
    {
        string path = Path.Combine(root, "neoutils-status.txt");
        string temp = path + "." + Process.GetCurrentProcess().Id + ".tmp";
        var fields = new System.Text.StringBuilder("modCount=" + mods.Count);
        fields.Append(StatusField("autoCheck", settings.checkOnLaunch ? "1" : "0"));
        fields.Append(StatusField("autoInstall", settings.installAfterExit ? "1" : "0"));
        for (int i = 0; i < mods.Count; i++)
        {
            Mod mod = mods[i];
            fields.Append(StatusField("registration" + i, mod.registration));
            fields.Append(StatusField("path" + i, mod.path));
            fields.Append(StatusField("name" + i, mod.name));
            fields.Append(StatusField("installed" + i, mod.version));
            fields.Append(StatusField("latest" + i, mod.latest));
            fields.Append(StatusField("url" + i, mod.url));
            fields.Append(StatusField("status" + i, mod.status));
            fields.Append(StatusField("action" + i, mod.action));
        }
        File.WriteAllText(temp, fields.ToString());
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }

    static async Task<Release> Check(string root, Settings settings, ListView list)
    {
        var mods = UpdateRows(root, settings);
        var entries = new List<ListViewItem>();
        if (list != null) list.Items.Clear();
        foreach (Mod mod in mods)
        {
            mod.status = !SafeRepository(mod.github) || ParseVersion(mod.version) == null
                ? (mod.registration == "" ? "Set GitHub repository" : "No update metadata") : "Queued";
            var item = new ListViewItem(mod.name);
            item.SubItems.Add(mod.version ?? "");
            item.SubItems.Add(mod.status);
            entries.Add(item);
            if (list != null) list.Items.Add(item);
        }
        WriteStatus(root, mods, settings);
        var cache = new Dictionary<string, Release>(StringComparer.OrdinalIgnoreCase);
        Release upgrade = null;
        for (int i = 0; i < mods.Count; i++)
        {
            Mod mod = mods[i];
            if (mod.status != "Queued") continue;
            try
            {
                Release release;
                if (!cache.TryGetValue(mod.github, out release))
                {
                    string slug = mod.github;
                    release = await Task.Run(() => Latest(slug));
                    cache.Add(slug, release);
                }
                Version available = release == null ? null : ParseVersion(release.tag_name);
                if (available == null || release.draft || release.prerelease)
                    mod.status = "No comparable stable release";
                else
                {
                    mod.status = available > ParseVersion(mod.version) ? "Available: " + release.tag_name : "Up to date";
                    if(i == 0 && String.Equals(mod.github, DefaultRepository, StringComparison.OrdinalIgnoreCase)
                        && available > ParseVersion(mod.version)) upgrade = release;
                    if (available > ParseVersion(mod.version) && (i == 0
                        ? NeoUtilsUpdate.EngineAsset(release.tag_name, release.assets) != null
                        : ModAsset(mod, release) != null))
                    {
                        mod.action = ActionName(mod);
                        string helper = Path.Combine(root, "fscommand", mod.action + ".exe");
                        string launcher = Path.Combine(root,"NeoUtils-Launcher.exe");
                        if (!File.Exists(launcher)) launcher = Application.ExecutablePath;
                        if (!File.Exists(helper)) File.Copy(launcher, helper);
                        else if (!String.Equals(helper, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                        {
                            if ((File.GetAttributes(helper) & FileAttributes.ReparsePoint) != 0)
                                throw new IOException("Linked update helpers cannot be refreshed.");
                            byte[] latestHelper = File.ReadAllBytes(launcher);
                            if (NeoUtils.Hash(File.ReadAllBytes(helper)) != NeoUtils.Hash(latestHelper))
                            {
                                string stagedHelper = helper + "." + Guid.NewGuid().ToString("N") + ".tmp";
                                try { File.WriteAllBytes(stagedHelper,latestHelper); File.Replace(stagedHelper,helper,null); }
                                finally { if(File.Exists(stagedHelper)) File.Delete(stagedHelper); }
                            }
                        }
                    }
                    mod.latest = release.tag_name;
                    mod.url = "https://github.com/" + mod.github + "/releases/latest";
                }
            }
            catch (Exception error)
            {
                if (!(error is WebException || error is IOException || error is InvalidOperationException || error is ArgumentException)) throw;
                mod.status = "Check unavailable";
            }
            entries[i].SubItems[2].Text = mod.status;
            entries[i].Tag = mod.url;
            WriteStatus(root, mods, Read<Settings>(Path.Combine(root,"neoutils-launcher.json")) ?? settings);
        }
        return upgrade;
    }

    static string ActionName(Mod mod)
    {
        return "NeoUpdate" + NeoUtils.Hash(System.Text.Encoding.UTF8.GetBytes(
            mod.registration + "\n" + mod.path + "\n" + mod.github)).Substring(0, 12);
    }

    static bool IsNeoBulkStorage(Mod mod)
    {
        return String.Equals(mod.github, NeoBulkStorageUpdate.Repository, StringComparison.OrdinalIgnoreCase) &&
            String.Equals(mod.registration, "NeoBulk", StringComparison.Ordinal) &&
            String.Equals(mod.path.Replace('\\', '/').TrimEnd('/'), "Mods/NeoBulk", StringComparison.OrdinalIgnoreCase);
    }

    static NeoUtilsUpdate.Asset ModAsset(Mod mod, Release release)
    {
        if (IsNeoBulkStorage(mod) && Regex.IsMatch(release.tag_name ?? "", @"\Av[0-9]+\.[0-9]+\.[0-9]+\z"))
        {
            var full = NeoUtilsUpdate.FindAsset(mod.github, release.tag_name,
                "NeoBulk-" + release.tag_name.Substring(1) + "-Windows.zip", release.assets);
            if (full != null) return full;
            var bundle = NeoUtilsUpdate.FindAsset(mod.github, release.tag_name,
                "NeoBulk-" + release.tag_name.Substring(1) + "-Storage-Update.zip", release.assets);
            if (bundle != null) return bundle;
        }

        if (!Regex.IsMatch(mod.asset ?? "", @"\A[A-Za-z0-9_-]+\.(file|xml|png|txt)\z") ||
            !Regex.IsMatch(release.tag_name ?? "", @"\Av[0-9]+\.[0-9]+\.[0-9]+\z")) return null;
        return NeoUtilsUpdate.FindAsset(mod.github, release.tag_name, mod.asset, release.assets);
    }

    static string SafeModFolder(string root, string folder)
    {
        string full = Path.GetFullPath(Path.Combine(root, folder));
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Mod folder is outside this installation.");
        for (var dir = new DirectoryInfo(full); !String.Equals(dir.FullName.TrimEnd('\\'),
            root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); dir = dir.Parent)
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked mod folders cannot be updated.");
        return full;
    }

    static void ApplyMod(string root, Mod mod, Release release, NeoUtilsUpdate.Asset asset)
    {
        var folder = SafeModFolder(root, mod.path);
        var metadata = Path.Combine(folder, "neoutils-update.json");
        if (File.Exists(metadata) && (File.GetAttributes(metadata) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Linked mod metadata cannot be updated.");
        var current = Read<Mod>(metadata);
        if (current == null || current.github != mod.github || current.asset != mod.asset ||
            current.version != mod.version) throw new IOException("Mod metadata changed while the update was queued.");
        if (IsNeoBulkStorage(mod) && (asset.name.EndsWith("-Storage-Update.zip", StringComparison.Ordinal) ||
            asset.name.EndsWith("-Windows.zip", StringComparison.Ordinal)))
        {
            var engine = Read<NeoUtilsUpdate.Installation>(Path.Combine(root,"neoutils-install.json"));
            if (engine == null || ParseVersion(engine.version) < new Version(0,2,4) || engine.features == null ||
                !engine.features.Contains("crafting") || !engine.features.Contains("inventory"))
                throw new IOException("Install NeoUtils 0.2.4 with Crafting and Inventory first.");
            var bulkFields = Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(metadata));
            bulkFields["version"] = release.tag_name.Substring(1);
            bulkFields["asset"] = asset.name;
            var storageBackup = Path.Combine(root,"neoutils-update-backups",ActionName(mod)+"-"+Guid.NewGuid().ToString("N"));
            NeoBulkStorageUpdate.Apply(folder,storageBackup,NeoUtilsUpdate.Download(asset),Json.Serialize(bulkFields));
            return;
        }
        string target = Path.Combine(folder, asset.name);
        foreach (string file in new[] { metadata, target })
            if (File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked mod files cannot be updated.");
        byte[] data = NeoUtilsUpdate.Download(asset);
        var backup = Path.Combine(root, "neoutils-update-backups", ActionName(mod) + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(backup);
        var oldMetadata = Path.Combine(backup, "neoutils-update.json");
        File.Copy(metadata, oldMetadata);
        var fields = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(metadata));
        fields["version"] = release.tag_name.Substring(1);
        string staged = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
        string stagedMetadata = staged + ".json";
        string oldFile = Path.Combine(backup, asset.name);
        bool existed = File.Exists(target);
        try
        {
            File.WriteAllBytes(staged, data);
            File.WriteAllText(stagedMetadata, Json.Serialize(fields));
            if (existed) File.Replace(staged, target, oldFile);
            else File.Move(staged, target);
            try { File.Replace(stagedMetadata, metadata, null); }
            catch
            {
                if (existed) File.Replace(oldFile, target, null);
                else File.Delete(target);
                throw;
            }
        }
        finally
        {
            File.Delete(staged);
            File.Delete(stagedMetadata);
        }
    }

    static void ApplyQueued(string root, string command, Settings settings, bool automaticBulk = false)
    {
        var mods = UpdateRows(root, settings);
        var queued = new List<Tuple<Mod, Release, NeoUtilsUpdate.Asset>>();
        foreach (var mod in mods.Where(m => command == "NeoUtilsUpdateAll" || command == ActionName(m)))
        {
            if(automaticBulk && !IsNeoBulkStorage(mod)) continue;
            if (!SafeRepository(mod.github) || ParseVersion(mod.version) == null ||
                (mod.registration != "" && String.IsNullOrEmpty(mod.asset) && !IsNeoBulkStorage(mod))) continue;
            try
            {
                var release = Latest(mod.github);
                var next = release == null ? null : ParseVersion(release.tag_name);
                if (next == null || release.draft || release.prerelease || next <= ParseVersion(mod.version)) continue;
                var asset = mod.registration == "" ? NeoUtilsUpdate.EngineAsset(release.tag_name, release.assets)
                    : ModAsset(mod, release);
                if (asset == null) continue;
                queued.Add(Tuple.Create(mod, release, asset));
                mod.status = "Queued until exit";
            }
            catch (WebException) { mod.status = "Check unavailable"; }
        }
        if (queued.Count == 0) return;
        WriteStatus(root, mods, settings);
        if(queued.Any(item => ClaimFieldJournalUpgradeNotice(root,item.Item1,item.Item2.tag_name)))
            ShowFieldJournalUpgradeNotice();
        string game = Path.Combine(root, "NEOScavenger-NeoUtils.exe");
        while (NeoUtilsUpdate.GameRunning(game) || NeoUtilsUpdate.GameRunning(Path.Combine(root, "NEOScavenger.exe")))
            System.Threading.Thread.Sleep(1000);
        using (var gate = new System.Threading.Mutex(false, "NeoUtilsApplyModUpdate"))
        {
            try { gate.WaitOne(); } catch (System.Threading.AbandonedMutexException) {}
            try
            {
                foreach (var item in queued)
                {
                    var mod = item.Item1;
                    var release = item.Item2;
                    try
                    {
                        if (NeoUtilsUpdate.GameRunning(game) || NeoUtilsUpdate.GameRunning(Path.Combine(root, "NEOScavenger.exe")))
                            throw new IOException("Game reopened before the update could apply.");
                        if(automaticBulk && !(Read<Settings>(Path.Combine(root,"neoutils-launcher.json")) ?? new Settings()).installAfterExit)
                            return;
                        if (mod.registration == "") NeoUtilsUpdate.AfterGameExit(root, release.tag_name, release.assets, () => true);
                        else ApplyMod(root, mod, release, item.Item3);
                    }
                    catch (Exception error)
                    {
                        File.AppendAllText(Path.Combine(root, "neoutils-update.log"), mod.name + ": " + error.Message + Environment.NewLine);
                    }
                }
                Check(root, Read<Settings>(Path.Combine(root, "neoutils-launcher.json")) ?? settings, null).GetAwaiter().GetResult();
            }
            finally { gate.ReleaseMutex(); }
        }
    }

    internal static bool ClaimFieldJournalUpgradeNotice(string root, Mod mod, string targetTag)
    {
        if(mod == null || !IsNeoBulkStorage(mod) || mod.version != "0.2.0" || targetTag != "v0.2.1")
            return false;
        var engine = Read<NeoUtilsUpdate.Installation>(Path.Combine(root,"neoutils-install.json"));
        var version = engine == null ? null : ParseVersion(engine.version);
        if(version == null || version < new Version(0,2,5) ||
           engine.features == null || !engine.features.Contains("crafting") || !engine.features.Contains("inventory"))
            return false;
        var notice = Path.Combine(root,"neoutils-field-journal-notice-seen");
        try
        {
            using(var marker = new FileStream(notice,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {}
            return true;
        }
        catch(IOException)
        {
            if(File.Exists(notice)) return false;
            throw;
        }
    }

    static void ShowFieldJournalUpgradeNotice()
    {
        MessageBox.Show(
            "NeoUtils has updated the launcher. NeoBulk is a separate update, and the old launcher could not install its new package.\n\n" +
            "Close the game once more to apply NeoBulk. Reopen the game after the update finishes before continuing a Field Journal save.",
            "NeoUtils | Field Journal update",MessageBoxButtons.OK,MessageBoxIcon.Information,
            MessageBoxDefaultButton.Button1,MessageBoxOptions.DefaultDesktopOnly);
    }

    static void Background(string command)
    {
        string root = Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)).FullName
            + Path.DirectorySeparatorChar;
        var path = Path.Combine(root, "neoutils-launcher.json");
        if (command == "NeoUtilsUpdateAll" || command.StartsWith("NeoUpdate", StringComparison.Ordinal))
        {
            ApplyQueued(root, command, Read<Settings>(path) ?? new Settings());
            return;
        }
        Release upgrade = null;
        using (var gate = new System.Threading.Mutex(false, "NeoUtilsUpdateCheck"))
        {
            if (!gate.WaitOne(6000)) return;
            try
            {
                var settings = Read<Settings>(path) ?? new Settings();
                if (command == "NeoUtilsToggleCheck") settings.checkOnLaunch = !settings.checkOnLaunch;
                if (command == "NeoUtilsToggleInstall") settings.installAfterExit = !settings.installAfterExit;
                if (command == "NeoUtilsToggleCheck" || command == "NeoUtilsToggleInstall")
                    File.WriteAllText(path, Json.Serialize(settings));
                if (command == "NeoUtilsCheck" || command == "NeoUtilsStartup" && settings.checkOnLaunch)
                    upgrade = Check(root, settings, null).GetAwaiter().GetResult();
                else
                {
                    var mods = UpdateRows(root, settings);
                    foreach (Mod mod in mods) mod.status = "Not checked";
                    WriteStatus(root, mods, settings);
                }
            }
            finally { gate.ReleaseMutex(); }
        }
        if(upgrade == null && (command == "NeoUtilsCheck" ||
           command == "NeoUtilsStartup" && (Read<Settings>(path) ?? new Settings()).checkOnLaunch) &&
           (Read<Settings>(path) ?? new Settings()).installAfterExit)
        {
            var settings = Read<Settings>(path) ?? new Settings();
            ApplyQueued(root,"NeoUtilsUpdateAll",settings,true);
        }
        if (upgrade != null && (Read<Settings>(path) ?? new Settings()).installAfterExit)
            NeoUtilsUpdate.AfterGameExit(root, upgrade.tag_name, upgrade.assets, () => {
                var current = Read<Settings>(path);
                return current != null && current.installAfterExit;
            }, true);
    }

    [STAThread]
    static void Main(string[] args)
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        if(args.Length == 1 && args[0] == EngineUpgrade.FinishArgument)
        {
            EngineUpgrade.Finish(Application.ExecutablePath);
            return;
        }
        string command = Path.GetFileNameWithoutExtension(Application.ExecutablePath);
        if (command == "NeoUtilsCheck" || command == "NeoUtilsStartup" ||
            command == "NeoUtilsToggleCheck" || command == "NeoUtilsToggleInstall" ||
            command == "NeoUtilsUpdateAll" || Regex.IsMatch(command, @"\ANeoUpdate[a-f0-9]{12}\z"))
        {
            try { Background(command); }
            catch (Exception error)
            {
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "neoutils-check-error.txt"), error.Message);
            }
            return;
        }
        Application.EnableVisualStyles();
        var root = AppDomain.CurrentDomain.BaseDirectory;
        var path = Path.Combine(root, "neoutils-launcher.json");
        var settings = Read<Settings>(path) ?? new Settings();
        var form = new Form { Text = "NeoUtils " + (NeoUtilsUpdate.CurrentVersion(root) ?? VersionLabel), ClientSize = new Size(650, 455) };
        var label = new Label { Text = "Add mod GitHub link", Location = new Point(16, 14), AutoSize = true };
        var chooser = new ComboBox { Location = new Point(16, 39), Width = 225, DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = "name" };
        foreach(Mod mod in RegisteredMods(root)) chooser.Items.Add(mod);
        var repo = new TextBox { Location = new Point(250, 39), Width = 382 };
        var versionLabel = new Label { Text = "Installed version", Location = new Point(16, 71), AutoSize = true };
        var version = new TextBox { Location = new Point(126, 68), Width = 115 };
        var saveLink = new Button { Text = "Save link", Location = new Point(250, 67), Width = 110 };
        var clearLink = new Button { Text = "Use mod metadata", Location = new Point(369, 67), Width = 136 };
        var auto = new CheckBox { Text = "Check for updates on launch", AutoSize = true, Location = new Point(16, 103), Checked = settings.checkOnLaunch };
        var check = new Button { Text = "Check now", Location = new Point(16, 136), Width = 110 };
        var play = new Button { Text = "Play", Location = new Point(522, 136), Width = 110 };
        var list = new ListView { View = View.Details, FullRowSelect = true, Location = new Point(16, 172), Size = new Size(616, 251) };
        list.Columns.Add("Registered mod", 234);
        list.Columns.Add("Installed", 105);
        list.Columns.Add("GitHub update status", 260);
        var help = new Label { Text = "Double-click a checked mod to open its GitHub release page.", AutoSize = true, Location = new Point(16, 429) };
        form.Controls.AddRange(new Control[] { auto, repo, label, chooser, version, versionLabel, saveLink, clearLink, check, play, list, help });
        Action persist = () => {
            settings.installAfterExit = (Read<Settings>(path) ?? settings).installAfterExit;
            settings.checkOnLaunch = auto.Checked;
            File.WriteAllText(path, Json.Serialize(settings));
        };
        Func<Task> refresh = async () => {
            check.Enabled = false;
            try { await Check(root, settings, list); }
            catch (Exception error) { MessageBox.Show(form, error.Message, "NeoUtils"); }
            finally { check.Enabled = true; }
        };
        Action showSavedLinks = () => {
            var mods = UpdateRows(root, settings);
            list.Items.Clear();
            foreach(Mod mod in mods)
            {
                mod.status = "Not checked";
                var row = new ListViewItem(mod.name);
                row.SubItems.Add(mod.version ?? "");
                row.SubItems.Add(mod.status);
                list.Items.Add(row);
            }
            WriteStatus(root,mods,settings);
        };
        chooser.SelectedIndexChanged += delegate {
            var selected = chooser.SelectedItem as Mod;
            if(selected == null) return;
            var entry = UpdateRows(root,settings).Skip(1).First(mod => MatchesRegistration(mod,selected));
            repo.Text = entry.github ?? "";
            version.Text = entry.version ?? "";
        };
        if(chooser.Items.Count > 0) chooser.SelectedIndex = 0;
        saveLink.Click += delegate {
            var selected = chooser.SelectedItem as Mod;
            string slug = RepositoryFromLink(repo.Text);
            if(selected == null || slug == null || ParseVersion(version.Text.Trim()) == null)
            {
                MessageBox.Show(form,"Select a mod and enter a GitHub repository link and installed version.","NeoUtils");
                return;
            }
            if(settings.modLinks == null) settings.modLinks = new List<Mod>();
            settings.modLinks.RemoveAll(link => MatchesRegistration(link,selected));
            settings.modLinks.Add(new Mod {registration=selected.registration,path=selected.path,
                github=slug,version=version.Text.Trim()});
            persist();
            showSavedLinks();
        };
        clearLink.Click += delegate {
            var selected = chooser.SelectedItem as Mod;
            if(selected == null || settings.modLinks == null) return;
            settings.modLinks.RemoveAll(link => MatchesRegistration(link,selected));
            repo.Text = selected.github ?? "";
            version.Text = selected.version ?? "";
            persist();
            showSavedLinks();
        };
        check.Click += async delegate { persist(); await refresh(); };
        list.DoubleClick += delegate {
            if (list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is string)
                Process.Start((string)list.SelectedItems[0].Tag);
        };
        play.Click += async delegate {
            persist();
            string game = Path.Combine(root, "NEOScavenger-NeoUtils.exe");
            try { Process.Start(new ProcessStartInfo(game) { WorkingDirectory = root }); }
            catch (Exception error) { MessageBox.Show(form, error.Message, "NeoUtils"); return; }
            if (settings.checkOnLaunch && check.Enabled) await refresh();
        };
        form.FormClosing += delegate { persist(); };
        if (!settings.checkOnLaunch)
        {
            var mods = UpdateRows(root, settings);
            foreach (Mod mod in mods) mod.status = "Checking is off";
            WriteStatus(root, mods, settings);
        }
        form.Shown += async delegate {
            if (settings.checkOnLaunch) await refresh();
            else foreach (Mod mod in UpdateRows(root, settings))
            {
                var item = new ListViewItem(mod.name);
                item.SubItems.Add(mod.version ?? "");
                item.SubItems.Add("Checking is off");
                list.Items.Add(item);
            }
        };
        Application.Run(form);
    }
}

