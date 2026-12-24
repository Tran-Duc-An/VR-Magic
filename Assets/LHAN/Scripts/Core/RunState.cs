namespace LHAN.Core
{
    public enum RunState
    {
        Boot,
        Hub,
        Calibrating,
        BoonChoice,
        FloorLoading,
        FloorPlay,
        RoomCombat,
        BossIntro,
        BossFight,
        Paused,
        Victory,
        Death,
        Title,
        AbilitySelect,
        Loadout,
        CampaignMap,
        WarBriefing
    }

    public static class RunStates
    {
        /// <summary>The menus that live in the Title scene.</summary>
        public static bool IsTitleMenu(this RunState state)
            => state == RunState.Title || state == RunState.CampaignMap || state == RunState.WarBriefing;
        public static bool IsWar(this SceneId scene) => scene >= SceneId.War_BachDang;
    }
}
