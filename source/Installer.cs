using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal static class NeoUtils
{
    const string Final748Hash = "bdb753867d215da13aaca33fcedc6ac97458dae781d179642d232be92c75419f";
    const string Final748MovieHash = "9cb469ac9ef5371cd27c47b62109854b3724ca7a194536f9ea5247b59e91d18e";
    const string Final747Hash = "f671f359aca817844ded813f4b68a0cafc675d315599628af99af6e556c2715b";
    const string BaseHash = "fafee594c5426bfa148da657c11bd51abd6eb1be47c1da3657a9e101876a443e";
    // Full executable hashes are identification only. Delta operations refer to decoded movie bytes.
    const string Final747MovieHash = "3a368df213954f131463ebff9fb61d1a7240bdfcdeb3b745cd6bf9c8c1b183c1";
    const string BaseMovieHash = "50c8864aaa8bab58ad4ce73da7b67b6e6b055b4638904aa65a1995e812ad1fa4";
    const int MovieLimit = 128000000;
    const uint ProjectorMagic = 0xFA123456;
    const string VanillaHash = "fafe014a76c762819f800089fd8ba47cdd8fe04b21e9acec63e8407e9dabe980";
    const string OutputName = "NEOScavenger-NeoUtils.exe";
    static readonly string[] Features = {"crafting", "inventory", "saves"};

    public sealed class Manifest
    {
        public string format { get; set; }
        public string[] features { get; set; }
        public string base_swf_sha256 { get; set; }
        public string base_decoded_sha256 { get; set; }
        public string target_decoded_sha256 { get; set; }
        public int target_size { get; set; }
    }

    internal static string Hash(byte[] data)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }

    static byte[] ReadEntry(ZipArchive archive, string name)
    {
        using (var stream = archive.GetEntry(name).Open())
        using (var output = new MemoryStream())
        {
            stream.CopyTo(output);
            return output.ToArray();
        }
    }

    static byte[] DecodeMovie(byte[] compressed)
    {
        if (compressed.Length < 8 || compressed.Length > MovieLimit)
            throw new InvalidDataException("Invalid Flash movie size.");
        int expected = BitConverter.ToInt32(compressed, 4);
        if (expected < 8 || expected > MovieLimit)
            throw new InvalidDataException("Invalid decoded Flash movie size.");
        string signature = Encoding.ASCII.GetString(compressed, 0, 3);
        if (signature == "FWS")
        {
            if (compressed.Length != expected) throw new InvalidDataException("The game movie failed its length check.");
            return compressed;
        }
        if (signature != "CWS" || compressed.Length < 14)
            throw new InvalidDataException("Expected a standard FWS or CWS Flash movie.");
        using (var decoded = new MemoryStream())
        {
            decoded.Write(compressed, 0, 8);
            using (var payload = new MemoryStream(compressed, 10, compressed.Length - 14))
            using (var inflater = new DeflateStream(payload, CompressionMode.Decompress))
            {
                var buffer = new byte[65536];
                int count;
                while ((count = inflater.Read(buffer, 0, buffer.Length)) != 0)
                {
                    if (decoded.Length + count > expected)
                        throw new InvalidDataException("The game movie exceeds its declared length.");
                    decoded.Write(buffer, 0, count);
                }
            }
            var result = decoded.ToArray();
            result[0] = (byte)'F';
            if (result.Length != expected)
                throw new InvalidDataException("The game movie failed its length check.");
            return result;
        }
    }

    static byte[] ProjectorMovie(byte[] source, out int offset)
    {
        offset = 0;
        if (source.Length < 72 || source[0] != 'M' || source[1] != 'Z')
            throw new InvalidDataException("This is not a Windows executable.");
        int pe = BitConverter.ToInt32(source, 60);
        if (pe < 64 || pe > source.Length - 4 || BitConverter.ToUInt32(source, pe) != 0x00004550)
            throw new InvalidDataException("The Windows executable header is invalid.");
        int movieLength = BitConverter.ToInt32(source, source.Length - 4);
        if (BitConverter.ToUInt32(source, source.Length - 8) != ProjectorMagic ||
            movieLength < 8 || movieLength > MovieLimit || movieLength > source.Length - 8 - pe - 4)
            throw new InvalidDataException("No compatible Flash projector movie trailer was found.");
        offset = source.Length - 8 - movieLength;
        var movie = new byte[movieLength];
        Buffer.BlockCopy(source, offset, movie, 0, movieLength);
        return movie;
    }

    static byte[] EncodeMovie(byte[] movie)
    {
        using (var stream = new MemoryStream())
        {
            stream.WriteByte((byte)'C');
            stream.Write(movie, 1, 7);
            stream.WriteByte(0x78);
            stream.WriteByte(0x9c);
            using (var compressor = new DeflateStream(stream, CompressionLevel.Optimal, true))
                compressor.Write(movie, 8, movie.Length - 8);
            uint a = 1, b = 0;
            for (int i = 8; i < movie.Length; i++)
            {
                a = (a + movie[i]) % 65521;
                b = (b + a) % 65521;
            }
            uint adler = (b << 16) | a;
            for (int shift = 24; shift >= 0; shift -= 8)
                stream.WriteByte((byte)(adler >> shift));
            return stream.ToArray();
        }
    }

    static string IdentifyExecutable(string checksum)
    {
        if (checksum == Final748Hash) return "Recognized final NSE 7.4.8 executable.";
        if (checksum == Final747Hash) return "Recognized final NSE 7.4.7 executable.";
        if (checksum == BaseHash) return "Recognized earlier NSE 7.4.7 test executable.";
        if (checksum == VanillaHash) return "Known vanilla executable; NSE engine may be missing.";
        return "Unknown executable build; compatibility will be checked when installing.";
    }

    static string CheckGameFile(string path, out bool ready)
    {
        ready = false;
        if (!File.Exists(path)) return "Game file not found. Browse to the game executable.";
        if (String.Equals(Path.GetFileName(path), OutputName, StringComparison.OrdinalIgnoreCase))
            return "Select the original game executable, not the NeoUtils output. Use Mods & Updates for existing installations.";
        string checksum;
        using (var file = File.OpenRead(path))
        using (var sha = SHA256.Create())
            checksum = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
        string output = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), OutputName);
        ready = !File.Exists(output);
        string detail = IdentifyExecutable(checksum);
        if (!ready) detail = "A NeoUtils output already exists. Use Mods & Updates or move it aside first.";
        return detail + Environment.NewLine + "Executable SHA-256: " + checksum +
            Environment.NewLine + "Bytes: " + new FileInfo(path).Length;
    }

    internal static string PatchDirectory(byte[] source)
    {
        int offset;
        string movieHash;
        try { movieHash = Hash(DecodeMovie(ProjectorMovie(source, out offset))); }
        catch (Exception error)
        {
            if (!(error is InvalidDataException) && !(error is IOException)) throw;
            throw new InvalidDataException(error.Message + Environment.NewLine + "Executable SHA-256: " + Hash(source), error);
        }
        if (movieHash == Final748MovieHash) return "final748/";
        if (movieHash == Final747MovieHash) return "final747/";
        if (movieHash == BaseMovieHash) return "";
        throw new InvalidDataException("No supplied NeoUtils delta matches the decoded game engine. No game files changed." +
            Environment.NewLine + IdentifyExecutable(Hash(source)) +
            Environment.NewLine + "Executable SHA-256: " + Hash(source) +
            Environment.NewLine + "Decoded movie SHA-256: " + movieHash +
            Environment.NewLine + "Bytes: " + source.Length);
    }

    static byte[] Build(byte[] source, string[] features)
    {
        string resource = PatchDirectory(source) + String.Join("-", features) + ".nsdelta";
        using (var patch = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            return Build(source, features, patch);
    }

    internal static byte[] Build(byte[] source, string[] features, Stream patch)
    {
        if (patch == null) throw new InvalidDataException("This utility combination has no patch.");
        int offset;
        var baseMovie = ProjectorMovie(source, out offset);
        var decoded = DecodeMovie(baseMovie);
        var json = new JavaScriptSerializer();
        json.MaxJsonLength = 4000000;
        byte[] raw;
        using (var zip = new ZipArchive(patch, ZipArchiveMode.Read))
        {
            var meta = json.Deserialize<Manifest>(Encoding.UTF8.GetString(ReadEntry(zip, "manifest.json")));
            if (meta.format != "neo-scavenger-ui-delta-v1" || !meta.features.SequenceEqual(features) ||
                meta.base_decoded_sha256 != Hash(decoded) ||
                meta.target_size < 8 || meta.target_size > 128000000)
                throw new InvalidDataException("The engine patch does not match the selected build.");
            var operations = json.Deserialize<object[][]>(Encoding.UTF8.GetString(ReadEntry(zip, "operations.json")));
            var literals = ReadEntry(zip, "literals.bin");
            raw = new byte[meta.target_size];
            int position = 0;
            foreach (var op in operations)
            {
                if (op.Length != 3) throw new InvalidDataException("Invalid patch operation.");
                int start = (int)op[1], length = (int)op[2];
                string kind = (string)op[0];
                byte[] bytes = kind == "copy" ? decoded : kind == "literal" ? literals : null;
                if (bytes == null || length <= 0 || start < 0 || start > bytes.Length - length ||
                    position > raw.Length - length)
                    throw new InvalidDataException("Invalid patch range.");
                Buffer.BlockCopy(bytes, start, raw, position, length);
                position += length;
            }
            if (position != raw.Length || Hash(raw) != meta.target_decoded_sha256)
                throw new InvalidDataException("The reconstructed engine failed verification.");
        }
        byte[] movie = EncodeMovie(raw);
        using (var result = new MemoryStream())
        {
            result.Write(source, 0, offset);
            result.Write(movie, 0, movie.Length);
            result.Write(BitConverter.GetBytes(ProjectorMagic), 0, 4);
            result.Write(BitConverter.GetBytes(movie.Length), 0, 4);
            return result.ToArray();
        }
    }

    static string RelativeFlashPath(string exe)
    {
        return exe.Substring(Path.GetPathRoot(exe).Length);
    }

    static string[] FindSaves(string source)
    {
        var flash = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Macromedia", "Flash Player", "#SharedObjects");
        if (!Directory.Exists(flash)) return new string[0];
        return Directory.GetDirectories(flash)
            .Select(bucket => Path.Combine(bucket, "localhost", RelativeFlashPath(source), "nsSGv1.sol"))
            .Where(File.Exists).ToArray();
    }

    static string SaveDestination(string sourceSave, string source, string destination)
    {
        string sourceTail = RelativeFlashPath(source);
        string folder = Path.GetDirectoryName(sourceSave);
        if (!folder.EndsWith(sourceTail, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The source save is outside the selected game's Flash save slot.");
        return Path.Combine(folder.Substring(0, folder.Length - sourceTail.Length),
            RelativeFlashPath(destination), "nsSGv1.sol");
    }

    static byte[] ReadSave(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        if (data.Length < 28 || data[0] != 0 || data[1] != 0xbf ||
            Encoding.ASCII.GetString(data, 6, 4) != "TCSO")
            throw new InvalidDataException("The source save is not a valid Flash save.");
        uint length = ((uint)data[2] << 24) | ((uint)data[3] << 16) | ((uint)data[4] << 8) | data[5];
        if (length != data.Length - 6)
            throw new InvalidDataException("The save length check failed.");
        return data;
    }

    static string Install(string source, string[] features, bool migrate)
    {
        bool ready;
        string diagnosis = CheckGameFile(source, out ready);
        if (!ready) throw new InvalidDataException(diagnosis);
        string destination = Path.Combine(Path.GetDirectoryName(source), OutputName);
        if (File.Exists(destination))
            throw new IOException(OutputName + " already exists. Move it aside before installing.");
        byte[] save = null;
        string savePath = null;
        if (migrate)
        {
            var candidates = FindSaves(source);
            if (candidates.Length != 1)
                throw new IOException(candidates.Length == 0 ? "No save was found for this game executable." :
                    "Multiple Flash save slots were found. Copy the intended save manually.");
            savePath = SaveDestination(candidates[0], source, destination);
            if (File.Exists(savePath)) throw new IOException("The NeoUtils save slot already contains a save.");
            save = ReadSave(candidates[0]);
        }
        byte[] result = Build(File.ReadAllBytes(source), features);
        string root = Path.GetDirectoryName(source);
        string helper = Path.Combine(root, "fscommand");
        var launcherFiles = new[] {Path.Combine(root, "NeoUtils-Launcher.exe"),
            Path.Combine(helper, "NeoUtilsStartup.exe"), Path.Combine(helper, "NeoUtilsCheck.exe"),
            Path.Combine(helper, "NeoUtilsUpdateAll.exe"), Path.Combine(helper, "NeoUtilsToggleCheck.exe"), Path.Combine(helper, "NeoUtilsToggleInstall.exe")};
        if (launcherFiles.Any(File.Exists))
            throw new IOException("A NeoUtils launcher or helper already exists. Move the old launcher and NeoUtils helpers aside first.");
        byte[] launcher;
        using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("NeoUtils-Launcher.exe"))
        using (var output = new MemoryStream())
        {
            resource.CopyTo(output);
            launcher = output.ToArray();
        }
        var installedHelpers = new System.Collections.Generic.List<string>();
        string stagedExe = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        string stagedSave = null;
        try
        {
            File.WriteAllBytes(stagedExe, result);
            if (save != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(savePath));
                stagedSave = savePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllBytes(stagedSave, save);
            }
            Directory.CreateDirectory(helper);
            foreach (string file in launcherFiles)
            {
                using (var output = new FileStream(file, FileMode.CreateNew))
                {
                    installedHelpers.Add(file);
                    output.Write(launcher, 0, launcher.Length);
                }
            }
            File.Move(stagedExe, destination);
            string manifestPath = Path.Combine(root, "neoutils-install.json");
            try
            {
                new NeoUtilsUpdate.Installation {version = "0.2.13", features = features,
                    source_exe = Path.GetFileName(source), sha256 = Hash(result)}.Write(manifestPath);
            }
            catch { File.Delete(destination); throw; }
            if (stagedSave != null)
            {
                try { File.Move(stagedSave, savePath); }
                catch { File.Delete(destination); throw; }
            }
        }
        catch
        {
            foreach (string file in installedHelpers) File.Delete(file);
            throw;
        }
        finally
        {
            if (File.Exists(stagedExe)) File.Delete(stagedExe);
            if (stagedSave != null && File.Exists(stagedSave)) File.Delete(stagedSave);
        }
        return destination;
    }

    static readonly Color Slate = Color.FromArgb(37, 43, 40);
    static readonly Color Ink = Color.FromArgb(227, 229, 212);
    static readonly Color Accent = Color.FromArgb(198, 173, 112);

    static Label Caption(string text, int x, int y, int width, int height)
    {
        return new Label { Text = text, Location = new Point(x,y), Size = new Size(width,height), ForeColor = Ink };
    }

    static Button ActionButton(string text, int x, int y, int width)
    {
        var button = new Button { Text = text, Location = new Point(x,y), Size = new Size(width,35),
            ForeColor = Ink, BackColor = Color.FromArgb(62,69,64), FlatStyle = FlatStyle.Flat };
        button.FlatAppearance.BorderColor = Accent;
        return button;
    }

    static Form Window()
    {
        var form = new Form { Text = "NeoUtils Installer", ClientSize = new Size(620,420),
            BackColor = Slate, ForeColor = Ink, Font = new Font("Consolas",10),
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false,
            StartPosition = FormStartPosition.CenterScreen };
        var title = Caption("NEOUTILS", 23,17,570,43);
        title.Font = new Font("Consolas",25,FontStyle.Bold);
        title.ForeColor = Accent;
        form.Controls.Add(title);
        form.Controls.Add(Caption("Optional engine utilities for NSE 7.4.7 / 7.4.8",25,65,575,26));
        var path = new TextBox { Location = new Point(25,99), Size = new Size(455,30),
            BackColor = Color.FromArgb(19,24,21), ForeColor = Ink, ReadOnly = true };
        form.Controls.Add(path);
        var browse = ActionButton("Browse",493,93,103);
        form.Controls.Add(browse);
        string[] labels = {"Crafting   Search, batches and ingredient controls",
                           "Inventory  Sorting and split by condition",
                           "Save tools Manage Saves and snapshots"};
        var boxes = new CheckBox[3];
        for (int i = 0; i < boxes.Length; i++)
        {
            boxes[i] = new CheckBox { Text = labels[i], Checked = true,
                Location = new Point(25,145 + i * 29), Size = new Size(570,26), ForeColor = Ink };
            form.Controls.Add(boxes[i]);
        }
        var migrate = new CheckBox { Text = "Copy save into NeoUtils slot?", ForeColor = Ink,
            Location = new Point(25,246), Size = new Size(570,26) };
        form.Controls.Add(migrate);
        form.Controls.Add(Caption("Same NSE version and mod order only; no cross-version migration.", 45,278,550,25));
        var status = Caption("Select a game executable to check compatibility.",25,331,415,65);
        form.Controls.Add(status);
        var install = ActionButton("Install",458,334,138);
        form.Controls.Add(install);
        install.Enabled = false;
        Action checkSelection = delegate {
            bool ready = false;
            string report;
            try { report = CheckGameFile(path.Text, out ready); }
            catch (Exception error) { report = "Could not read the selected file. " + error.Message; }
            install.Enabled = ready;
            status.Text = report.Split(new[] { Environment.NewLine }, StringSplitOptions.None)[0];
            if (!ready) MessageBox.Show(form,report,"NeoUtils installation check",MessageBoxButtons.OK,MessageBoxIcon.Information);
        };
        browse.Click += delegate {
            using (var dialog = new OpenFileDialog { Filter = "NEO Scavenger|NEOScavenger.exe|Executables|*.exe",
                FileName = "NEOScavenger.exe", CheckFileExists = true })
                if (dialog.ShowDialog(form) == DialogResult.OK) { path.Text = dialog.FileName; checkSelection(); }
        };
        install.Click += async delegate {
            var selected = Features.Where((feature, index) => boxes[index].Checked).ToArray();
            if (path.Text.Length == 0 || selected.Length == 0)
            {
                status.Text = "Select the game executable and at least one feature.";
                return;
            }
            string source = path.Text;
            bool copy = migrate.Checked;
            if (copy && MessageBox.Show(form, "Only copy a save created with this exact NSE version and mod order. NeoUtils does not convert 7.4.7 saves to 7.4.8. Continue?", "Verify save compatibility", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            install.Enabled = browse.Enabled = false;
            migrate.Enabled = false;
            foreach (var box in boxes) box.Enabled = false;
            status.Text = "Verifying and building NeoUtils…";
            try
            {
                await System.Threading.Tasks.Task.Run(() => Install(source, selected, copy));
                status.Text = "Installed. Launch " + OutputName + " from the game folder.";
            }
            catch (Exception error)
            {
                status.Text = error.Message;
                MessageBox.Show(form,error.Message,"NeoUtils",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                install.Enabled = browse.Enabled = migrate.Enabled = true;
                foreach (var box in boxes) box.Enabled = true;
            }
        };
        return form;
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--diagnose")
        {
            try {
                bool ready;
                Console.WriteLine(CheckGameFile(args[1],out ready));
                return ready ? 0 : 1;
            } catch (Exception error) { Console.Error.WriteLine(error.Message); return 1; }
        }
        if (args.Length == 2 && args[0] == "--install-all")
        {
            try
            {
                Install(Path.GetFullPath(args[1]), Features, false);
                return 0;
            }
            catch (Exception error)
            {
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[1])),
                    "NeoUtils-setup-error.txt"), error.Message);
                return 1;
            }
        }
        if (args.Length == 2 && args[0] == "--verify")
        {
            var source = File.ReadAllBytes(args[1]);
            for (int mask = 1; mask <= 7; mask++)
            {
                var features = Features.Where((name, index) => (mask & (1 << index)) != 0).ToArray();
                var result = Build(source, features);
                int size = BitConverter.ToInt32(result, result.Length - 4);
                var movie = new byte[size];
                Buffer.BlockCopy(result, result.Length - 8 - size, movie, 0, size);
                DecodeMovie(movie);
            }
            return 0;
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(Window());
        return 0;
    }
}
