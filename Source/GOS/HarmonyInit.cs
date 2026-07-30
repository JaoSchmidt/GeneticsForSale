using HarmonyLib;
using Verse;

namespace GOS
{
    [StaticConstructorOnStartup]
    internal static class HarmonyInit
    {
        static HarmonyInit() { new Harmony("JaoSchmidt.geneticsonsale").PatchAll(); }
    }
}
