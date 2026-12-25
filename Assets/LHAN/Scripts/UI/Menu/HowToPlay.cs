using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon;
using LHAN.Dungeon.Interactables;
using LHAN.Player;
using LHAN.Tracking;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using K = UnityEngine.InputSystem.Key;
using Random = UnityEngine.Random;

namespace LHAN.UI
{
    /// <summary>
    /// Help ▸ How to Play: the game plays itself slowly, with captions and the keyboard on screen, from the hub to the end of
    /// floor 1. It only presses keys and moves the mouse, so everything it does a player can do. Esc stops it at any time.
    /// Nothing it does is saved, and the webcam stays out of it.
    /// </summary>
    [DefaultExecutionOrder(-950)] // sees Esc before the game does
    public sealed class HowToPlay : MonoBehaviour
    {
        private const float FirstFightSpeed = 0.6f;
        private static HowToPlay instance;
        public static bool Running => instance != null;
        /// <summary>For the automated checks.</summary>
        public static string Status { get; private set; } = "";

        private readonly HashSet<K> held = new HashSet<K>();
        private readonly HashSet<AttackType> explained = new HashSet<AttackType>();
        private TMP_Text text, keyText;
        private RectTransform panel;
        private RunManager run;
        private PlayerController player;
        private DungeonBuilder builder;
        private KeyboardWindow keyboard;
        private TrackingProfile profile;
        private InputSettings.BackgroundBehavior background;
        private bool keyboardWasOpen, ending, placedSmall;
        private RunState? placedFor;
        private float fightSpeed = FirstFightSpeed;

        public static void Begin()
        {
            if (Running || RunManager.Instance == null || SceneFlow.Busy) return;
            instance = new GameObject("HowToPlay").AddComponent<HowToPlay>();
        }

        public static void Stop() { if (instance != null) instance.End(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() { instance = null; Status = ""; }

        private void Start()
        {
            DontDestroyOnLoad(gameObject);
            run = RunManager.Instance;
            run.SetPractice(true);
            background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; // plays on while you look at another window
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            Application.runInBackground = true;
            var hub = TrackingInputHub.Instance;
            profile = hub.Profile;
            hub.SetProfile(TrackingProfile.CreateKeyboardOnly());
            foreach (var window in GameMenuBar.Instance.Windows) if (!(window is KeyboardWindow) && !window.IsSeparate) window.Hide();
            keyboard = GameMenuBar.Instance.Window<KeyboardWindow>();
            keyboardWasOpen = keyboard.Visible;
            var layer = UiFactory.CanvasLayer(transform, "Caption", 85).transform;
            var box = UiFactory.Image(layer, "Box", new Vector2(1080f, 118f), Vector2.zero, "panel_tooltip", UiTheme.Panel, true, true);
            panel = box.rectTransform;
            keyText = UiFactory.Text(panel, "Keys", "", new Vector2(1000f, 34f), new Vector2(0f, 26f), 26, UiTheme.Gold, TextAlignmentOptions.Center, true);
            text = UiFactory.Wrapped(UiFactory.Text(panel, "Text", "", new Vector2(1010f, 62f), new Vector2(0f, -18f), 23, UiTheme.Ink, TextAlignmentOptions.Center, true));
            Say("", "");
            MouseLook.Level();
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = Middle }); // aims straight ahead
            StartCoroutine(Play());
        }

        private void Update()
        {
            if (!ending && keyboard.Visible && placedFor != run.State) // once per screen, so you can drag it elsewhere
            {
                bool small = run.State == RunState.Loadout || run.State == RunState.AbilitySelect || run.State == RunState.BoonChoice;
                if (placedFor == null || small != placedSmall) keyboard.ShowAt(small ? new Vector2(1380f, 44f) : new Vector2(1257f, 470f), small ? 0.58f : 0.72f);
                placedFor = run.State;
                placedSmall = small;
            }
            // The demo itself never presses Esc, so this one is yours. Not while a menu is open: there Esc closes the menu.
            if (!ending && !UiInputGate.KeysTaken && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) End();
        }

