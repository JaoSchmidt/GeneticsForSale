using RimWorld;
using UnityEngine;
using Verse;

// clang-format off
namespace GOS
{
    internal class GOS_Settings : ModSettings
    {
        public bool onlyIndustrialAndHigher = true;
        public bool needTradeConsole = true;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref onlyIndustrialAndHigher, "onlyIndustrialAndHigher", true);
            Scribe_Values.Look(ref needTradeConsole, "needTradeConsole", true);
        }
    }

    [StaticConstructorOnStartup]
    internal class GOS_Mod : Mod
    {
        public static GOS_Settings settings;

        public GOS_Mod(ModContentPack content) : base(content)
        {
            settings = GetSettings<GOS_Settings>();
        }

        public override string SettingsCategory() => "GOS".Translate();

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard lst = new Listing_Standard();
            lst.Begin(inRect);
            lst.CheckboxLabeled("GOS.NeedTradeConsole".Translate() + ": ", ref settings.needTradeConsole);
            lst.Gap();
            lst.CheckboxLabeled("GOS.OnlyIndustrial".Translate() + ": ", ref settings.onlyIndustrialAndHigher);
            lst.GapLine();
            lst.End();
            settings.Write();
        }

        public override void WriteSettings()
        {
            base.WriteSettings();
            DefAlterer.DoAlteration();
        }
    }
}
