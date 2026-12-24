#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LHAN.Combat;
using LHAN.Dungeon;
using LHAN.Dungeon.Interactables;
using LHAN.Player;
using LHAN.Tracking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using K = UnityEngine.InputSystem.Key;

namespace LHAN.Core
{
    public sealed class TempPlayDriver : MonoBehaviour
    {
        private const string Out = "Logs/playtest/";
        private RunManager run;
        private readonly List<string> errors = new List<string>();
        private PlayerController Player => FindFirstObjectByType<PlayerController>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (File.Exists(Out + "drive.flag")) new GameObject("TempPlayDriver").AddComponent<TempPlayDriver>();
        }

        private void Log(string line) => File.AppendAllText(Out + "drive.log", line + "\n");
        private void Check(bool ok, string what) => Log((ok ? "PASS " : "FAIL ") + what);
        private void OnEnable() => Application.logMessageReceived += OnLog;
        private void OnDisable() => Application.logMessageReceived -= OnLog;
        private void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Log && errors.Count < 30 && !errors.Contains(message))
            {
                errors.Add(message);
                Log("CONSOLE " + type + " " + message + " | " + stack.Split('\n').FirstOrDefault());
            }
        }

        private IEnumerator Wait(float seconds)
        {
            for (float until = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < until;) yield return null;
        }

        private IEnumerator Settle()
        {
            yield return Wait(0.3f);
            while (SceneFlow.Busy) yield return null;
            yield return Wait(0.5f);
        }

        private IEnumerator Press(K key, float hold = 0.15f, float after = 0.4f)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
            yield return Wait(hold);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return Wait(after);
            yield return Settle();
        }

        private IEnumerator Click(MouseButton button, float hold)
        {
            var centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = centre }.WithButton(button));
            yield return Wait(hold);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = centre });
            yield return Wait(0.3f);
        }

        private IEnumerator Shot(string name)
        {
            ScreenCapture.CaptureScreenshot(Out + name + ".png");
            yield return Wait(0.3f);
        }

        private void Protect() => Player.GetComponent<Health>().GrantInvulnerability(9999f);
        private string Scenes() => string.Join("+", Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).name));

        private void Where(string scene)
        {
            Check(Scenes() == "Boot+" + scene, $"loaded Boot+{scene}, got {Scenes()}");
            Check(FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 1, "one AudioListener");
            Check(FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None).Length == 1, "one EventSystem");
        }

        private static void Hit(Component target, int damage)
        {
            var d = DamageUtility.Find(target);
            if (d != null && d.IsAlive)
                d.ApplyDamage(new DamageInfo(damage, Team.Player, DamageKind.Melee, target.transform.position,
                    Vector3.forward, 0f, null, false));
        }

        private IEnumerator Start()
        {
            File.WriteAllText(Out + "drive.log", "start\n");
            var input = InputSystem.settings;
            var background = input.backgroundBehavior;
            var editor = input.editorInputBehaviorInPlayMode;
            input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Application.runInBackground = true;
            yield return Wait(1f);
            yield return Settle();
            run = RunManager.Instance;
            var hub = TrackingInputHub.Instance;
            hub.SetProfile(UnityEditor.AssetDatabase.LoadAssetAtPath<TrackingProfile>(
                "Assets/LHAN/ScriptableObjects/Tracking/Profile_KeyboardOnly.asset"));
            yield return Wait(1f);
            Check(run.State == RunState.Title, "title on launch, got " + run.State);
            Where("Title");
            yield return Shot("01_title");
            yield return Press(K.Enter);
            Check(run.State == RunState.Hub, "Enter opens hub, got " + run.State);
            Where("Hub");
            yield return Shot("02_hub");

            var heroes = run.Heroes;
            for (int h = 0; h < heroes.Length; h++)
            {
                var hero = heroes[h];
                Log("== " + hero.id);
                if (run.SelectedHero != hero)
                {
                    var npc = FindObjectsByType<Npc>(FindObjectsSortMode.None).FirstOrDefault(n => n.Hero == hero);
                    Check(npc != null, "hero stands in hub");
                    if (npc == null) continue;
                    Player.Teleport(npc.transform.position + npc.transform.forward * 1.4f, npc.transform.eulerAngles.y + 180f);
                    yield return Wait(0.6f);
                    yield return Press(K.F, 1.3f, 1f);
                }
                Check(run.SelectedHero == hero, "hero " + run.SelectedHero.id);
                Check(Player.MaxHp == hero.maxHp && Player.Hero == hero, "hub player is the hero");
                Check(FindObjectsByType<Npc>(FindObjectsSortMode.None).Count(n => n.Hero != null) == 4, "four heroes in hub");

                var portal = FindFirstObjectByType<StartPortal>();
                Player.Teleport(portal.transform.position - Vector3.forward * 1.5f, 0f);
                yield return Wait(0.5f);
                yield return Press(K.F, 1.3f, 0.8f);
                Check(run.State == RunState.Loadout, "loadout, got " + run.State);
                // Keys only: three rows up, then a different skin and melee weapon per hero.
                for (int i = 0; i < 3; i++) yield return Press(K.UpArrow, 0.1f, 0.35f);
                for (int i = 0; i < 5; i++) yield return Press(K.RightArrow, 0.1f, 0.1f);
                yield return Press(K.DownArrow, 0.1f, 0.35f);
                for (int i = 0; i <= h; i++) yield return Press(K.RightArrow, 0.1f, 0.1f);
                var skin = run.Loadout.Skin;
                var melee = run.Loadout.Melee;
                Check(skin != null && skin.id.StartsWith("v_"), "chose skin " + skin.id + " and " + melee.id);
                yield return Shot("loadout_" + hero.id);
                yield return Press(K.DownArrow, 0.1f, 0.35f);
                yield return Press(K.DownArrow, 0.1f, 0.35f);
                yield return Press(K.Enter, 0.15f, 0.6f);
                Check(run.State == RunState.AbilitySelect, "ability select, got " + run.State);
                int skillIndex = h % 2;
                if (skillIndex == 1) yield return Press(K.RightArrow);
                yield return Press(K.Enter, 0.15f, 0.8f);
                Check(run.State == RunState.BoonChoice, "starter boon, got " + run.State);
                Where("Dungeon");
                Check(run.SelectedSkill == hero.skills[skillIndex] && Player.Hero == hero, "dungeon player has hero and skill");
                Check(Player.Skin == skin, "wears " + Player.Skin.id);
                var carried = Player.GetComponent<Inventory>();
                Check(carried.ActiveWeapon == melee || carried.SecondaryWeapon == melee, "carries " + melee.id);
                Check(Player.GetComponent<HeroSkill>().Def == hero.skills[skillIndex], "skill " + Player.GetComponent<HeroSkill>().Def.id);
                yield return Press(K.Enter, 0.15f, 1f);
                Check(run.State == RunState.FloorPlay, "floor 1, got " + run.State);
                Protect();

                var before = Player.transform.position;
                yield return Press(K.W, 1.2f);
                Check(Vector3.Distance(before, Player.transform.position) > 0.5f, "W walks");
                if (h == 0)
                {
                    yield return Shot("03_walk");
                    var camera = Camera.main.transform;
                    float farthest = Vector3.Distance(camera.position, Player.transform.position), nearest = farthest;
                    var from = Player.transform.position;
                    InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(K.Z));
                    for (int i = 0; i < 40; i++)
                    {
                        yield return null;
                        if (i == 3) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
                        float d = Vector3.Distance(camera.position, Player.transform.position);
                        nearest = Mathf.Min(nearest, d); farthest = Mathf.Max(farthest, d);
                    }
                    Check(Vector3.Distance(from, Player.transform.position) > 1f, "Z dashes back from standing, moved " + Vector3.Distance(from, Player.transform.position));
                    Log($"INFO camera distance during dash {nearest:0.00}..{farthest:0.00}");
                }
                yield return Press(K.Escape, 0.1f, 0.6f);
                Check(run.State == RunState.Paused, "Esc pauses, got " + run.State);
                yield return Press(K.Escape, 0.1f, 0.6f);
                Check(run.State == RunState.FloorPlay, "Esc resumes, got " + run.State);

                bool die = h == 4, fought = false;
                for (int floor = 1; floor <= 3; floor++)
                {
                    Check(run.Context.FloorIndex == floor, "floor " + floor);
                    var builder = FindFirstObjectByType<DungeonBuilder>();
                    foreach (var room in builder.Rooms.ToList())
                    {
                        if (room == null || (room.Node.Type != RoomType.Combat && room.Node.Type != RoomType.Champion)) continue;
                        Protect();
                        Player.Teleport(new Vector3(room.Interior.center.x, 0f, room.Interior.center.z), 0f);
                        yield return Wait(1.8f);
                        if (!fought)
                        {
                            fought = true;
                            var enemy = FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None).FirstOrDefault(e => e.IsAlive);
                            Check(enemy != null, "enemies spawn");
                            if (enemy != null)
                            {
                                var away = Player.transform.position - enemy.transform.position; away.y = 0f;
                                Player.Teleport(enemy.transform.position + away.normalized * 1.3f, Quaternion.LookRotation(-away).eulerAngles.y);
                                int kills = run.Context.Stats.kills;
                                var vitals = enemy.GetComponent<Health>();
                                int hp = vitals != null ? vitals.Current : -1;
                                yield return Click(MouseButton.Left, 3.5f);
                                Check(run.Context.Stats.kills > kills || vitals == null || vitals.Current < hp, "left mouse damages");
                                InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(K.Digit3));
                                yield return Wait(1f);
                                InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
                                Check(!Player.GetComponent<HeroSkill>().IsReady, "horns uses skill");
                                yield return Shot("fight_" + hero.id);
                                Check(!FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(a => a.isPlaying), "silent during a fight");
                            }
                        }
                        for (float until = Time.time + 40f; !room.Cleared && Time.time < until;)
                        {
                            foreach (var e in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None)) Hit(e, 9999);
                            Protect();
                            yield return Wait(0.3f);
                        }
                        Check(room.Cleared, "floor " + floor + " room " + room.Node.Id + " clears");
                    }
                    if (die) break;
                    if (floor < 3)
                    {
                        var exit = FindFirstObjectByType<DungeonPortal>();
                        Check(exit != null, "floor exit");
                        if (exit == null) break;
                        Player.Teleport(exit.transform.position - Vector3.forward * 1.5f, 0f);
                        yield return Wait(0.5f);
                        yield return Press(K.F, 0.3f, 1f);
                        Check(run.State == RunState.BoonChoice, "exit gives boon, got " + run.State);
                        yield return Press(K.Enter, 0.15f, 1.2f);
                    }
                    else
                    {
                        var room = builder.Rooms.FirstOrDefault(r => r.Node.Type == RoomType.Boss);
                        Check(room != null, "boss room");
                        if (room == null) break;
                        Protect();
                        Player.Teleport(new Vector3(room.Interior.center.x, 0f, room.Interior.min.z + 4f), 0f);
                        yield return Wait(4f);
                        Check(run.State == RunState.BossFight, "boss fight, got " + run.State);
                        for (float until = Time.time + 60f; run.State == RunState.BossFight && Time.time < until;)
                        {
                            foreach (var boss in FindObjectsByType<BossBrain>(FindObjectsSortMode.None)) Hit(boss, 60);
                            foreach (var e in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None)) Hit(e, 9999);
                            Protect();
                            yield return Wait(0.4f);
                        }
                        yield return Wait(2f);
                        Check(run.State == RunState.Victory, "victory, got " + run.State);
                    }
                }
                if (die)
                {
                    var health = Player.GetComponent<Health>();
                    typeof(Health).GetField("invulnerableUntil", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(health, 0f);
                    for (int i = 0; i < 20 && run.State != RunState.Death; i++)
                    {
                        health.ApplyDamage(new DamageInfo(3, Team.Enemy, DamageKind.Melee, Player.transform.position, Vector3.forward, 0f, null, false));
                        yield return Wait(1f);
                    }
                    Check(run.State == RunState.Death, "death, got " + run.State);
                }
                yield return Wait(1.5f);
                if (h == 0)
                {
                    yield return Shot("04_end");
                    yield return Press(K.RightArrow);
                    yield return Press(K.Enter, 0.15f, 1f);
                    Check(run.State == RunState.BoonChoice, "Run it back, got " + run.State);
                    Where("Dungeon");
                    yield return Press(K.Enter, 0.15f, 1f);
                    yield return Press(K.Escape, 0.1f, 0.6f);
                    for (int i = 0; i < 3; i++) yield return Press(K.DownArrow);
                    yield return Press(K.Enter, 0.15f, 1f);
                    Check(run.State == RunState.Hub, "pause Choose Hero, got " + run.State);
                }
                else
                {
                    yield return Press(K.Enter, 0.15f, 1f);
                    Check(run.State == RunState.Hub, "Choose Hero, got " + run.State);
                }
                Where("Hub");
                Check(Player.Hp == Player.MaxHp, $"restored {Player.Hp}/{Player.MaxHp}");
            }
            input.backgroundBehavior = background;
            input.editorInputBehaviorInPlayMode = editor;
            Check(!FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(a => a.isPlaying), "silent at the end");
            Log("DONE console=" + errors.Count);
        }
    }
}
#endif