        private void End()
        {
            if (ending) return;
            ending = true;
            StopAllCoroutines();
            StartCoroutine(PutBack());
        }

        /// <summary>Back to the hub with the player's own hero, keys and tracking.</summary>
        private IEnumerator PutBack()
        {
            ReleaseAll();
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = Middle });
            Say("", "Back to you.");
            yield return null; // the Esc that stopped it must not also pause the game
            yield return null;
            while (SceneFlow.Busy || UiInputGate.KeysTaken) yield return null;
            Time.timeScale = 1f;
            if (run.State != RunState.Title && run.State != RunState.Hub) run.BackToHub();
            for (float until = Time.realtimeSinceStartup + 10f; (SceneFlow.Busy || run.State != RunState.Hub && run.State != RunState.Title) && Time.realtimeSinceStartup < until;) yield return null;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            Status = "ended";
            if (run == null) return;
            held.Clear();
            Send();
            run.SetPractice(false);
            InputSystem.settings.backgroundBehavior = background;
            if (TrackingInputHub.Instance != null) TrackingInputHub.Instance.SetProfile(profile);
            if (keyboard == null) return;
            keyboard.EndShowAt(keyboardWasOpen);
        }

        // ---- output
        private void Say(string keys, string words)
        {
            keyText.text = keys;
            text.text = words;
            panel.gameObject.SetActive(words.Length > 0);
            Status = keys + " | " + words;
            bool side = run.State == RunState.Loadout, low = run.State == RunState.AbilitySelect || run.State == RunState.BoonChoice || run.State == RunState.Title;
            panel.sizeDelta = new Vector2(side ? 980f : 1080f, 118f);
            panel.anchoredPosition = side ? new Vector2(450f, -450f) : new Vector2(0f, low ? -470f : -340f);
        }

        // ---- input
        private void Send() { if (Keyboard.current != null) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(held.ToArray())); }
        private void Hold(K key, bool on) { if (on ? held.Add(key) : held.Remove(key)) Send(); }
        private void ReleaseAll() { held.Clear(); Send(); }
        /// <summary>Real seconds, standing still while the player has a menu open.</summary>
        private static IEnumerator Wait(float seconds)
        {
            for (float left = seconds; left > 0f;)
            {
                yield return null;
                if (!UiInputGate.KeysTaken) left -= Time.unscaledDeltaTime;
            }
        }

        /// <summary>Clear of the windows, and level with straight ahead.</summary>
        private static Vector2 Middle => new Vector2(Screen.width * 0.5f, Screen.height * 0.45f);

        private IEnumerator Tap(K key, float seconds = 0.18f, float after = 0.9f)
        {
            while (UiInputGate.KeysTaken) yield return null;
            Hold(key, true);
            yield return Wait(seconds);
            Hold(key, false);
            yield return Wait(after);
            while (SceneFlow.Busy) yield return null;
        }

        // ---- movement: the mouse turns, W walks
        private float Off(Vector3 target)
        {
            var to = target - player.transform.position;
            return Mathf.DeltaAngle(player.Yaw, Quaternion.LookRotation(new Vector3(to.x, 0f, to.z)).eulerAngles.y);
        }

        private float Flat(Vector3 target) => Vector2.Distance(new Vector2(target.x, target.z), new Vector2(player.transform.position.x, player.transform.position.z));

        /// <summary>Turns like a calm hand on the mouse: slower as it comes to rest.</summary>
        private void Steer(Vector3 target, float tolerance = 3f)
        {
            float off = Off(target);
            if (Mathf.Abs(off) > tolerance) MouseLook.Script(Mathf.Clamp(off * 5f, -130f, 130f) * Time.deltaTime);
        }

        private static IEnumerator Look(float degrees, float seconds)
        {
            for (float done = 0f; done < seconds;)
            {
                yield return null;
                if (UiInputGate.KeysTaken) continue;
                float dt = Mathf.Min(Time.unscaledDeltaTime, seconds - done);
                done += dt;
                MouseLook.Script(degrees * dt / seconds);
            }
        }

        private Vector3 Detour(Vector3 target)
        {
            var from = player.transform.position + Vector3.up * 0.7f;
            var to = target - player.transform.position;
            to.y = 0f;
            float reach = Mathf.Min(to.magnitude, 3.2f);
            int mask = (1 << LhanLayers.Wall) | (1 << LhanLayers.Cover);
            foreach (float angle in new[] { 0f, 25f, -25f, 45f, -45f, 65f, -65f, 90f, -90f })
            {
                var way = Quaternion.Euler(0f, angle, 0f) * to.normalized;
                if (!Physics.SphereCast(from, 0.45f, way, out _, reach, mask, QueryTriggerInteraction.Ignore)) return player.transform.position + way * Mathf.Max(reach, 1f);
            }
            return target;
        }

        private bool Fighting => player != null && player.IsAlive && EnemyBrain.Alive.Any(e => e != null && e.IsAlive);

        private IEnumerator WalkTo(Vector3 target, float close = 1.2f, bool stopForFight = true, float limit = 40f)
        {
            float until = Time.time + limit, checkAt = Time.time + 1.6f;
            var was = player.transform.position;
            while (Flat(target) > close && Time.time < until && player.IsAlive && !(stopForFight && Fighting))
            {
                if (UiInputGate.KeysTaken) { ReleaseAll(); yield return null; continue; }
                var aim = Detour(target);
                Steer(aim);
                Hold(K.W, Mathf.Abs(Off(aim)) < 28f);
                if (Time.time > checkAt)
                {
                    if (Vector3.Distance(was, player.transform.position) < 0.5f && held.Contains(K.W)) yield return Tap(Random.value < 0.5f ? K.Q : K.E, 0.12f, 0.3f);
                    was = player.transform.position;
                    checkAt = Time.time + 1.6f;
                }
                yield return null;
            }
            ReleaseAll();
            yield return Wait(0.3f);
        }

        // ---- the show
        private IEnumerator Play()
        {
            keyboard.ShowAt(new Vector2(1257f, 470f), 0.72f);
            if (run.State == RunState.Title)
            {
                Say("ENTER", "I will play, and you watch the keys light up on the right. Press Esc to stop at any time.");
                yield return Wait(6f);
                Say("ENTER", "This is the title screen. The arrows choose the dungeon or the campaign, and Enter starts it.");
                yield return Wait(3f);
                if (PlayerPrefs.GetInt(LHAN.Campaign.CampaignSave.KeyLastMode, 1) != 0) yield return Tap(K.UpArrow, 0.2f, 1f);
                yield return Tap(K.Enter, 0.2f, 1f);
            }
            else
            {
                if (run.State != RunState.Hub) { Time.timeScale = 1f; run.EnterHub(); } // also out of a campaign battle
                Say("", "I will play, and you watch the keys light up on the right. Press Esc to stop at any time.");
                yield return Wait(6f);
            }
            while (run.State != RunState.Hub || SceneFlow.Busy) yield return null;
            yield return Wait(0.6f);
            player = FindFirstObjectByType<PlayerController>();

            Say("", "The hub. The other heroes stand around you; hold F next to one to play as them. The purple circle starts a run.");
            yield return Wait(4.5f);
            Say("MOUSE", "Move the mouse to turn and look around. Your blows and shots go where you face.");
            yield return Wait(1.5f);
            yield return Look(-60f, 1.4f);
            yield return Wait(0.5f);
            yield return Look(60f, 1.4f);
            yield return Wait(0.8f);
            Say("W  A  S  D", "W walks forward, S backwards, A and D step to the side. Hold Shift with W to run.");
            yield return Wait(1.5f);
            foreach (var step in new[] { K.A, K.D, K.S, K.W }) yield return Tap(step, 0.55f, 0.6f);
            Say("MOUSE  +  W", "Now I turn towards the purple circle and walk to it.");
            yield return Wait(2f);
            var start = FindFirstObjectByType<StartPortal>().transform.position;
            yield return WalkTo(start, 2f, false);
            Say("HOLD F", "At the circle, hold F for a second. A short tap does nothing here.");
            yield return Wait(3f);
            Hold(K.F, true);
            for (float until = Time.realtimeSinceStartup + 4f; run.State == RunState.Hub && Time.realtimeSinceStartup < until;) yield return null;
            ReleaseAll();
            if (run.State != RunState.Loadout) { yield return Fail("loadout"); yield break; }

            yield return Wait(0.6f);
            Say("RIGHT ARROW", "Choose your gear. Left and Right change the look; it does not change your strength.");
            yield return Wait(3f);
            for (int i = 0; i < 3; i++) yield return Tap(K.RightArrow, 0.15f, 1.2f);
            Say("DOWN ARROW", "Down goes to the melee weapon. A slow weapon hits harder.");
            yield return Wait(1.2f);
            yield return Tap(K.DownArrow, 0.15f, 1.6f);
            Say("DOWN ARROW", "Down again: the ranged weapon.");
            yield return Tap(K.DownArrow, 0.15f, 2f);
            Say("ENTER", "Enter continues.");
            yield return Wait(1.6f);
            yield return Tap(K.Enter, 0.2f, 0.8f);

            Say("ENTER", "Pick one hero skill for the run. In a fight you use it with key 3.");
            yield return Wait(4.5f);
            yield return Tap(K.Enter, 0.2f, 1.2f);
            Say("ENTER", "Pick a boon, a bonus that lasts the whole run.");
            yield return Wait(4.5f);
            yield return Tap(K.Enter, 0.2f, 1.2f);
            while (run.State != RunState.FloorPlay || SceneFlow.Busy) yield return null;
            player = FindFirstObjectByType<PlayerController>();
            builder = FindFirstObjectByType<DungeonBuilder>();

            Say("", "Floor 1. Top left: green is health, yellow is stamina for blocking, dodging blows and shooting.");
            yield return Wait(5.5f);
            Say("", "Top right: the map. The orange mark is you. The goal is to reach the exit room.");
            yield return Wait(5f);

            var here = builder.Rooms.First(r => r.Node.Type == RoomType.Spawn);
            int fights = 0;
            foreach (var room in Route())
            {
                Say("MOUSE  +  W", fights == 0 ? "I walk through the open doorway into the next room." : "On to the next room.");
                yield return Travel(here, room);
                here = room;
                if (!player.IsAlive) break;
                yield return Wait(0.8f);
                if (Fighting || room.Node.Type == RoomType.Combat || room.Node.Type == RoomType.Champion)
                {
                    yield return Fight(room, fights++);
                    if (!player.IsAlive) break;
                    if (fights == 1) yield return OtherMoves();
                }
                var chest = FindObjectsByType<Chest>(FindObjectsSortMode.None).Where(c => !c.IsOpen && room.Interior.Contains(c.transform.position))
                    .OrderBy(c => Flat(c.transform.position)).FirstOrDefault();
                if (chest == null) continue;
                Say("TAP F", "A chest. Walk up to it and tap F.");
                yield return WalkTo(chest.transform.position, 1.8f);
                yield return Wait(0.6f);
                yield return Tap(K.F, 0.25f, 1.6f);
            }
            if (!player.IsAlive)
            {
                Say("", "I lost all my health, so the run is over. You start again from the hub.");
                yield return Wait(6f);
                End();
                yield break;
            }
            var exit = FindFirstObjectByType<DungeonPortal>();
            if (exit == null) { yield return Fail("exit"); yield break; }
            Say("TAP F", "The exit portal. Tap F to go down to the next floor.");
            yield return WalkTo(exit.transform.position, 1.8f, false);
            yield return Wait(1.5f);
            yield return Tap(K.F, 0.25f, 1.2f);
            if (run.State != RunState.BoonChoice) { yield return Fail("boon after floor"); yield break; }
            Say("LEFT / RIGHT,  ENTER", "Every floor gives another boon. Left and Right move, Enter takes it.");
            yield return Wait(3f);
            yield return Tap(K.RightArrow, 0.15f, 2f);
            yield return Tap(K.Enter, 0.2f, 1.5f);
            Say("", "Floor 2 works the same way, with harder rooms. Floor 3 ends with a boss. Beat the boss to win the run.");
            yield return Wait(7f);
            Say("ESC   F1   F2", "In your own run, Esc pauses, F1 shows all controls and F2 opens the menu bar. Option frees the mouse pointer. Your turn!");
            yield return Wait(6f);
            Status = "finished";
            End();
        }

        private IEnumerator Fail(string where)
        {
            Debug.LogWarning("[LHAN] How to Play stopped at " + where + " in state " + run.State);
            Say("", "Something got in the way, so I stop here. Your turn!");
            yield return Wait(4f);
            End();
        }

        /// <summary>Main path from the start to the exit, in walking order, with side rooms next to it that hold a chest.</summary>
        private List<RoomRuntime> Route()
        {
            var plan = builder.Plan;
            var from = new Dictionary<int, int> { [plan.Spawn.Id] = -1 };
            var queue = new Queue<int>();
            queue.Enqueue(plan.Spawn.Id);
            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                foreach (var (a, b) in plan.Edges)
                {
                    int next = a == at ? b : b == at ? a : -1;
                    if (next < 0 || from.ContainsKey(next)) continue;
                    from[next] = at;
                    queue.Enqueue(next);
                }
            }
            var path = new List<RoomRuntime>();
            for (int id = plan.Exit.Id; id != plan.Spawn.Id; id = from[id]) path.Insert(0, builder.Rooms.First(r => r.Node.Id == id));
            return path;
        }

        private IEnumerator Travel(RoomRuntime a, RoomRuntime b)
        {
            Vector3 from = a.Interior.center, to = b.Interior.center;
            // Doors lie on the line between room centres: aim for our side of the door, then the other side.
            var way = (to - from).normalized;
            Vector3 Side(RoomRuntime room, Vector3 direction, float inside)
            {
                var half = room.Interior.extents;
                float reach = Mathf.Abs(direction.x) > Mathf.Abs(direction.z) ? half.x : half.z;
                return room.Interior.center + direction * (reach - inside);
            }
            yield return WalkTo(Side(a, way, 2f), 1.3f);
            yield return WalkTo(Side(b, -way, 4f), 1.5f);
        }

        /// <summary>The moves the first fight did not need, shown in the empty room.</summary>
        private IEnumerator OtherMoves()
        {
            Say("HOLD L", "The room is empty, so here are your other moves. Hold L, or the right mouse button, to draw your ranged weapon and shoot. Each shot costs yellow stamina.");
            yield return Wait(3f);
            yield return Tap(K.L, 1.6f, 1.5f);
            Say("HOLD K", "Hold K or C to block. It stops every kind of blow from the front, but each one costs yellow stamina.");
            yield return Wait(1f);
            yield return Tap(K.K, 2.5f, 1f);
            Say("1   2   3", "Hold 1 to swap weapons, 2 to drink your potion, 3 for the hero skill. Save the last two for a hard fight.");
            yield return Wait(6f);
        }

        private IEnumerator Fight(RoomRuntime room, int number)
        {
            for (float until = Time.time + 3f; !Fighting && Time.time < until && !room.Cleared;) yield return null;
            if (!Fighting) yield break;
            fightSpeed = number == 0 ? FirstFightSpeed : 1f;
            Time.timeScale = fightSpeed;
            Say("", number == 0 ? "Enemies! The doors lock until all of them are beaten. I slowed this first fight down for you." : "Another fight, now at full speed. Wait, answer the blow, then hit back.");
            float quietUntil = Time.realtimeSinceStartup + 3.5f, swingAt = 0f, lookAgain = 0f;
            int blow = 0;
            bool toldAttack = false, showBlock = number == 1;
            EnemyBrain target = null;
            while (player.IsAlive && !room.Cleared)
            {
                if (UiInputGate.KeysTaken) { ReleaseAll(); yield return null; continue; } // a menu is open and time stands still
                Time.timeScale = fightSpeed;
                var enemies = EnemyBrain.Alive.Where(e => e != null && e.IsAlive).ToList();
                var threat = enemies.Where(e => e.Current == EnemyBrain.State.Windup && Flat(e.transform.position) < 4.5f).OrderBy(e => e.TimeLeft).FirstOrDefault();
                if (enemies.Count == 0) { ReleaseAll(); yield return null; continue; }
                if (target == null || !target.IsAlive || Time.time > lookAgain)
                {
                    target = enemies.OrderBy(e => Flat(e.transform.position)).First();
                    lookAgain = Time.time + 1.5f;
                }
                if (threat != null)
                {
                    Hold(K.W, false);
                    Steer(threat.transform.position, 5f);
                    if (showBlock && threat.Def.melee.Length > 0 && threat.TimeLeft < 0.45f && Mathf.Abs(Off(threat.transform.position)) < 45f)
                    {
                        showBlock = false;
                        ReleaseAll();
                        Say("HOLD K", "This time I block instead. Watch the yellow bar drop.");
                        quietUntil = Time.realtimeSinceStartup + 3f;
                        yield return Tap(K.K, 1.1f, 0.2f);
                        continue;
                    }
                    if (threat.TimeLeft < 0.18f)
                    {
                        ReleaseAll();
                        bool blade = threat.Def.melee.Length > 0;
                        var type = threat.CurrentAttack.type;
                        var key = !blade ? K.E : type == AttackType.Slash ? K.X : type == AttackType.Sweep ? K.Space : K.E;
                        if (blade && explained.Add(type) || Time.realtimeSinceStartup > quietUntil)
                        {
                            Say(key == K.Space ? "SPACE" : key.ToString(), !blade ? "It shoots or explodes: dash out of the way." : type == AttackType.Slash ? "A wide swing: duck under it."
                                : type == AttackType.Sweep ? "A low sweep at the legs: jump over it." : type == AttackType.Overhead ? "An overhead blow: dash to the side." : "A straight thrust: dash to the side.");
                            quietUntil = Time.realtimeSinceStartup + 2.2f;
                        }
                        yield return Tap(key, 0.1f, 0.35f);
                    }
                    yield return null;
                    continue;
                }
                float distance = Flat(target.transform.position);
                var aim = distance > 2.2f ? Detour(target.transform.position) : target.transform.position;
                Steer(aim, distance < 2.5f ? 5f : 3f);
                Hold(K.W, distance > 1.75f && Mathf.Abs(Off(aim)) < 30f);
                var weapon = player.GetComponent<WeaponRunner>();
                if (distance <= 2.1f && Mathf.Abs(Off(target.transform.position)) < 28f && weapon.Phase == WeaponRunner.SwingPhase.None && Time.time > swingAt)
                {
                    swingAt = Time.time + 0.25f;
                    int kind = blow++ % 3;
                    if (!toldAttack && number == 0 || Time.realtimeSinceStartup > quietUntil)
                    {
                        toldAttack = blow >= 3;
                        Say(kind == 0 ? "J" : kind == 1 ? "U" : "I", kind == 0 ? "He is open: J slashes. The left mouse button does the same." : kind == 1 ? "U thrusts, with a longer reach. The wheel up does the same." : "I strikes from above. The wheel down does the same.");
                        quietUntil = Time.realtimeSinceStartup + 1.8f;
                    }
                    yield return Tap(kind == 0 ? K.J : kind == 1 ? K.U : K.I, 0.15f, 0.05f);
                }
                yield return null;
            }
            ReleaseAll();
            Time.timeScale = 1f;
            if (!player.IsAlive) yield break;
            Say("", $"Room cleared. I have {player.Hp} of {player.MaxHp} health left, and the doors are open again.");
            yield return Wait(3.5f);
        }
    }
}
