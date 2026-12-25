using System.Collections;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon;
using LHAN.Player;
using LHAN.UI;
using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>
    /// Runs one battle scene from start to ending: three fight areas, a checkpoint after each, then the boss
    /// (docs/CAMPAIGN_MODE.md §3). The WarDef says who fights; the scene says where.
    /// </summary>
    [RequireComponent(typeof(WaveDirector))]
    public sealed class WarDirector : MonoBehaviour
    {
        public const float NextWaveAfter = 20f, MoodSeconds = 6f, EasierHealth = 0.8f;
        public const int EasierAfterDefeats = 2;

        public WarDef def;
        /// <summary>Three fight areas, then the boss area.</summary>
        public WarZone[] zones = new WarZone[0];
        public Transform playerStart;
        /// <summary>One mood per part: start, three areas, boss.</summary>
        public WarMood[] moods = new WarMood[0];
        [SerializeField] private Light sun;

        public static WarDirector Current { get; private set; }

        private PlayerController player;
        private WaveDirector waves;
        private BattleBanner banner;
        private WarProgress progress;
        private bool begun, fighting, toBanner, ending;
        private float moodAt = -1f, health = 1f;
        private WarMood moodFrom, moodNow;
        private int moodIndex = -1;
        private Coroutine lines;
        private Camera view;
        private Camera View => view != null ? view : view = Camera.main;

        /// <summary>The area to fight next: 0 to 2, 3 is the boss.</summary>
        public int Next { get; private set; }
        public int Wave { get; private set; }
        public bool Fighting => fighting;
        public bool ToBanner => toBanner;
        public bool PlayerFell => player == null || !player.IsAlive;
        public string ProgressText => def.title + "   " + Mathf.Min(Next + 1, zones.Length) + "/" + zones.Length;
        /// <summary>Where the way goes on: the banner after a won area, else the middle of the next area.</summary>
        public Vector3 Goal => toBanner ? zones[Next - 1].banner.transform.position : zones[Mathf.Min(Next, zones.Length - 1)].transform.position;

        private void Awake() => Current = this;
        private void OnDestroy() { if (Current == this) Current = null; }

        /// <summary>Called by RunManager once the scene is ready.</summary>
        public void Begin(WarProgress saved)
        {
            if (begun) return;
            begun = true;
            progress = saved;
            banner = gameObject.AddComponent<BattleBanner>();
            waves = GetComponent<WaveDirector>();
            waves.Spawned += enemy => ArmyDress.Apply(enemy.gameObject, def.armyColor, def.armyHat);
            foreach (var zone in zones) zone.Prepare();
            health = def.enemyHealth * (progress.DefeatsHere >= EasierAfterDefeats ? EasierHealth : 1f);

            player = FindFirstObjectByType<PlayerController>();
            Dress();
            Next = Mathf.Clamp(progress.Checkpoint, 0, zones.Length - 1);
            for (int i = 0; i < Next; i++)
            {
                zones[i].exit?.Set(false, true);
                zones[i].Room.Cleared = true;
                zones[i].moment?.Settle();
                zones[i].banner?.Raise(true);
            }
            var start = Next > 0 && zones[Next - 1].banner != null ? zones[Next - 1].banner.transform : playerStart;
            player.Teleport(new Vector3(start.position.x, 0.05f, start.position.z), playerStart.eulerAngles.y);
            SetMood(Next > 0 ? Next + 1 : 0, true);
            banner.Show(progress.DefeatsHere >= EasierAfterDefeats ? Strings.WarEasier : Next == 0 ? def.startLine : Strings.WarAgain);
        }

        /// <summary>Every battle has its own soldier. The dungeon loadout the player saved is not touched.</summary>
        private void Dress()
        {
            var hero = System.Array.Find(DataCatalog.FindAll<HeroDef>(), h => h.id == "h_knight");
            if (hero == null) { Debug.LogError("[LHAN] Missing hero h_knight", this); return; }
            var loadout = new Loadout(DataCatalog.FindAll<SkinDef>(), DataCatalog.FindAll<WeaponDef>());
            loadout.UseDefaults(hero);
            if (!loadout.Equip(def.skinId, def.meleeId, def.rangedId)) Debug.LogError("[LHAN] The gear of " + def.soldierName + " is incomplete.", this);
            player.ApplyHero(hero, hero.SkillOrDefault(null), loadout);
            var bag = player.GetComponent<Inventory>();
            foreach (var boon in progress.Boons) bag.ApplyBoon(boon);
            var potion = System.Array.Find(DataCatalog.FindAll<ConsumableDef>(), c => c.id == "c_red_potion");
            if (potion != null && bag.PotionCount < progress.Potions) bag.AddPotion(potion, progress.Potions - bag.PotionCount);
        }

        private void Update()
        {
            if (!begun) return;
            BlendMood();
            if (PlayerFell || ending) return;
            float pace = 1f;
            foreach (var zone in zones) if (zone.moment != null) pace *= zone.moment.MoveMultiplier;
            Vector3 at = player.transform.position;
            player.TerrainMultiplier = pace * HazardField.SpeedAt(at, true, false);
            foreach (var enemy in EnemyBrain.Alive)
                if (enemy != null)
                    enemy.TerrainMultiplier = pace * HazardField.SpeedAt(enemy.transform.position, false, enemy.Def != null && enemy.Def.id == "e_bone_brute");
            if (fighting) return;
            if (toBanner)
            {
                var flag = zones[Next - 1].banner;
                if (flag == null || at.x > flag.transform.position.x - 0.5f || Vector3.Distance(at, flag.transform.position) < WarBanner.Reach) Checkpoint(flag);
            }
            else if (zones[Next].Inside(at))
            {
                fighting = true;
                StartCoroutine(Next < def.areas.Length ? Fight(zones[Next], def.areas[Next]) : Duel(zones[Next]));
            }
        }

        private IEnumerator Fight(WarZone zone, WarArea area)
        {
            StopLines();
            SetMood(Next + 1, false);
            RunManager.Instance?.NotifyWarFight(true);
            zone.entry?.Set(true);
            waves.Prepare(zone.Room);
            for (int i = 0; i < area.waves.Length; i++)
            {
                Wave = i + 1;
                if (!string.IsNullOrEmpty(area.waves[i].line)) banner.Show(area.waves[i].line);
                if (zone.strikes != null) zone.strikes.Rain(area.strikesFromWave >= 0 && i >= area.strikesFromWave);
                yield return waves.SpawnList(zone.Room, area.waves[i].enemies, health, Next * 10 + i);
                bool last = i + 1 >= area.waves.Length, big = i == area.momentAfterWave && zone.moment != null;
                // A big moment waits until nobody is left, so the player can watch it.
                yield return Until(last || big ? 0 : 1, last || big ? float.PositiveInfinity : NextWaveAfter);
                if (big) yield return Moment(zone.moment, area.momentLine);
                else if (!last) yield return new WaitForSeconds(0.75f);
            }
            if (PlayerFell) yield break;
            zone.strikes?.Rain(false);
            if (zone.moment is FireStreet street) street.Stop();
            Wave = 0;
            zone.Room.Unlock();
            zone.exit?.Set(false);
            if (RunManager.Instance != null) RunManager.Instance.Context.Stats.roomsCleared++;
            RunManager.Instance?.NotifyWarFight(false);
            banner.Show(Strings.WarWayOpen);
            Next++;
            SetMood(Next + 1, false); // the light changes on the ride, not at the next fight
            toBanner = true;
            fighting = false;
        }

        private IEnumerator Moment(BattleMoment moment, string line)
        {
            moment.Begin();
            if (moment.lookAt != null && waves.AliveCount == 0 && View != null && View.TryGetComponent(out ThirdPersonCameraRig rig)) rig.Glance(moment.lookAt.position, moment.glanceSeconds);
            if (!string.IsNullOrEmpty(line)) banner.Show(line);
            bool late = string.IsNullOrEmpty(moment.lateLine);
            while (moment.Elapsed < moment.HoldSeconds)
            {
                if (!late && moment.Elapsed >= moment.LateLineAt) { late = true; banner.Show(moment.lateLine); }
                yield return null;
            }
        }

        private IEnumerator Until(int left, float seconds)
        {
            float deadline = Time.time + seconds;
            while (waves.AliveCount > left && Time.time < deadline) yield return new WaitForSeconds(0.1f);
        }

        // ---- Checkpoint -------------------------------------------------------------------------------------------

        private void Checkpoint(WarBanner flag)
        {
            toBanner = false;
            flag?.Raise(false);
            Refill();
            progress.Checkpoint = Next;
            progress.DefeatsHere = 0;
            health = def.enemyHealth;
            RunManager.Instance?.OfferWarBoon(Next);
        }

        /// <summary>The boon screen closed: remember what the player carries and tell the next piece of the story.</summary>
        public void BoonTaken(BoonDef[] boons)
        {
            progress.Boons = boons;
            progress.Potions = player.GetComponent<Inventory>().PotionCount;
            Refill();
            StopLines();
            lines = StartCoroutine(Tell(def.areas[Next - 1].rideLines));
        }

        private void Refill()
        {
            var body = player.GetComponent<Health>();
            body.Heal(body.Max);
            body.AddArmor(body.MaxArmor);
        }

        private IEnumerator Tell(string[] story)
        {
            foreach (var line in story)
            {
                banner.Show(line);
                yield return new WaitForSeconds(BattleBanner.Seconds + 0.4f);
            }
        }

        private void StopLines()
        {
            if (lines != null) StopCoroutine(lines);
            lines = null;
        }

        // ---- Boss and ending --------------------------------------------------------------------------------------

        private IEnumerator Duel(WarZone zone)
        {
            StopLines();
            SetMood(zones.Length, false);
            zone.entry?.Set(true);
            waves.Prepare(zone.Room);
            RunManager.Instance?.EnterWarBoss(zone.Room, def.boss);
            yield break;
        }

        /// <summary>The boss calls for soldiers.</summary>
        public void CallHelp(int count)
        {
            var foot = WaveDirector.FindEnemyDef("e_bonelet");
            var list = new EnemyDef[count];
            for (int i = 0; i < count; i++) list[i] = foot;
            StartCoroutine(waves.SpawnList(zones[zones.Length - 1].Room, list, health, 90));
        }

        public StrikeZone BossStrikes => zones.Length > 0 ? zones[zones.Length - 1].strikes : null;

        public void BossBeaten()
        {
            if (ending) return;
            ending = true;
            StartCoroutine(End());
        }

        private IEnumerator End()
        {
            // Nobody fights on after the commander has fallen.
            for (int i = EnemyBrain.Alive.Count - 1; i >= 0; i--) if (EnemyBrain.Alive[i] != null) EnemyBrain.Alive[i].KillSelf();
            player.GetComponent<Health>().GrantInvulnerability(30f);
            banner.Show(def.victoryTitle);
            yield return new WaitForSeconds(4.5f);
            RunManager.Instance?.NotifyWarWon();
        }

        // ---- Light ------------------------------------------------------------------------------------------------

        private void SetMood(int index, bool atOnce)
        {
            if (moods.Length == 0) return;
            index = Mathf.Clamp(index, 0, moods.Length - 1);
            if (index == moodIndex) return;
            moodFrom = moodIndex < 0 ? moods[index] : moodNow;
            moodIndex = index;
            moodAt = atOnce ? Time.time - MoodSeconds : Time.time;
        }

        private void BlendMood()
        {
            if (moodIndex < 0 || Daylight.Everywhere) return;
            moodNow = WarMood.Mix(moodFrom, moods[moodIndex], Mathf.SmoothStep(0f, 1f, (Time.time - moodAt) / MoodSeconds));
            moodNow.Show(sun, View);
        }
    }
}
