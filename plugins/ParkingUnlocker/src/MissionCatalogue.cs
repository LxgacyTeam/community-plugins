using System;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ParkingMissions
{
    internal static class MissionCatalogue
    {
        internal static bool IsParking(EventsData catalogue)
        {
            return catalogue && catalogue.gameType == GameType.Type.MadOut_CarParking &&
                GameType.curType == GameType.Type.MadOut2_BCO;
        }

        internal static void Refresh(UI_Events menu)
        {
            if (GameType.curType != GameType.Type.MadOut2_BCO || NetManager.isServer) return;

            EventsData catalogue = EventsData.me;
            bool parking = Plugin.WantsParking;
            if (parking != IsParking(catalogue) && !MissionBase.me && !MissionResultUI.me &&
                (!catalogue || (!catalogue.tryStartEvent && !catalogue.needStartEvent)))
                catalogue = Replace(catalogue, parking);

            if (!menu.wasEventInited || !catalogue || catalogue.eventsInfo.Count == 0) return;
            if (menu.chapters.Count > 0 && menu.chapters[0].eventItems.Count > 0 &&
                ReferenceEquals(menu.chapters[0].eventItems[0], catalogue.eventsInfo[0])) return;

            foreach (UI_Event_Item item in menu.itemsGrid)
            {
                item.gameObject.SetActive(false);
                item.wasSetInfo = false;
            }
            menu.chapters.Clear();
            menu.selectGroupIdx = 0;
            menu.nowUpCurGroub_FixRecursizeBag = false;
            menu.CreateChapters();
            menu.LoadSaveIndex();
            menu.UpCurGroup();
        }

        private static EventsData Replace(EventsData previous, bool parking)
        {
            string path = parking ? "Missions_CarParking/EventsData" : "Missions_BCO/EventsData";
            GameType.Type expected = parking ? GameType.Type.MadOut_CarParking : GameType.Type.MadOut2_BCO;
            EventsData replacement = null;
            try
            {
                var prefab = Resources.Load<GameObject>(path);
                var data = prefab ? prefab.GetComponent<EventsData>() : null;
                if (!data || data.gameType != expected || data.eventsInfo.Count < 2)
                    throw new InvalidOperationException("Missing or invalid mission catalogue at " + path);

                replacement = Object.Instantiate(prefab).GetComponent<EventsData>();
                if (parking)
                {
                    foreach (EventDataItem entry in replacement.eventsInfo)
                        entry.ResFolderName = "CarParking";
                    replacement.Load();
                }

                EventsData.me = replacement;
                if (previous)
                {
                    previous.enabled = false;
                    Object.Destroy(previous.gameObject);
                }
                return replacement;
            }
            catch (Exception ex)
            {
                EventsData.me = previous;
                if (replacement)
                {
                    replacement.enabled = false;
                    Object.Destroy(replacement.gameObject);
                }
                Plugin.RestoreChoice(IsParking(previous));
                Plugin.Log.LogWarning(ex);
                return previous;
            }
        }
    }

    [HarmonyPatch(typeof(UI_Events), "InitEvents")]
    internal static class MissionMenuPatch
    {
        private static void Prefix(UI_Events __instance) => MissionCatalogue.Refresh(__instance);
    }

    [HarmonyPatch(typeof(UI_Events), "OnEnable")]
    internal static class MissionMenuEnablePatch
    {
        private static void Prefix(UI_Events __instance)
        {
            if (__instance.wasEventInited) MissionCatalogue.Refresh(__instance);
        }
    }
}
