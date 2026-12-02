using System;
using System.IO;
using System.Reflection;

[assembly: AssemblyTitle("QuotaDesk Antigravity status line")]
[assembly: AssemblyVersion("2.12.0.0")]

namespace QuotaDesk
{
    public static class StatusLine
    {
        private static int Main(string[] args)
        {
            return args.Length == 1 ? Run(args[0]) : 1;
        }

        public static int Run(string id)
        {
            var received = DateTime.UtcNow;
            try
            {
                using (var input = Console.OpenStandardInput())
                {
                    string folder = Path.GetDirectoryName(typeof(StatusLine).Assembly.Location);
                    string ack = AntigravityFeed.Receive(folder, id, input, received);
                    if (ack != null) Console.Write(ack);
                }
                return 0;
            }
            catch (System.Xml.XmlException) { return 0; } // Ignore an incomplete state event.
            catch (InvalidDataException) { return 0; }
            catch (Exception)
            {
                Console.Error.WriteLine("QuotaDesk could not save the local quota report.");
                return 1;
            }
        }
    }
}
