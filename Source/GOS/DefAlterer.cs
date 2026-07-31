using RimWorld;
using Verse;

namespace GOS {
[StaticConstructorOnStartup]
internal class DefAlterer {
  static DefAlterer() { DoAlteration(); }
  public static void DoAlteration() {
    DefDatabase<MainButtonDef>.GetNamed("GOS_TradeStock").buttonVisible = true;
  }
}
}
