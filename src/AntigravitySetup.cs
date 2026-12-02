using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;

namespace QuotaDesk
{
    internal sealed class AntigravitySetup
    {
        internal const string HelperName = "QuotaDesk.StatusLine.exe";
        public readonly string Folder, SettingsPath;
        public AntigravitySetup(string dataFolder, string settingsPath)
        {
            Folder = Path.Combine(dataFolder, "Antigravity"); SettingsPath = settingsPath;
        }

        public static string DefaultSettings()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "antigravity-cli", "settings.json");
        }

        internal static string LegacyCommand(string id)
        {
            const string helper = "\"%LOCALAPPDATA%\\QuotaDesk\\Antigravity\\QuotaDesk.StatusLine.exe\"";
            return "if exist " + helper + " " + helper + " " + id;
        }

        internal string Command(string id)
        {
            // Some cmd /c callers escape interior quotes using Windows argv rules. CMD treats
            // those backslashes literally. Keep both command forms free of double quotes.
            AntigravityFeed.Cache(Folder, id);
            if (Folder.StartsWith(@"\\", StringComparison.Ordinal) || Folder.IndexOfAny(new[] { '%', '!', '^', '"', '\r', '\n' }) >= 0)
            {
                // Encode only the path. CMD cannot expand characters in the profile name, and
                // folder redirection is preserved without relying on the CLI's environment.
                string path = Convert.ToBase64String(Encoding.Unicode.GetBytes(Path.Combine(Folder, HelperName)));
                return @"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe -NoLogo -NoProfile -NonInteractive -Command " +
                    "$p=[Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('" + path + "')); " +
                    "$null=[Reflection.Assembly]::LoadFrom($p); exit [QuotaDesk.StatusLine]::Run('" + id + "')";
            }
            // CD /D accepts unquoted paths with spaces. Anchor the executable to that directory.
            string dir = Folder.Replace("&", "^&").Replace("(", "^(").Replace(")", "^)").Replace("|", "^|")
                .Replace("<", "^<").Replace(">", "^>");
            return "cd /d " + dir + " && .\\" + HelperName + " " + id;
        }

        private void InstallHelper()
        {
            byte[] binary;
            using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("QuotaDesk.StatusLine.exe"))
            {
                if (input == null) throw new InvalidDataException("安裝包缺少 CLI 接收程式。");
                binary = LocalFiles.Read(input);
            }
            var file = Path.Combine(Folder, HelperName);
            byte[] installed = LocalFiles.Read(file);
            if (installed == null || !binary.SequenceEqual(installed)) LocalFiles.Write(file, stream => stream.Write(binary, 0, binary.Length));
        }

        private sealed class Settings
        {
            private readonly string path;
            private readonly byte[] original;
            private readonly XmlElement root;
            public XmlElement Status { get { return root["statusLine"]; } }

            public Settings(string path)
            {
                this.path = path; original = LocalFiles.Read(path);
                root = LocalFiles.Object(original ?? Encoding.UTF8.GetBytes("{}"));
                if (root.GetElementsByTagName("statusLine").Cast<XmlElement>().Count(n => n.ParentNode == root) > 1)
                    throw new InvalidDataException("CLI 設定含多個 statusLine。");
            }

            public string CommandText
            {
                get { return Status == null || Status["command"] == null ? null : Status["command"].InnerText; }
            }

            public bool Enabled
            {
                get
                {
                    if (Status == null) return false;
                    var enabled = Status["enabled"]; var type = Status["type"];
                    return (enabled == null || enabled.InnerText == "true") && (type == null || type.InnerText == "command");
                }
            }

            public void Install(string command)
            {
                var status = root.OwnerDocument.CreateElement("statusLine");
                status.SetAttribute("type", "object");
                Add(status, "type", "string", "command"); Add(status, "command", "string", command);
                Add(status, "stack_with_default", "boolean", "true"); Add(status, "enabled", "boolean", "true");
                Set(status);
            }

            private static void Add(XmlElement parent, string key, string type, string value)
            {
                var element = parent.OwnerDocument.CreateElement(key); element.SetAttribute("type", type);
                element.InnerText = value; parent.AppendChild(element);
            }

            public void Restore(string previous)
            {
                XmlElement status = null;
                if (previous != null)
                {
                    var doc = new XmlDocument { XmlResolver = null };
                    using (var input = XmlReader.Create(new StringReader(previous), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                        doc.Load(input);
                    if (doc.DocumentElement == null || doc.DocumentElement.Name != "statusLine") throw new InvalidDataException("原狀態列備份無法讀取。");
                    status = (XmlElement)root.OwnerDocument.ImportNode(doc.DocumentElement, true);
                }
                Set(status);
            }

            private void Set(XmlElement status)
            {
                var old = Status;
                if (old == null) { if (status != null) root.AppendChild(status); }
                else if (status == null) root.RemoveChild(old); else root.ReplaceChild(status, old);
            }

            public void Save()
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        using (var json = JsonReaderWriterFactory.CreateJsonWriter(file, Encoding.UTF8, false, true, "  ")) root.WriteTo(json);
                        file.Flush(true);
                    }
                    if (original == null) { File.Move(temp, path); return; }
                    // Refuse to replace a version another writer has edited since it was read.
                    using (var current = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                    {
                        if (!original.SequenceEqual(LocalFiles.Read(current))) throw new IOException("CLI 設定已變更，請再試一次。");
                        File.Replace(temp, path, null);
                    }
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
        }

        public AntigravityConnection Current() { return AntigravityFeed.Connection(Folder); }
        public bool IsActive(AntigravityConnection connection)
        {
            if (connection == null || !File.Exists(Path.Combine(Folder, HelperName))) return false;
            var settings = new Settings(SettingsPath);
            return settings.Enabled && settings.CommandText == Command(connection.Id);
        }

        private bool Owned(Settings settings, AntigravityConnection c)
        {
            return c != null && (settings.CommandText == Command(c.Id) || settings.CommandText == LegacyCommand(c.Id));
        }

        public void UpgradeLegacy()
        {
            if (Current() == null) return;
            using (LocalFiles.Lock(Folder))
            {
                var connection = Current(); var settings = new Settings(SettingsPath);
                if (!settings.Enabled || !Owned(settings, connection)) return;
                bool legacy = settings.CommandText == LegacyCommand(connection.Id);
                if (!legacy && !File.Exists(Path.Combine(Folder, HelperName))) return;
                InstallHelper();
                if (!legacy) return;
                // Keep the connection, saved quota, original status line backup and user's display options.
                settings.Status["command"].InnerText = Command(connection.Id); settings.Save();
            }
        }

        public void Enable()
        {
            using (LocalFiles.Lock(Folder))
            {
                var old = Current(); var settings = new Settings(SettingsPath);
                InstallHelper();
                if (old != null && settings.Enabled && settings.CommandText == Command(old.Id)) return;
                if (Owned(settings, old)) { settings.Install(Command(old.Id)); settings.Save(); return; }
                var next = new AntigravityConnection { Id = Guid.NewGuid().ToString("N"),
                    PreviousStatus = settings.Status == null ? null : settings.Status.OuterXml };
                var binding = AntigravityFeed.Binding(Folder);
                LocalFiles.Save(binding, next); // Keep the original status line before installing ours.
                try { settings.Install(Command(next.Id)); settings.Save(); }
                catch
                {
                    if (old == null) File.Delete(binding); else LocalFiles.Save(binding, old);
                    throw;
                }
                if (old != null) RemoveCache(old.Id);
            }
        }

        public void Disable()
        {
            using (LocalFiles.Lock(Folder))
            {
                var connection = Current();
                if (connection == null) return;
                var settings = new Settings(SettingsPath);
                if (Owned(settings, connection)) { settings.Restore(connection.PreviousStatus); settings.Save(); }
                File.Delete(AntigravityFeed.Binding(Folder)); RemoveCache(connection.Id);
            }
        }

        private void RemoveCache(string id)
        {
            // Once unbound this generation cannot be displayed, even if the file is temporarily in use.
            try { File.Delete(AntigravityFeed.Cache(Folder, id)); File.Delete(AntigravityFeed.ReceiptPath(Folder, id)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public bool RepairReceiver(string id)
        {
            using (LocalFiles.Lock(Folder))
            {
                var current = Current(); var settings = new Settings(SettingsPath);
                if (current == null || current.Id != id || !settings.Enabled || settings.CommandText != Command(id)) return false;
                InstallHelper();
                return true;
            }
        }

        public bool CheckReceiver()
        {
            var c = Current();
            if (!IsActive(c)) return false;
            string nonce = Guid.NewGuid().ToString("N");
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                "/D /C \"" + Command(c.Id) + "\"") {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
                WorkingDirectory = Environment.SystemDirectory };
            using (var p = Process.Start(start))
            {
                byte[] bytes = Encoding.ASCII.GetBytes(AntigravityFeed.ProbePrefix + nonce);
                p.StandardInput.BaseStream.Write(bytes, 0, bytes.Length); p.StandardInput.Close();
                if (!p.WaitForExit(5000)) { try { p.Kill(); } catch (InvalidOperationException) { } return false; }
                return p.ExitCode == 0 && p.StandardOutput.ReadToEnd() == nonce;
            }
        }
    }
}
