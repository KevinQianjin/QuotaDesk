using System;

namespace QuotaDesk
{
    internal static class StudioCast
    {
        internal static readonly string[] Ids={"Mage","Knight","Rogue","Barbarian","Rogue_Hooded","RobotExpressive"};
        internal static readonly string[] Names={"紫袍法師","銀甲騎士","林地遊俠","山地冒險家","兜帽斥候","工作機器人"};
        internal static int Index(string id)
        {
            int index=Array.IndexOf(Ids,id);
            // Keep the old seat-specific choice distinct after upgrading a saved project.
            return index>=0?index:Array.IndexOf(Enum.GetNames(typeof(Scholar)),id);
        }
    }
}
