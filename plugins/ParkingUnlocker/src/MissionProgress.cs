using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ParkingMissions
{
    internal static class MissionProgress
    {
        internal const string ParkingProgressKey = "ParkingMissions.Events";
        internal const string ParkingChapterKey = "ParkingMissions.Chapter";
    }

    [HarmonyPatch(typeof(EventsData), "GetNewDataString")]
    internal static class ReadParkingProgressPatch
    {
        private static bool Prefix(EventsData __instance, ref string __result)
        {
            if (!MissionCatalogue.IsParking(__instance)) return true;

            // Stock Load filters this XML by the mission names in this catalogue.
            __result = PlayerPrefs.GetString(MissionProgress.ParkingProgressKey,
                PlayerPrefs.GetString("EventsCarParking", PlayerPrefs.GetString("Events_new", "")));
            return false;
        }
    }

    [HarmonyPatch(typeof(EventsData), "SetDataString")]
    internal static class SaveParkingProgressPatch
    {
        private static bool Prefix(EventsData __instance, string str)
        {
            if (!MissionCatalogue.IsParking(__instance)) return true;
            PlayerPrefs.SetString(MissionProgress.ParkingProgressKey, str);
            PlayerPrefs.Save();
            return false;
        }
    }

    [HarmonyPatch(typeof(EventsData), "GetOldDataString")]
    internal static class LegacyProgressPatch
    {
        private static void Postfix(EventsData __instance, string[] postfixs, string[] __result)
        {
            if (GameType.curType != GameType.Type.MadOut2_BCO) return;

            bool parking = MissionCatalogue.IsParking(__instance);
            for (int i = 0; i < postfixs.Length; i++)
                if (parking || postfixs[i] == "CarParking") __result[i] = "";
        }
    }

    [HarmonyPatch]
    internal static class MissionChapterPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(UI_Events), "LoadSaveIndex");
            yield return AccessTools.DeclaredMethod(typeof(UI_Events), "NextGroup");
            yield return AccessTools.DeclaredMethod(typeof(UI_Events), "PrevGroup");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var key = AccessTools.DeclaredMethod(typeof(MissionChapterPatch), nameof(ChapterKey));
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Ldstr && (string)instruction.operand == "select_chapter_idx")
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = key;
                }
                yield return instruction;
            }
        }

        private static string ChapterKey()
        {
            return MissionCatalogue.IsParking(EventsData.me) ? MissionProgress.ParkingChapterKey : "select_chapter_idx";
        }
    }
}
