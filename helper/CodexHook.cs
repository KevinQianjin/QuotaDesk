using System;
using System.IO;

namespace QuotaDesk
{
    // Diagnostic hooks have no stdout, no network, no prompt access and no control over Codex.
    internal static class CodexHook
    {
        public static int Main()
        {
            try{
                long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "QuotaDesk","Inspector");
                using(var input=Console.OpenStandardInput())InspectorHook.Receive(input,dir,now);
            }catch(Exception){ /* An unavailable cache must never stop a model request. */ }
            return 0;
        }
    }
}
