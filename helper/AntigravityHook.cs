using System;
using System.IO;
namespace QuotaDesk
{
    internal static class AntigravityHook
    {
        // Always let the invoking application continue. No injection or tool decisions.
        private static int Main()
        {
            try{
                string dir=ActivityJournal.Folder;
                var access=ActivityAccess.Read(dir);
                if(access.Active && access.hooks){
                    using(var stream=Console.OpenStandardInput()){
                        byte[] bytes=LocalFiles.Read(stream);
                        if(bytes.Length<=1048576)ActivityJournal.Append(dir,ActivityJournal.Hook(bytes,ActivityJournal.Now));
                    }
                }
            }catch(Exception){}
            Console.Write("{}");
            return 0;
        }
    }
}
