using RimWorld;
using Verse;

namespace GOS
{
    [StaticConstructorOnStartup]
    internal class DefAlterer
    {
        static DefAlterer() { DoAlteration(); }
        public static void DoAlteration()
        {
            if (GOS_Mod.settings.activateGlobalStockTab)
                DefDatabase<MainButtonDef>.GetNamed("GOS_TradeStock").buttonVisible =
                    true;
            else
                DefDatabase<MainButtonDef>.GetNamed("GOS_TradeStock").buttonVisible =
                    false;
        }
    }
}
