using System;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Xml;

namespace QuotaDesk
{
    internal static class LocalFiles
    {
        public static byte[] Read(string path)
        {
            try
            {
                using (var src = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    return Read(src);
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        public static byte[] Read(Stream src)
        {
            using (var buffer = new MemoryStream())
            {
                var block = new byte[8192]; int count;
                while ((count = src.Read(block, 0, block.Length)) != 0)
                {
                    if (buffer.Length + count > 4 * 1024 * 1024) throw new InvalidDataException("JSON 資料過大。");
                    buffer.Write(block, 0, count);
                }
                return buffer.ToArray();
            }
        }

        public static void Write(string path, Action<Stream> write, bool replaceExisting = true, string tempOwner = null, Action<string> verify = null)
        {
            string directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            string prefix = tempOwner == null ? path : Path.Combine(directory, tempOwner);
            string temp = prefix + "." + Guid.NewGuid().ToString("N") + ".tmp";
            bool created = false;
            try
            {
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { created = true; write(output); output.Flush(true); }
                if(verify!=null)verify(temp);
                if (replaceExisting && File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (created && File.Exists(temp)) File.Delete(temp); }
        }

        private static DataContractJsonSerializer Codec(Type type)
        {
            return new DataContractJsonSerializer(type, new DataContractJsonSerializerSettings {
                DateTimeFormat = new DateTimeFormat("o", CultureInfo.InvariantCulture) { DateTimeStyles = DateTimeStyles.RoundtripKind }
            });
        }

        public static T Load<T>(string path) where T : class
        {
            byte[] bytes = Read(path);
            if (bytes == null) return null;
            using (var input = new MemoryStream(bytes, false)) return (T)Codec(typeof(T)).ReadObject(input);
        }

        public static void Save<T>(string path, T value) { Write(path, output => Codec(typeof(T)).WriteObject(output, value)); }

        public static XmlElement Object(byte[] bytes)
        {
            var doc = new XmlDocument { XmlResolver = null };
            int first = bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf ? 3 : 0;
            var limits = new XmlDictionaryReaderQuotas { MaxDepth = 128, MaxStringContentLength = 4 * 1024 * 1024 };
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(bytes, first, bytes.Length - first, Encoding.UTF8, limits, null))
                doc.Load(reader);
            var root = doc.DocumentElement;
            if (root == null || root.GetAttribute("type") != "object") throw new InvalidDataException("預期 JSON 物件。");
            return root;
        }

        // The dashboard and simultaneous CLI sessions operate on the same per-user connection.
        public static FileStream Lock(string folder)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "sync.lock");
            for (int attempt = 0; ; attempt++)
            {
                FileStream file = null;
                try
                {
                    file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                    file.Lock(0, 1); return file;
                }
                catch (IOException)
                {
                    if (file != null) file.Dispose();
                    if (attempt >= 20) throw;
                    Thread.Sleep(20);
                }
            }
        }
    }
}
