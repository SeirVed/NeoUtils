using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Web.Script.Serialization;

internal static class NeoBulkStorageUpdate
{
    internal const string Repository = "SeirVed/NeoBulk";
    static readonly string[] Catalogs = {"neogame.xml", "getimages.php"};
    static readonly string[] Sprites = {"NeoRecipePacket", "NeoFieldBinder", "NeoCardBinder", "NeoCardBinderFull"};
    static readonly string[] Targets = Catalogs.Concat(Sprites.SelectMany(n => new[] {
        "img/" + n + ".png", "img/x2_" + n + ".png"
    })).ToArray();

    static void RequireOrdinary(string path)
    {
        if ((File.Exists(path) || Directory.Exists(path)) &&
            (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Linked NeoBulk files cannot be updated.");
    }

    public sealed class FieldJournalUpgrade
    {
        public Dictionary<string,string> @base { get; set; }
        public FieldJournalNsePatch[] nse { get; set; }
    }

    public sealed class FieldJournalNsePatch
    {
        public string path { get; set; }
        public FieldJournalNseEdit[] edits { get; set; }
    }

    public sealed class FieldJournalNseEdit
    {
        public string table { get; set; }
        public string key { get; set; }
        public string id { get; set; }
        public string column { get; set; }
        public string before { get; set; }
        public string after { get; set; }
    }

    static byte[] ReadEntry(ZipArchive zip,string name)
    {
        var entries = zip.Entries.Where(entry => entry.FullName == name).ToArray();
        if(entries.Length != 1 || entries[0].Length <= 0 || entries[0].Length > 4 * 1024 * 1024)
            throw new InvalidDataException("Missing or oversized NeoBulk file: " + name);
        using(var stream = entries[0].Open())
        using(var output = new MemoryStream())
        {
            var buffer = new byte[8192];
            int count;
            while((count = stream.Read(buffer,0,buffer.Length)) > 0)
            {
                if(output.Length + count > entries[0].Length) throw new InvalidDataException("Invalid NeoBulk file length.");
                output.Write(buffer,0,count);
            }
            if(output.Length != entries[0].Length) throw new InvalidDataException("Incomplete NeoBulk file.");
            return output.ToArray();
        }
    }

    static void ApplyPublished(string folder,string backup,ZipArchive zip,string metadataJson)
    {
        const string prefix = "Mods/NeoBulk/";
        const string overridePath = "Mods/NeoScavExtended/NSEoverride/data/itemtypes.xml";
        var root = Directory.GetParent(folder).Parent.FullName;
        var serializer = new JavaScriptSerializer();
        var plan = serializer.Deserialize<FieldJournalUpgrade>(System.Text.Encoding.UTF8.GetString(
            ReadEntry(zip,"upgrade/tools-023.json")));
        if(plan == null || plan.@base == null || plan.@base.Count != Catalogs.Length || plan.nse == null ||
            plan.nse.Length != 1 || plan.nse[0].path != overridePath || plan.nse[0].edits == null ||
            plan.nse[0].edits.Length != 1)
            throw new InvalidDataException("Unsupported Field Journal upgrade.");
        RequireOrdinary(Path.Combine(folder,"img"));
        foreach(var name in Catalogs)
        {
            string expected;
            string path = Path.Combine(folder,name);
            RequireOrdinary(path);
            if(!File.Exists(path) || !plan.@base.TryGetValue(name,out expected) ||
               NeoUtils.Hash(File.ReadAllBytes(path)) != expected ||
               expected != (name == "neogame.xml" ? "e2aeecb154bd841821bae19d5223de71befa0f2d6b63034b55f39d1ffb3da8f4" : "7d741f3ad159c1a109ec57ad37231e437ab81e938da1dbe2a26fba1afbd569b7"))
                throw new InvalidDataException("NeoBulk catalog differs from the published v0.2.2 base.");
        }
        var files = new Dictionary<string,byte[]>(StringComparer.Ordinal);
        foreach(var name in Catalogs) files.Add(prefix+name,ReadEntry(zip,prefix+name));
        var index = System.Text.Encoding.UTF8.GetString(files[prefix+"getimages.php"]);
        var images = Regex.Matches(index,@"strImageURL[0-9]+=([A-Za-z0-9_-]+[.]png)(?=[&\r\n]|$)")
            .Cast<Match>().Select(match=>match.Groups[1].Value).ToArray();
        var countMatch = Regex.Match(index,@"\AnRows=([0-9]+)");
        int expectedCount;
        if(!countMatch.Success || !Int32.TryParse(countMatch.Groups[1].Value,out expectedCount) ||
            images.Length != expectedCount || images.Length > 200 ||
            images.Distinct(StringComparer.OrdinalIgnoreCase).Count() != images.Length)
            throw new InvalidDataException("Invalid NeoBulk image index.");
        long size = 0;
        foreach(var image in images)
        {
            string name = prefix + "img/" + image;
            byte[] data = ReadEntry(zip,name);
            size += data.Length;
            if(size > 8*1024*1024 || data.Length < 8 || data[0] != 137 || data[1] != 80 ||
                data[2] != 78 || data[3] != 71) throw new InvalidDataException("Invalid NeoBulk image.");
            files.Add(name,data);
        }
        // Validate all four saw markers before staging either NSE document.
        bool test = NeoUtils.PatchDirectory(File.ReadAllBytes(NeoUtilsUpdate.BaselinePath(root))) == "";
        foreach(string relative in new[] {overridePath,"Mods/NeoScavExtended/NSExtended/neogame.xml"})
        {
            string nseFile = Path.Combine(root,relative);
            for(var directory=new DirectoryInfo(Path.GetDirectoryName(nseFile)); directory!=null &&
                directory.FullName!=root; directory=directory.Parent) RequireOrdinary(directory.FullName);
            RequireOrdinary(nseFile);
            var xml=new XmlDocument { PreserveWhitespace=true, XmlResolver=null };
            using(var reader=XmlReader.Create(nseFile,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit }))
                xml.Load(reader);
            var ids = relative == overridePath ? new[] {"90"} :
                (test ? new[] {"215","341","343"} : new[] {"200","322","324"});
            foreach(string id in ids)
            {
                var nodes=xml.SelectNodes("//table[@name='itemtypes'][column[@name='id' and text()='"+id+"']]/column[@name='vProperties']");
                if(nodes.Count!=1 || !nodes[0].InnerText.EndsWith(",NeoBulk:13",StringComparison.Ordinal))
                    throw new InvalidDataException("Unexpected sawing tool properties for item "+id+".");
                nodes[0].InnerText+=",NeoBulk:24";
            }
            if(relative != overridePath)
            {
                string statePath = Path.Combine(root,"neoutils-install.json");
                if(File.Exists(statePath))
                {
                    var install = serializer.Deserialize<NeoUtilsUpdate.Installation>(File.ReadAllText(statePath));
                    if(install != null && install.features != null && install.features.Contains("inventory"))
                    {
                        foreach(string id in (test ? new[]{"15","99","295"} : new[]{"13","84","276"}))
                        {
                            var slots=xml.SelectNodes("//table[@name='itemtypes'][column[@name='id' and text()='"+id+"']]/column[@name='vEquipSlots']");
                            if(slots.Count!=1 || slots[0].InnerText!="")
                                throw new InvalidDataException("Unexpected storage slots for item "+id+".");
                            slots[0].InnerText="207=0=0";
                        }
                    }
                }
            }
            using(var output=new MemoryStream())
            {
                xml.Save(output);
                files.Add(relative,output.ToArray());
            }
        }

        files.Add(prefix+"neoutils-update.json",System.Text.Encoding.UTF8.GetBytes(metadataJson));
        Commit(root,backup,files,files.Keys.ToArray());
    }

    // NeoBulk 0.2.4 is an installer-compatibility release; the mod data is identical to 0.2.3.
    // Update only its displayed release metadata if both catalogs prove that the installed data is unchanged.
    static bool Apply024Metadata(string folder, string backup, ZipArchive zip, string metadataJson)
    {
        const string metadata = "neoutils-update.json";
        const string prefix = "Mods/NeoBulk/";
        var serializer = new JavaScriptSerializer();
        string path = Path.Combine(folder, metadata);
        RequireOrdinary(folder);
        RequireOrdinary(path);
        if (!File.Exists(path)) return false;
        var installed = serializer.Deserialize<Dictionary<string,object>>(File.ReadAllText(path));
        var desired = serializer.Deserialize<Dictionary<string,object>>(metadataJson);
        object installedVersion, desiredVersion;
        if (installed == null || desired == null ||
            !installed.TryGetValue("version", out installedVersion) || !desired.TryGetValue("version", out desiredVersion) ||
            Convert.ToString(installedVersion) != "0.2.3" || Convert.ToString(desiredVersion) != "0.2.4")
            return false;
        var packaged = serializer.Deserialize<Dictionary<string,object>>(System.Text.Encoding.UTF8.GetString(
            ReadEntry(zip, prefix + metadata)));
        if (packaged == null || !packaged.ContainsKey("version") || Convert.ToString(packaged["version"]) != "0.2.4" ||
            !packaged.ContainsKey("github") || Convert.ToString(packaged["github"]) != Repository)
            throw new InvalidDataException("Invalid NeoBulk 0.2.4 metadata.");
        foreach (string name in Catalogs)
        {
            string catalog = Path.Combine(folder,name);
            RequireOrdinary(catalog);
            string expected = name == "neogame.xml" ?
                "4650bb5d1c83a251bbaf54392136c5a08cc4867e474e67743376ab3a2a148784" :
                "7d741f3ad159c1a109ec57ad37231e437ab81e938da1dbe2a26fba1afbd569b7";
            if (!File.Exists(catalog) || NeoUtils.Hash(File.ReadAllBytes(catalog)) != expected ||
                NeoUtils.Hash(ReadEntry(zip,prefix+name)) != expected)
                throw new InvalidDataException("NeoBulk catalog differs from the published v0.2.3 base.");
        }
        var files = new Dictionary<string,byte[]> { {metadata, System.Text.Encoding.UTF8.GetBytes(metadataJson)} };
        Commit(folder,backup,files,new[]{metadata});
        return true;
    }

    internal static void Apply(string folder, string backup, byte[] package, string metadataJson)
    {
        using (var full = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read))
        {
            if (Apply024Metadata(folder,backup,full,metadataJson)) return;
            if(full.GetEntry("upgrade/tools-023.json") != null)
            {
                ApplyPublished(folder,backup,full,metadataJson);
                return;
            }
            var incremental = full.GetEntry("upgrade/Storage-Update.zip");
            if (incremental != null)
            {
                if (incremental.Length <= 0 || incremental.Length > 4 * 1024 * 1024)
                    throw new InvalidDataException("Invalid NeoBulk upgrade payload size.");
                using (var input = incremental.Open())
                using (var data = new MemoryStream())
                {
                    input.CopyTo(data);
                    if (data.Length != incremental.Length)
                        throw new InvalidDataException("Invalid NeoBulk upgrade payload.");
                    package = data.ToArray();
                }
            }
        }
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        Dictionary<string, string> baseHashes;
        using (var zip = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read))
        {
            var allowed = Targets.Concat(new[] {"base.json"}).OrderBy(n => n, StringComparer.Ordinal);
            if (!zip.Entries.Select(e => e.FullName).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(allowed))
                throw new InvalidDataException("Unexpected NeoBulk package entries.");
            long total = 0;
            foreach (var entry in zip.Entries)
            {
                total += entry.Length;
                if (entry.Length <= 0 || total > 4 * 1024 * 1024)
                    throw new InvalidDataException("NeoBulk package exceeds the limit.");
                using (var data = new MemoryStream())
                using (var input = entry.Open())
                {
                    byte[] buffer = new byte[8192];
                    int count;
                    while ((count = input.Read(buffer,0,buffer.Length)) > 0)
                    {
                        if (data.Length + count > entry.Length) throw new InvalidDataException("Invalid NeoBulk entry size.");
                        data.Write(buffer,0,count);
                    }
                    if (data.Length != entry.Length) throw new InvalidDataException("Invalid NeoBulk entry size.");
                    files.Add(entry.FullName, data.ToArray());
                }
            }
            baseHashes = new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(
                System.Text.Encoding.UTF8.GetString(files["base.json"]));
        }
        var img = Path.Combine(folder, "img");
        RequireOrdinary(img);
        if (!Directory.Exists(img) || baseHashes == null || baseHashes.Count != Catalogs.Length)
            throw new InvalidDataException("Install the full supported NeoBulk base before updating.");
        foreach (var name in Catalogs)
        {
            string path = Path.Combine(folder, name);
            string expected;
            RequireOrdinary(path);
            if (!File.Exists(path) || !baseHashes.TryGetValue(name, out expected) ||
                NeoUtils.Hash(File.ReadAllBytes(path)) != expected)
                throw new InvalidDataException("NeoBulk base files differ. The update was not applied.");
        }
        const string metadata = "neoutils-update.json";
        files.Add(metadata, System.Text.Encoding.UTF8.GetBytes(metadataJson));
        Commit(folder,backup,files,Targets.Concat(new[] {metadata}).ToArray());
    }

    static void Commit(string folder,string backup,Dictionary<string,byte[]> files,string[] paths)
    {
        foreach (string name in paths) RequireOrdinary(Path.Combine(folder, name));
        Directory.CreateDirectory(backup);
        var replaced = new List<string>();
        var originallyPresent = new HashSet<string>();
        try
        {
            foreach (string name in paths)
            {
                string target = Path.Combine(folder, name);
                string saved = Path.Combine(backup, name);
                string staged = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllBytes(staged, files[name]);
                    if (File.Exists(target))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(saved));
                        File.Replace(staged, target, saved);
                        originallyPresent.Add(name);
                    }
                    else File.Move(staged, target);
                    replaced.Add(name);
                }
                finally { if (File.Exists(staged)) File.Delete(staged); }
            }
        }
        catch
        {
            replaced.Reverse();
            foreach (string name in replaced)
            {
                string target = Path.Combine(folder, name);
                if (originallyPresent.Contains(name))
                {
                    string restore = target + "." + Guid.NewGuid().ToString("N") + ".restore";
                    File.Copy(Path.Combine(backup, name), restore);
                    File.Replace(restore, target, null);
                }
                else File.Delete(target);
            }
            throw;
        }
    }
}
