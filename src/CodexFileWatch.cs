using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;

namespace QuotaDesk
{
    // File events arrive off the UI thread. Keep at most one outstanding wake-up and a bounded set of paths.
    internal sealed class CodexFileWatch : IDisposable
    {
        private readonly object gate = new object();
        private readonly HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly CodexUsage source;
        private readonly Action<CodexFileWatch> wake;
        private FileSystemWatcher watcher;
        private bool full, broken, disposed;

        internal CodexFileWatch(CodexUsage source, Action<CodexFileWatch> wake) { this.source = source; this.wake = wake; }

        // Called from the UI thread on initial sync and periodic reconciliation.
        internal void Connect()
        {
            bool exists = Directory.Exists(source.Folder);
            lock (gate) { if (disposed || (watcher != null && !broken && exists)) return; }
            Disconnect();
            if (!exists) return;
            try
            {
                var next = new FileSystemWatcher(source.Folder) { Filter = "*", IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size };
                next.Created += Changed; next.Changed += Changed; next.Renamed += Changed;
                next.Error += (s,e) => Queue(s, null, true);
                lock (gate) { watcher = next; broken = false; }
                next.EnableRaisingEvents = true;
            }
            catch (IOException) { Disconnect(); }
            catch (UnauthorizedAccessException) { Disconnect(); }
            catch (System.Security.SecurityException) { Disconnect(); }
            catch (ArgumentException) { Disconnect(); }
            catch (NotSupportedException) { Disconnect(); }
            catch (Win32Exception) { Disconnect(); }
        }

        private void Changed(object sender, FileSystemEventArgs e)
        {
            if (string.IsNullOrEmpty(e.Name)) { Queue(sender, null, false); return; }
            // Some file-system providers supply an absolute event name, others a relative name.
            string path = Path.Combine(source.Folder, e.Name);
            if (source.Tracks(path, false)) Queue(sender, path, false);
            else if (e.ChangeType != WatcherChangeTypes.Changed && source.Tracks(path, true))
                Queue(sender, null, false); // A populated date directory may have been moved into sessions.
        }

        private void Queue(object sender, string path, bool failed)
        {
            bool first;
            lock (gate)
            {
                if (disposed || sender != watcher) return;
                broken |= failed;
                first = !full && paths.Count == 0;
                if (path == null || paths.Count >= 128) { full = true; paths.Clear(); }
                else if (!full) paths.Add(path);
            }
            if (first) wake(this);
        }

        internal bool Pending { get { lock (gate) return full || paths.Count > 0; } }

        // A null batch asks the reader to reconcile the whole directory tree.
        internal bool Take(out string[] batch)
        {
            lock (gate)
            {
                batch = null;
                if (!full && paths.Count == 0) return false;
                if (!full) batch = paths.ToArray();
                full = false; paths.Clear(); return true;
            }
        }

        private void Disconnect()
        {
            FileSystemWatcher old;
            lock (gate) { old = watcher; watcher = null; }
            if (old != null) old.Dispose();
        }

        public void Dispose()
        {
            lock (gate) { disposed = true; paths.Clear(); full = false; }
            Disconnect();
        }
    }
}
