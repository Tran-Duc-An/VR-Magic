using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CyclingToWalking.HandSpells.EditorTools
{
    /// <summary>
    /// One-click setup for the isolated Hand Spells module:
    ///  - default data assets (elements + fusions, reactions, seals + movesets, strokes, relations,
    ///    techniques, two-hand abilities, spell book)
    ///  - a standalone test scene (simulated hands, targets, post-processing)
    /// Existing assets are never overwritten, so tuning done in the Inspector survives re-runs.
    /// Nothing here touches the main project's scenes or build settings.
    /// </summary>
    public static class HandSpellsSetup
    {
        private const string Root = "Assets/HandSpells";
        private const string Data = Root + "/Data";
        private const string Art = Root + "/Art";
        public const string ScenePath = Root + "/Scenes/HandSpellTest.unity";
        public const string ArenaPath = Root + "/Scenes/HandSpellArena.unity";
        private const string Env = "Assets/Environment";
        private const string EnvMats = Env + "/Scenarios/Materials";

        [MenuItem("Tools/Hand Spells/Create Default Assets")]
        public static void CreateDefaultAssetsMenu()
        {
            CreateDefaultAssets();
            AssetDatabase.SaveAssets();
            Debug.Log("[HandSpells] Default assets ready in " + Data);
        }

        [MenuItem("Tools/Hand Spells/Build Test Scene")]
        public static void BuildTestSceneMenu() => BuildSceneMenu(ScenePath, false);

        [MenuItem("Tools/Hand Spells/Build Arena Scene (realistic)")]
        public static void BuildArenaSceneMenu() => BuildSceneMenu(ArenaPath, true);

        private static void BuildSceneMenu(string path, bool arena)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogError("[HandSpells] Save or discard changes in the open scene(s) first; " +
                                   "building the test scene replaces the open scene.");
                    return;
                }
            }
            // New scene first: opening a scene in Single mode unloads unused assets, which would
            // turn references loaded before it into destroyed (null) objects.
            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var lib = CreateDefaultAssets();
            BuildScene(lib, scene, path, arena);
            AssetDatabase.SaveAssets();
            Debug.Log("[HandSpells] Scene built: " + path);
        }

        #region Assets

        public class Library
        {
            public ElementDef Fire, Wind, Lightning, Earth, Water, Light;
            public ElementDef[] BaseElements;
            public HandPoseDef[] Poses; // armable seals
            public BimanualRelationDef[] Relations;
            public SpellBook Book;
        }

        public static Library CreateDefaultAssets()
        {
            var lib = new Library();

            // ---------- Elements: look + traits ----------
            lib.Fire = Element("Fire", new Color(4f, 3.2f, 1.8f), new Color(3f, 1.1f, 0.2f), new Color(2f, 0.25f, 0.05f),
                1.2f, 0.6f, 0f, false, ElementSound.Crackle, 1f, e =>
                {
                    e.damageMul = 1.1f; e.explodeRadius = 1.8f;
                    e.statuses = new[] { new StatusApply(StatusKind.Burn, 3f, 6f) };
                });
            lib.Water = Element("Water", new Color(2.2f, 3f, 3.5f), new Color(0.3f, 1.4f, 3.5f), new Color(0.2f, 0.6f, 2.5f),
                -0.6f, 0.8f, 0f, false, ElementSound.Splash, 1f, e =>
                {
                    e.knockbackMul = 1.6f; e.gravity = 9f; e.speedMul = 0.9f;
                    e.statuses = new[] { new StatusApply(StatusKind.Wet, 6f), new StatusApply(StatusKind.Slow, 2f) };
                });
            lib.Earth = Element("Earth", new Color(2f, 1.5f, 0.8f), new Color(1.6f, 0.8f, 0.25f), new Color(0.9f, 0.5f, 0.2f),
                -0.8f, 0.2f, 0f, true, ElementSound.Rumble, 1f, e =>
                {
                    e.solid = true; e.damageMul = 1.25f; e.speedMul = 0.75f; e.knockbackMul = 1.3f; e.gravity = 4f;
                    e.debrisColor = new Color(0.35f, 0.27f, 0.2f);
                    e.statuses = new[] { new StatusApply(StatusKind.Stun, 0.8f) };
                });
            lib.Wind = Element("Wind", new Color(2.5f, 3f, 3f), new Color(0.6f, 2.2f, 1.8f), new Color(0.3f, 1.2f, 1.6f),
                0.2f, 2.2f, 0f, false, ElementSound.Whoosh, 1.3f, e =>
                {
                    e.speedMul = 1.6f; e.pierce = true; e.knockbackMul = 1.8f; e.damageMul = 0.85f;
                    e.statuses = new[] { new StatusApply(StatusKind.Gust, 1f) };
                });
            lib.Lightning = Element("Lightning", new Color(3f, 3.5f, 4.5f), new Color(1.2f, 1.4f, 4.5f), new Color(2.2f, 0.6f, 4f),
                0f, 0.3f, 1f, false, ElementSound.Zap, 1f, e =>
                {
                    e.speedMul = 2.2f; e.chain = 2; e.chainRange = 4.5f; e.damageMul = 0.95f;
                    e.statuses = new[] { new StatusApply(StatusKind.Shock, 2f, 3f) };
                });
            lib.Light = Element("Light", new Color(4f, 4f, 3.5f), new Color(3.5f, 2.8f, 1.2f), new Color(3f, 3f, 3f),
                0.6f, 0.4f, 0f, false, ElementSound.Chime, 1f, e =>
                {
                    e.homing = 0.7f; e.damageMul = 0.9f;
                    e.statuses = new[] { new StatusApply(StatusKind.Blind, 3f) };
                });
            lib.BaseElements = new[] { lib.Fire, lib.Water, lib.Earth, lib.Wind, lib.Lightning, lib.Light };

            // ---------- Fusions: 15 hybrid elements ----------
            var table = Asset<FusionTable>(Data + "/FusionTable.asset", out bool tableNew);
            void Fuse(ElementDef a, ElementDef b, string name, Color glow, Color accent, ElementSound sound, System.Action<ElementDef> traits)
            {
                Color core = Color.Lerp(glow, Color.white * 4f, 0.45f);
                var f = Element(name, core, glow, accent, (a.upwardDrift + b.upwardDrift) * 0.5f,
                    Mathf.Max(a.turbulence, b.turbulence), Mathf.Max(a.jitter, b.jitter), a.solidDebris || b.solidDebris, sound, 1f,
                    e => { e.parentA = a; e.parentB = b; e.debrisColor = Color.Lerp(a.debrisColor, b.debrisColor, 0.5f); traits(e); },
                    "Fusions/");
                if (tableNew) table.entries.Add(new FusionTable.Entry { a = a, b = b, result = f });
            }
            Fuse(lib.Fire, lib.Water, "Steam", new Color(2.5f, 2.5f, 2.6f), new Color(1.5f, 1.2f, 1.4f), ElementSound.Splash, e =>
                { e.explodeRadius = 1.5f; e.statuses = new[] { new StatusApply(StatusKind.Blind, 2.5f), new StatusApply(StatusKind.Burn, 2f, 4f) }; });
            Fuse(lib.Fire, lib.Earth, "Magma", new Color(3.5f, 0.9f, 0.1f), new Color(1.2f, 0.2f, 0.02f), ElementSound.Rumble, e =>
                { e.solid = true; e.linger = 4f; e.explodeRadius = 1.2f; e.gravity = 4f; e.speedMul = 0.8f; e.damageMul = 1.2f;
                  e.statuses = new[] { new StatusApply(StatusKind.Burn, 4f, 8f) }; });
            Fuse(lib.Fire, lib.Wind, "Firestorm", new Color(3.2f, 1.6f, 0.3f), new Color(2.5f, 0.6f, 0.1f), ElementSound.Whoosh, e =>
                { e.pierce = true; e.explodeRadius = 1.5f; e.speedMul = 1.4f; e.knockbackMul = 1.4f;
                  e.statuses = new[] { new StatusApply(StatusKind.Burn, 3f, 6f), new StatusApply(StatusKind.Gust, 1f) }; });
            Fuse(lib.Fire, lib.Lightning, "Plasma", new Color(3.5f, 1.2f, 3.5f), new Color(2.5f, 0.6f, 1.2f), ElementSound.Zap, e =>
                { e.explodeRadius = 2f; e.chain = 2; e.speedMul = 1.6f; e.damageMul = 1.3f;
                  e.statuses = new[] { new StatusApply(StatusKind.Burn, 2f, 5f), new StatusApply(StatusKind.Shock, 2f, 3f) }; });
            Fuse(lib.Fire, lib.Light, "Solar", new Color(4f, 2.6f, 0.6f), new Color(3f, 1.4f, 0.3f), ElementSound.Chime, e =>
                { e.homing = 0.5f; e.explodeRadius = 1.5f; e.damageMul = 1.15f;
                  e.statuses = new[] { new StatusApply(StatusKind.Burn, 3f, 6f), new StatusApply(StatusKind.Blind, 2f) }; });
            Fuse(lib.Water, lib.Earth, "Mud", new Color(0.9f, 0.6f, 0.3f), new Color(0.5f, 0.35f, 0.2f), ElementSound.Splash, e =>
                { e.solid = true; e.linger = 3f; e.gravity = 6f; e.speedMul = 0.8f;
                  e.statuses = new[] { new StatusApply(StatusKind.Root, 2.5f), new StatusApply(StatusKind.Slow, 4f) }; });
            Fuse(lib.Water, lib.Wind, "Ice", new Color(1.2f, 2.8f, 3.5f), new Color(0.6f, 1.6f, 3f), ElementSound.Chime, e =>
                { e.pierce = true; e.speedMul = 1.3f; e.damageMul = 1.1f;
                  e.statuses = new[] { new StatusApply(StatusKind.Freeze, 2f) }; });
            Fuse(lib.Water, lib.Lightning, "Thunder", new Color(0.8f, 1.6f, 4.5f), new Color(1.5f, 0.8f, 4f), ElementSound.Zap, e =>
                { e.chain = 3; e.chainRange = 5f; e.speedMul = 1.8f; e.knockbackMul = 1.2f;
                  e.statuses = new[] { new StatusApply(StatusKind.Wet, 4f), new StatusApply(StatusKind.Shock, 2f, 3f) }; });
            Fuse(lib.Water, lib.Light, "Holy Water", new Color(2f, 3f, 3.5f), new Color(3f, 2.6f, 1.5f), ElementSound.Chime, e =>
                { e.homing = 0.6f; e.gravity = 4f; e.knockbackMul = 1.3f;
                  e.statuses = new[] { new StatusApply(StatusKind.Wet, 5f), new StatusApply(StatusKind.Blind, 2.5f) }; });
            Fuse(lib.Earth, lib.Wind, "Sandstorm", new Color(2.2f, 1.6f, 0.7f), new Color(1.2f, 0.9f, 0.4f), ElementSound.Whoosh, e =>
                { e.pierce = true; e.linger = 3f; e.knockbackMul = 1.4f;
                  e.statuses = new[] { new StatusApply(StatusKind.Blind, 3f), new StatusApply(StatusKind.Slow, 3f) }; });
            Fuse(lib.Earth, lib.Lightning, "Magnet", new Color(1.6f, 1.2f, 3f), new Color(1f, 0.5f, 1.8f), ElementSound.Zap, e =>
                { e.solid = true; e.knockbackMul = -1.2f; e.chain = 1; e.damageMul = 1.1f;
                  e.statuses = new[] { new StatusApply(StatusKind.Shock, 2f, 3f), new StatusApply(StatusKind.Stun, 0.6f) }; });
            Fuse(lib.Earth, lib.Light, "Crystal", new Color(2.5f, 1.8f, 3.5f), new Color(3f, 2.6f, 3.6f), ElementSound.Chime, e =>
                { e.solid = true; e.homing = 0.5f; e.damageMul = 1.2f; e.debrisColor = new Color(0.7f, 0.6f, 0.85f);
                  e.statuses = new[] { new StatusApply(StatusKind.Blind, 2f), new StatusApply(StatusKind.Stun, 0.8f) }; });
            Fuse(lib.Wind, lib.Lightning, "Tempest", new Color(1f, 2.5f, 4f), new Color(0.6f, 2f, 2.5f), ElementSound.Zap, e =>
                { e.chain = 5; e.chainRange = 6f; e.speedMul = 2f; e.pierce = true; e.knockbackMul = 1.5f;
                  e.statuses = new[] { new StatusApply(StatusKind.Shock, 2f, 3f), new StatusApply(StatusKind.Gust, 1f) }; });
            Fuse(lib.Wind, lib.Light, "Aurora", new Color(1.5f, 3.5f, 2.5f), new Color(2.5f, 1.2f, 3.5f), ElementSound.Chime, e =>
                { e.homing = 0.8f; e.pierce = true; e.speedMul = 1.4f;
                  e.statuses = new[] { new StatusApply(StatusKind.Gust, 1f), new StatusApply(StatusKind.Blind, 2f) }; });
            Fuse(lib.Lightning, lib.Light, "Radiant", new Color(3.5f, 3.5f, 4.5f), new Color(3f, 2.5f, 1f), ElementSound.Zap, e =>
                { e.pierce = true; e.homing = 0.4f; e.chain = 1; e.speedMul = 2.5f; e.damageMul = 1.1f;
                  e.statuses = new[] { new StatusApply(StatusKind.Shock, 2f, 3f), new StatusApply(StatusKind.Blind, 2f) }; });
            EditorUtility.SetDirty(table);

            // ---------- Reactions ----------
            var reactions = new[]
            {
                Reaction("Electrocute", StatusKind.Wet, StatusKind.Shock, 20f, 3.5f, true, new StatusApply(StatusKind.Stun, 1.2f), true, new Color(1.5f, 1.5f, 4.5f)),
                Reaction("Steam", StatusKind.Burn, StatusKind.Wet, 10f, 0f, true, new StatusApply(StatusKind.Blind, 2f), true, new Color(2.5f, 2.5f, 2.5f)),
                Reaction("Wildfire", StatusKind.Burn, StatusKind.Gust, 8f, 4f, true, new StatusApply(StatusKind.Burn, 3f, 6f), false, new Color(3.5f, 1.2f, 0.2f)),
                Reaction("Shatter", StatusKind.Freeze, StatusKind.Stun, 35f, 0f, false, default, true, new Color(1.5f, 3f, 4f)),
                Reaction("Overload", StatusKind.Shock, StatusKind.Burn, 18f, 2.5f, false, default, true, new Color(3.5f, 1f, 3.5f)),
            };

            // ---------- Strokes (pure kinematics, shared by every seal) ----------
            var push = Motion("Push Forward", MotionSubject.Hand, Vector3.forward, false, 0.25f, 1.4f);
            var up = Motion("Swing Up", MotionSubject.Hand, Vector3.up, false, 0.25f, 1.4f);
            var sweep = Motion("Sweep Side", MotionSubject.Hand, Vector3.right, true, 0.35f, 1.5f);
            var slam = Motion("Slam Down", MotionSubject.Hand, Vector3.down, false, 0.32f, 1.4f);
            var pull = Motion("Pull Back", MotionSubject.Hand, Vector3.back, false, 0.2f, 1.2f);
            var press = Motion("Press Down", MotionSubject.Hand, Vector3.down, false, 0.2f, 0.35f, 0.9f);
            var flick = Motion("Flick Up", MotionSubject.Hand, Vector3.up, false, 0.15f, 1.6f, 0.2f);
            var apart = Motion("Separate", MotionSubject.Separation, Vector3.right, false, 0.3f, 1.8f);
            var clap = Motion("Clap", MotionSubject.Separation, Vector3.left, false, 0.25f, 1.5f);

            var joined = Relation("Joined", new Vector2(0f, 0.2f));
            lib.Relations = new[] { joined, Relation("Apart", new Vector2(0.3f, 1.2f)) };

            // ---------- Techniques (element-free) ----------
            var bolt = Tech("Bolt", TechniqueKind.Projectile, 16f, 4f, 1.2f, 35f, t => { t.speed = 16f; });
            var pillar = Tech("Pillar", TechniqueKind.Area, 18f, 0f, 1.0f, 12f, t => { t.areaStyle = AreaStyle.Pillar; });
            var impact = Tech("Impact", TechniqueKind.Area, 20f, 5f, 2.2f, 3f, t => { t.areaStyle = AreaStyle.Burst; t.target = TargetMode.AheadGround; });
            var nova = Tech("Nova", TechniqueKind.Area, 14f, 6f, 4.5f, 0f, t => { t.areaStyle = AreaStyle.Nova; t.target = TargetMode.Self; });
            var wave = Tech("Wave", TechniqueKind.Cone, 12f, 7f, 1f, 7f, t => { t.angle = 30f; t.duration = 0.35f; });
            var sweepT = Tech("Sweep", TechniqueKind.Sweep, 10f, 6f, 1.3f, 5.5f, t => { t.angle = 80f; t.size = 1.2f; });
            var ward = Tech("Ward", TechniqueKind.Shield, 0f, 6f, 1.3f, 2f, t => { t.duration = 3f; t.target = TargetMode.AheadGround; });
            var lance = Tech("Lance", TechniqueKind.Beam, 22f, 3f, 0.5f, 9f, t => { t.duration = 0.15f; t.size = 0.6f; });
            var blade = Tech("Blade", TechniqueKind.Sweep, 14f, 3f, 1.1f, 6.5f, t => { t.angle = 75f; });
            var strike = Tech("Strike", TechniqueKind.Area, 24f, 4f, 1.8f, 20f, t => { t.areaStyle = AreaStyle.SkyStrike; t.delay = 0.15f; });
            var ring = Tech("Ring", TechniqueKind.Area, 14f, 2f, 1.4f, 12f, t => { t.areaStyle = AreaStyle.Ring; t.count = 8; });
            var rise = Tech("Rise", TechniqueKind.Wall, 12f, 4f, 0.9f, 4.2f, t => { t.count = 5; t.duration = 3f; });
            var orb = Tech("Orb", TechniqueKind.Projectile, 26f, 6f, 2.0f, 30f, t => { t.speed = 9f; t.size = 1.8f; });
            var quake = Tech("Quake", TechniqueKind.Area, 14f, 3f, 1.3f, 10f, t => { t.areaStyle = AreaStyle.Quake; t.count = 7; });
            var zone = Tech("Zone", TechniqueKind.Area, 10f, 0f, 2.2f, 12f, t => { t.areaStyle = AreaStyle.Zone; t.duration = 4f; });
            var geyser = Tech("Geyser", TechniqueKind.Area, 20f, 0f, 1.6f, 12f, t => { t.areaStyle = AreaStyle.Pillar; t.delay = 0.4f; });
            var vortex = Tech("Vortex", TechniqueKind.Vortex, 14f, 6f, 2.2f, 10f, t => { t.duration = 1.6f; });
            var arrow = Tech("Arrow", TechniqueKind.Projectile, 18f, 3f, 0.8f, 40f, t => { t.speed = 26f; t.size = 0.6f; t.homing = 0.3f; });
            var flash = Tech("Flash", TechniqueKind.Cone, 8f, 1f, 1f, 6f, t => { t.angle = 45f; t.duration = 0.12f; });
            var tether = Tech("Tether", TechniqueKind.Projectile, 10f, 0f, 0.6f, 20f, t => { t.speed = 22f; t.size = 0.5f; t.pull = true; });
            var rake = Tech("Rake", TechniqueKind.Sweep, 8f, 2f, 1f, 4f, t => { t.count = 3; t.angle = 60f; t.size = 0.7f; });
            var shot = Tech("Shot", TechniqueKind.Projectile, 7f, 2f, 0.6f, 35f, t => { t.speed = 28f; t.size = 0.45f; t.count = 3; t.interval = 0.12f; t.spreadDeg = 3f; });

            var detonate = Tech("Detonate", TechniqueKind.Area, 30f, 7f, 2.6f, 15f, t => { t.areaStyle = AreaStyle.Burst; t.delay = 0.35f; });
            var crush = Tech("Crush", TechniqueKind.Crush, 32f, 0f, 1.2f, 12f, t => { t.duration = 0.8f; });
            var beam = Tech("Beam", TechniqueKind.Beam, 30f, 1.2f, 0.7f, 25f, t => { t.duration = 1f; t.delay = 0.18f; });
            var dome = Tech("Dome", TechniqueKind.Shield, 6f, 8f, 2.2f, 0f, t => { t.duration = 4f; t.target = TargetMode.Self; });
            var cataclysm = Tech("Cataclysm", TechniqueKind.Area, 30f, 6f, 2.2f, 15f, t => { t.areaStyle = AreaStyle.SkyStrike; t.count = 5; t.delay = 0.2f; });
            var storm = Tech("Storm", TechniqueKind.Vortex, 20f, 6f, 2.5f, 12f, t => { t.duration = 3f; t.speed = 3f; });
            var cross = Tech("Cross", TechniqueKind.Sweep, 22f, 5f, 1.3f, 7f, t => { t.count = 2; t.angle = 80f; t.size = 1.3f; });
            var greatbow = Tech("Greatbow", TechniqueKind.Projectile, 40f, 8f, 1.6f, 45f, t => { t.speed = 30f; t.size = 2f; t.pierce = true; });

            // ---------- Seals + their one-hand movesets ----------
            //                                              Thumb            Index            Middle           Ring             Pinky
            var openHand = Pose("Open Hand", PalmFacing.Any, R(0f, 0.15f), R(0f, 0.15f), R(0f, 0.15f), R(0f, 0.15f), R(0f, 0.15f));
            openHand.armable = false;
            EditorUtility.SetDirty(openHand);

            var fist = Pose("Fist", PalmFacing.Any,         R(0.5f, 1f),   R(0.75f, 1f),  R(0.75f, 1f),  R(0.75f, 1f),  R(0.75f, 1f));
            var palm = Pose("Open Palm", PalmFacing.Forward, R(0f, 0.25f),  R(0f, 0.25f),  R(0f, 0.25f),  R(0f, 0.25f),  R(0f, 0.25f));
            var sword = Pose("Sword", PalmFacing.Any,       R(0.5f, 1f),   R(0f, 0.25f),  R(0f, 0.25f),  R(0.7f, 1f),   R(0.7f, 1f));
            var palmUp = Pose("Palm Up", PalmFacing.Up,     R(0f, 0.3f),   R(0f, 0.3f),   R(0f, 0.3f),   R(0f, 0.3f),   R(0f, 0.3f));
            var palmDown = Pose("Palm Down", PalmFacing.Down, R(0f, 0.3f), R(0f, 0.3f),   R(0f, 0.3f),   R(0f, 0.3f),   R(0f, 0.3f));
            var pinch = Pose("Pinch", PalmFacing.Any,       R(0.4f, 0.85f), R(0.4f, 0.85f), R(0f, 0.3f),  R(0f, 0.3f),   R(0f, 0.3f));
            var claw = Pose("Claw", PalmFacing.Forward,     R(0.35f, 0.75f), R(0.35f, 0.75f), R(0.35f, 0.75f), R(0.35f, 0.75f), R(0.35f, 0.75f));
            var gun = Pose("Gun", PalmFacing.Any,           R(0f, 0.3f),   R(0f, 0.25f),  R(0.75f, 1f),  R(0.75f, 1f),  R(0.75f, 1f));
            lib.Poses = new[] { fist, palm, sword, palmUp, palmDown, pinch, claw, gun };

            Moves(fist,
                One(fist, bolt, TriggerKind.Stroke, push, "punch"),
                One(fist, pillar, TriggerKind.Stroke, up, "uppercut"),
                One(fist, impact, TriggerKind.Stroke, slam, "slam down"),
                One(fist, nova, TriggerKind.Transition, null, "open hand", a => a.transitionTo = openHand));
            Moves(palm,
                One(palm, wave, TriggerKind.Stroke, push, "push"),
                One(palm, sweepT, TriggerKind.Stroke, sweep, "sweep", a => a.aim = AimMode.Stroke),
                One(palm, ward, TriggerKind.Hold, null, "hold still"));
            Moves(sword,
                One(sword, lance, TriggerKind.Stroke, push, "stab"),
                One(sword, blade, TriggerKind.Stroke, sweep, "slash", a => a.aim = AimMode.Stroke),
                One(sword, strike, TriggerKind.Stroke, slam, "slash down"),
                One(sword, ring, TriggerKind.Circle, null, "circle"));
            Moves(palmUp,
                One(palmUp, rise, TriggerKind.Stroke, up, "lift"),
                One(palmUp, orb, TriggerKind.Stroke, push, "throw"),
                One(palmUp, quake, TriggerKind.Stroke, slam, "flip + slam"));
            Moves(palmDown,
                One(palmDown, zone, TriggerKind.Stroke, press, "press slowly"),
                One(palmDown, geyser, TriggerKind.Stroke, flick, "flick up"),
                One(palmDown, vortex, TriggerKind.Circle, null, "circle"));
            Moves(pinch,
                One(pinch, arrow, TriggerKind.Stroke, pull, "draw back"),
                One(pinch, flash, TriggerKind.Transition, null, "open hand", a => a.transitionTo = openHand),
                One(pinch, tether, TriggerKind.Stroke, push, "throw"));
            Moves(claw, One(claw, rake, TriggerKind.Stroke, sweep, "rake", a => a.aim = AimMode.Stroke));
            Moves(gun, One(gun, shot, TriggerKind.Stroke, flick, "flick wrist"));

            // ---------- Two-hand moves ----------
            var two = new[]
            {
                Two("Detonate", fist, fist, null, detonate, TriggerKind.Contact, clap, "bump fists"),
                Two("Crush", palmUp, palmUp, null, crush, TriggerKind.Contact, clap, "clap palms up"),
                Two("Beam", null, null, joined, beam, TriggerKind.Stroke, push, "joined + push"),
                Two("Dome", palm, palm, null, dome, TriggerKind.Stroke, apart, "pull apart"),
                Two("Cataclysm", fist, fist, null, cataclysm, TriggerKind.Stroke, slam, "both slam"),
                Two("Storm", palmDown, palmDown, null, storm, TriggerKind.Circle, null, "both circle"),
                Two("Cross", sword, sword, null, cross, TriggerKind.Stroke, apart, "cross + apart"),
                Two("Greatbow", pinch, pinch, null, greatbow, TriggerKind.Stroke, pull, "hold + draw", a => a.anchorOtherHand = true),
            };

            lib.Book = Asset<SpellBook>(Data + "/SpellBook.asset", out bool bookNew);
            if (bookNew)
            {
                lib.Book.twoHandAbilities.AddRange(two);
                lib.Book.fusions = table;
                lib.Book.reactions.AddRange(reactions);
                EditorUtility.SetDirty(lib.Book);
            }
            return lib;
        }

        private static Vector2 R(float min, float max) => new Vector2(min, max);

        private static ElementDef Element(string name, Color core, Color glow, Color accent, float up, float turbulence,
            float jitter, bool solidDebris, ElementSound sound, float pitch, System.Action<ElementDef> traits, string sub = "")
        {
            var e = Asset<ElementDef>($"{Data}/Elements/{sub}{name.Replace(" ", "")}.asset", out bool created);
            if (!created) return e;
            e.displayName = name;
            e.core = core;
            e.glow = glow;
            e.accent = accent;
            e.upwardDrift = up;
            e.turbulence = turbulence;
            e.jitter = jitter;
            e.solidDebris = solidDebris;
            e.sound = sound;
            e.soundPitch = pitch;
            traits?.Invoke(e);
            EditorUtility.SetDirty(e);
            return e;
        }

        private static ReactionDef Reaction(string name, StatusKind present, StatusKind incoming, float bonus, float area,
            bool applyStatus, StatusApply status, bool consume, Color color)
        {
            var r = Asset<ReactionDef>($"{Data}/Reactions/{name}.asset", out bool created);
            if (!created) return r;
            r.displayName = name.ToUpperInvariant() + "!";
            r.present = present;
            r.incoming = incoming;
            r.bonusDamage = bonus;
            r.areaRadius = area;
            r.applyStatus = applyStatus;
            r.status = status;
            r.consumePresent = consume;
            r.color = color;
            EditorUtility.SetDirty(r);
            return r;
        }

        private static TechniqueDef Tech(string name, TechniqueKind kind, float damage, float knockback, float radius, float range,
            System.Action<TechniqueDef> setup)
        {
            var t = Asset<TechniqueDef>($"{Data}/Techniques/{name}.asset", out bool created);
            if (!created) return t;
            t.displayName = name;
            t.kind = kind;
            t.damage = damage;
            t.knockback = knockback;
            t.radius = radius;
            t.range = range;
            setup?.Invoke(t);
            EditorUtility.SetDirty(t);
            return t;
        }

        private static HandPoseDef Pose(string name, PalmFacing palm, params Vector2[] ranges)
        {
            var p = Asset<HandPoseDef>($"{Data}/Poses/{name.Replace(" ", "")}.asset", out bool created);
            if (!created) return p;
            p.displayName = name;
            p.palmFacing = palm;
            p.curlRanges = ranges;
            EditorUtility.SetDirty(p);
            return p;
        }

        private static AbilityDef One(HandPoseDef seal, TechniqueDef tech, TriggerKind trigger, MotionDef stroke, string hint,
            System.Action<AbilityDef> setup = null)
        {
            var a = Asset<AbilityDef>($"{Data}/Abilities/{seal.displayName.Replace(" ", "")}_{tech.displayName}.asset", out bool created);
            if (!created) return a;
            a.displayName = tech.displayName;
            a.hint = hint;
            a.seal = seal;
            a.trigger = trigger;
            a.stroke = stroke;
            a.technique = tech;
            setup?.Invoke(a);
            EditorUtility.SetDirty(a);
            return a;
        }

        private static AbilityDef Two(string name, HandPoseDef seal, HandPoseDef second, BimanualRelationDef relation,
            TechniqueDef tech, TriggerKind trigger, MotionDef stroke, string hint, System.Action<AbilityDef> setup = null)
        {
            var a = Asset<AbilityDef>($"{Data}/Abilities/2H_{name}.asset", out bool created);
            if (!created) return a;
            a.displayName = name;
            a.hint = hint;
            a.twoHanded = true;
            a.seal = seal;
            a.secondSeal = second;
            a.relation = relation;
            a.trigger = trigger;
            a.stroke = stroke;
            a.technique = tech;
            setup?.Invoke(a);
            EditorUtility.SetDirty(a);
            return a;
        }

        private static void Moves(HandPoseDef seal, params AbilityDef[] abilities)
        {
            if (seal.abilities.Count > 0) return; // keep Inspector edits
            seal.abilities.AddRange(abilities);
            EditorUtility.SetDirty(seal);
        }

        private static MotionDef Motion(string name, MotionSubject subject, Vector3 dir, bool bidirectional,
            float minDistance, float minSpeed, float window = 0.35f)
        {
            var m = Asset<MotionDef>($"{Data}/Motions/{name.Replace(" ", "")}.asset", out bool created);
            if (!created) return m;
            m.displayName = name;
            m.subject = subject;
            m.direction = dir;
            m.bidirectional = bidirectional;
            m.minDistance = minDistance;
            m.minSpeed = minSpeed;
            m.window = window;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static BimanualRelationDef Relation(string name, Vector2 distance)
        {
            var r = Asset<BimanualRelationDef>($"{Data}/Relations/{name}.asset", out bool created);
            if (!created) return r;
            r.displayName = name;
            r.distanceRange = distance;
            EditorUtility.SetDirty(r);
            return r;
        }

        private static T Asset<T>(string path, out bool created) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            created = a == null;
            if (a != null) return a;
            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        internal static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        private static Material LitAsset(string name, Color color, float smoothness, Color emission = default)
        {
            string path = $"{Art}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            EnsureFolder(Art);
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        #endregion

        #region Scene

        private static void BuildScene(Library lib, UnityEngine.SceneManagement.Scene scene, string path, bool arena)
        {

            // Camera: seated rider eye height; HDR + post-processing for bloom.
            var cam = Camera.main;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.Euler(8f, 0f, 0f));
            cam.fieldOfView = 70f;
            cam.allowHDR = true;
            cam.nearClipPlane = 0.03f;
            var camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            if (arena) BuildArenaEnvironment();
            else BuildTestEnvironment();

            // Targets.
            var dummyMat = LitAsset("HS_Dummy", new Color(0.62f, 0.32f, 0.26f), 0.35f, Color.black);
            var baseMat = LitAsset("HS_DummyBase", new Color(0.25f, 0.25f, 0.27f), 0.2f);
            var targets = new GameObject("Targets");
            Vector3[] spots = { new Vector3(0f, 0f, 6f), new Vector3(-3f, 0f, 8f), new Vector3(3f, 0f, 8f), new Vector3(-1.5f, 0f, 12f), new Vector3(2f, 0f, 14f) };
            foreach (var s in spots) Dummy(targets.transform, s, dummyMat, baseMat);

            // Post-processing.
            var volumeGo = new GameObject("PostFX");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = PostFxAsset();

            BuildRig(lib, cam);
            EditorSceneManager.SaveScene(scene, path);
        }

        private static void BuildTestEnvironment()
        {
            // Dusk lighting so spell light reads well.
            var sun = Object.FindAnyObjectByType<Light>();
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(28f, -35f, 0f);
                sun.intensity = 0.55f;
                sun.color = new Color(1f, 0.82f, 0.68f);
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.18f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.018f;
            RenderSettings.fogColor = new Color(0.12f, 0.13f, 0.18f);
            RenderSettings.skybox = SkyboxAsset();

            // Arena.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(8f, 1f, 8f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = LitAsset("HS_Ground", new Color(0.2f, 0.22f, 0.26f), 0.25f);

            var rockMat = LitAsset("HS_Rock", new Color(0.3f, 0.29f, 0.28f), 0.1f);
            var props = new GameObject("Props");
            Vector3[] rocks =
            {
                new Vector3(-6f, 0.6f, 5f), new Vector3(6.5f, 0.9f, 7f), new Vector3(-8f, 1.2f, 13f),
                new Vector3(7f, 0.7f, 15f), new Vector3(-2f, 1.5f, 22f), new Vector3(4f, 1f, 21f)
            };
            foreach (var p in rocks)
            {
                var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rock.name = "Rock";
                rock.transform.SetParent(props.transform, true);
                rock.transform.position = p;
                rock.transform.localScale = new Vector3(1.6f, p.y * 2f, 1.4f) * Random.Range(0.8f, 1.2f);
                rock.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 90f), Random.Range(-6f, 6f));
                rock.GetComponent<MeshRenderer>().sharedMaterial = rockMat;
            }

        }

        #region Arena (realistic)

        /// <summary>
        /// A golden-hour meadow built from the project's scanned Environment assets (referenced,
        /// never modified): grass, a stone path, hills, fir trees and bushes that burn and sway,
        /// mossy rocks, street lamps that lightning can blow, loose barriers and a car that blasts
        /// shove, and two puddles that conduct lightning, freeze and evaporate.
        /// </summary>
        private static void BuildArenaEnvironment()
        {
            var sun = Object.FindAnyObjectByType<Light>();
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(22f, -38f, 0f);
                sun.intensity = 1.6f;
                sun.color = new Color(1f, 0.86f, 0.7f);
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.85f;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.56f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.4f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.fogColor = new Color(0.62f, 0.6f, 0.56f);
            RenderSettings.skybox = DaySkyAsset();

            var world = new GameObject("Arena");

            // Ground and path.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(world.transform, false);
            ground.transform.localScale = new Vector3(12f, 1f, 12f);
            ground.GetComponent<MeshRenderer>().sharedMaterial =
                TiledCopy(EnvMats + "/Surface_grass_ground_8_12.mat", "HS_Arena_Grass", new Vector2(36f, 36f))
                ?? LitAsset("HS_Ground", new Color(0.2f, 0.22f, 0.26f), 0.25f);

            var path = GameObject.CreatePrimitive(PrimitiveType.Quad);
            path.name = "Path";
            Object.DestroyImmediate(path.GetComponent<Collider>());
            path.transform.SetParent(world.transform, false);
            path.transform.SetPositionAndRotation(new Vector3(0f, 0.006f, 14f), Quaternion.Euler(90f, 0f, 0f));
            path.transform.localScale = new Vector3(3.2f, 34f, 1f);
            var pathMat = TiledCopy(EnvMats + "/Surface_grey_stone_path_1_1.mat", "HS_Arena_Path", new Vector2(1.6f, 17f));
            if (pathMat != null) path.GetComponent<MeshRenderer>().sharedMaterial = pathMat;

            // Distant hills.
            // Scan_mountainside has no textures; a tiled forest-floor copy reads better from afar.
            // (Never load Scan_mountainside itself: its texture is missing and saving would rewrite it.)
            var mountainMat = TiledCopy(EnvMats + "/Surface_forest_ground_04_8_12.mat", "HS_Arena_Hills", new Vector2(14f, 14f))
                              ?? LitAsset("HS_Hills", new Color(0.32f, 0.29f, 0.24f), 0.1f);
            var hills = Child(world, "Hills");
            Backdrop(hills, "MountainBank1", mountainMat, new Vector3(0f, -1f, 72f), 90f, 1.4f);
            Backdrop(hills, "Hillside1", mountainMat, new Vector3(-42f, -0.5f, 30f), 0f, 1f);
            Backdrop(hills, "Hillside-1", mountainMat, new Vector3(42f, -0.5f, 34f), 180f, 1f);

            const string photo = Env + "/Photogrammetry/";
            var nature = Child(world, "Nature");

            // Fir trees: burn, spread fire to each other, sway and lose needles in the wind.
            string fir = photo + "fir_sapling/fir_sapling_1k.fbx";
            var trees = new[]
            {
                new Vector4(-4.6f, 0f, 10f, 3.4f), new Vector4(-5.8f, 0f, 6.2f, 2.8f), new Vector4(4.9f, 0f, 11.5f, 3.6f),
                new Vector4(5.8f, 0f, 16.5f, 3.2f), new Vector4(-3.8f, 0f, 16.5f, 3.8f), new Vector4(6.4f, 0f, 4.2f, 2.6f),
                new Vector4(-8.5f, 0f, 13f, 4f), new Vector4(9f, 0f, 9f, 3.8f), new Vector4(-1f, 0f, 22f, 4.2f), new Vector4(3.5f, 0f, 24f, 4f),
                new Vector4(-9.5f, 0f, 22f, 4.4f), new Vector4(10f, 0f, 20f, 4.2f)
            };
            string[] firParts = { "fir_sapling_a", "fir_sapling_b", "fir_sapling_c" };
            for (int i = 0; i < trees.Length; i++)
            {
                var t = Place(nature, fir, firParts[i % 3], (Vector3)trees[i], Random.Range(0f, 360f), trees[i].w);
                if (t == null) continue;
                var b = WorldBounds(t);
                var trunk = t.gameObject.AddComponent<CapsuleCollider>();
                trunk.radius = 0.12f * trees[i].w;
                trunk.height = b.size.y;
                trunk.center = Vector3.up * b.size.y * 0.5f / t.lossyScale.y;
                var canopy = t.gameObject.AddComponent<SphereCollider>();
                canopy.isTrigger = true;
                canopy.radius = Mathf.Max(b.extents.x, b.extents.z) / t.lossyScale.x;
                canopy.center = Vector3.up * b.size.y * 0.55f / t.lossyScale.y;
                var burn = t.gameObject.AddComponent<Burnable>();
                SetFloat(burn, "fuel", 11f);
                SetFloat(burn, "ignition", 1.1f);
                var sway = t.gameObject.AddComponent<Swayable>();
                SetFloat(sway, "mass", 1.6f);
                SetFloat(sway, "maxAngle", 14f);
                SetColor(sway, "leafColor", new Color(0.16f, 0.24f, 0.12f));
            }

            // Bushes: catch fire easily, bend a lot.
            string bush = photo + "wild_rooibos_bush/wild_rooibos_bush_1k.fbx";
            string[] bushParts = { "wild_rooibos_bush_a", "wild_rooibos_bush_b", "wild_rooibos_bush_c", "wild_rooibos_bush_d" };
            var bushes = new[]
            {
                new Vector3(-1.9f, 0f, 6.8f), new Vector3(1.4f, 0f, 10.2f), new Vector3(4f, 0f, 6.2f), new Vector3(-4.2f, 0f, 12.6f),
                new Vector3(0.6f, 0f, 16.3f), new Vector3(-3.3f, 0f, 4.2f), new Vector3(2.8f, 0f, 3.6f), new Vector3(-0.2f, 0f, 9.4f),
                new Vector3(3.9f, 0f, 13.4f), new Vector3(-5f, 0f, 8.4f)
            };
            for (int i = 0; i < bushes.Length; i++)
            {
                var t = Place(nature, bush, bushParts[i % bushParts.Length], bushes[i], Random.Range(0f, 360f), Random.Range(1.8f, 2.4f));
                if (t == null) continue;
                var b = WorldBounds(t);
                var trig = t.gameObject.AddComponent<SphereCollider>();
                trig.isTrigger = true;
                trig.radius = Mathf.Max(b.extents.x, b.extents.z) / t.lossyScale.x;
                trig.center = Vector3.up * b.extents.y / t.lossyScale.y;
                var burn = t.gameObject.AddComponent<Burnable>();
                SetFloat(burn, "fuel", 6f);
                SetFloat(burn, "ignition", 0.6f);
                SetFloat(burn, "spreadRadius", 2.2f);
                var sway = t.gameObject.AddComponent<Swayable>();
                SetFloat(sway, "mass", 0.5f);
                SetColor(sway, "leafColor", new Color(0.3f, 0.38f, 0.17f));
            }

            // Mossy boulders around the edge.
            string rocks = photo + "rock_moss_set_01/rock_moss_set_01_2k.fbx";
            var boulders = new[]
            {
                new Vector4(-7f, 0f, 4.5f, 0.9f), new Vector4(7.2f, 0f, 7f, 1.1f), new Vector4(-7.6f, 0f, 17f, 1.3f),
                new Vector4(7.5f, 0f, 13.5f, 0.8f), new Vector4(-2.5f, 0f, 20f, 1f), new Vector4(5.5f, 0f, 20.5f, 1.2f),
                new Vector4(-11f, 0f, 9f, 1.5f), new Vector4(12f, 0f, 14f, 1.6f)
            };
            for (int i = 0; i < boulders.Length; i++)
            {
                var t = Place(nature, rocks, $"rock_moss_set_01_rock0{i % 6 + 1}", (Vector3)boulders[i], Random.Range(0f, 360f), boulders[i].w,
                    sink: 0.25f);
                if (t == null) continue;
                foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }

            // Street lamps along the path.
            var props = Child(world, "Props");
            string lamp = photo + "street_lamp_01/street_lamp_01_1k.fbx";
            var lamps = new[] { new Vector3(-2.3f, 0f, 3.2f), new Vector3(2.3f, 0f, 9.8f), new Vector3(-2.3f, 0f, 15.5f), new Vector3(2.3f, 0f, 21f) };
            foreach (var p in lamps)
            {
                // Arm faces the path.
                var t = Place(props, lamp, null, p, p.x < 0f ? 90f : -90f, 1f);
                if (t == null) continue;
                var b = WorldBounds(t);
                var pole = t.gameObject.AddComponent<CapsuleCollider>();
                pole.radius = 0.12f;
                pole.height = b.size.y;
                pole.center = Vector3.up * b.size.y * 0.5f;
                var head = new GameObject("Lamp Light");
                head.transform.SetParent(t, false);
                // The lamp head hangs off the arm, near the top of the bounds' far side.
                Vector3 headPos = new Vector3(b.center.x, b.max.y - 0.35f, b.center.z) + (new Vector3(-p.x, 0f, 0f).normalized * (b.extents.x * 0.6f));
                head.transform.position = headPos;
                var l = head.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.78f, 0.5f);
                l.range = 9f;
                l.intensity = 3f;
                l.shadows = LightShadows.None;
                var post = t.gameObject.AddComponent<LampPost>();
                Set(post, "lamp", l);
                Set(post, "bulb", head.transform);
            }

            // Loose props that blasts shove around.
            string barrier = photo + "concrete_road_barrier_02/concrete_road_barrier_02_1k.fbx";
            var barriers = new[] { new Vector4(4.3f, 0f, 8.8f, 80f), new Vector4(-4.6f, 0f, 9.8f, 100f), new Vector4(-3.2f, 0f, 18.5f, 75f), new Vector4(5.6f, 0f, 6.8f, 60f) };
            foreach (var bp in barriers)
            {
                var t = Place(props, barrier, "concrete_road_barrier_02_LOD0", (Vector3)bp, Random.Range(-30f, 30f) + 90f, 1f);
                if (t != null) Physical(t, 120f);
            }
            var car = Place(props, photo + "covered_car/covered_car_1k.fbx", null, new Vector3(-7.4f, 0f, 14.5f), 28f, 1f);
            if (car != null) Physical(car, 900f);

            // Standing water under two dummies (lightning there hits whoever stands in it).
            var water = Child(world, "Puddles");
            PuddleAt(water, new Vector3(2.7f, 0f, 8.2f), 1.4f);
            PuddleAt(water, new Vector3(-1.6f, 0f, 11.7f), 1.25f);

            // Reflections for glossy water and ice.
            var probeGo = new GameObject("Reflection Probe");
            probeGo.transform.position = new Vector3(0f, 2f, 9f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.size = new Vector3(40f, 12f, 40f);
            probe.resolution = 128;
        }

        /// <summary>Instantiates a model (or one named child of it), standing on the ground at <paramref name="pos"/>.</summary>
        internal static Transform Place(GameObject parent, string fbx, string part, Vector3 pos, float yaw, float scale, float sink = 0f)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (model == null)
            {
                Debug.LogWarning("[HandSpells] Missing environment asset " + fbx);
                return null;
            }
            GameObject source = model;
            if (!string.IsNullOrEmpty(part))
            {
                var child = model.transform.Find(part);
                if (child == null)
                {
                    Debug.LogWarning($"[HandSpells] {fbx} has no part {part}");
                    return null;
                }
                source = child.gameObject;
            }
            var root = new GameObject(string.IsNullOrEmpty(part) ? model.name : part).transform;
            root.SetParent(parent.transform, false);
            var go = Object.Instantiate(source, root, false);
            go.name = "Model";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = source.transform.localRotation; // keeps the FBX axis conversion
            // Keep only LOD0 of LOD'ed models.
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (r.name.Contains("_LOD") && !r.name.EndsWith("_LOD0")) Object.DestroyImmediate(r.gameObject);
            Remap(go);
            root.localScale = Vector3.one * scale;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);
            root.position = pos;
            // Center the model on the pivot and put its base on the ground.
            var b = WorldBounds(root);
            go.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y - sink * b.size.y, pos.z - b.center.z);
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            return root;
        }

        /// <summary>FBX embedded materials → the project's Scan_* URP materials of the same name.</summary>
        private static void Remap(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var scan = AssetDatabase.LoadAssetAtPath<Material>($"{EnvMats}/Scan_{mats[i].name}.mat");
                    if (scan != null) mats[i] = scan;
                }
                r.sharedMaterials = mats;
            }
        }

        internal static Bounds WorldBounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        private static void Backdrop(GameObject parent, string meshName, Material mat, Vector3 pos, float yaw, float scale)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{Env}/Scenarios/Meshes/{meshName}.asset");
            if (mesh == null) return;
            var go = new GameObject(meshName);
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            go.transform.localScale = Vector3.one * scale;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            // Put the mesh's footprint center at pos.
            Vector3 c = go.transform.TransformPoint(mesh.bounds.center) - go.transform.position;
            go.transform.position = pos - new Vector3(c.x, 0f, c.z);
        }

        private static void Physical(Transform t, float mass)
        {
            var b = WorldBounds(t);
            var box = t.gameObject.AddComponent<BoxCollider>();
            box.center = t.InverseTransformPoint(b.center);
            Vector3 size = t.InverseTransformVector(b.size);
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * 0.95f;
            var body = t.gameObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var prop = t.gameObject.AddComponent<PhysicsProp>();
            SetFloat(prop, "force", mass * 2.2f);
        }

        internal static void PuddleAt(GameObject parent, Vector3 pos, float radius)
        {
            var go = new GameObject("Puddle");
            go.transform.SetParent(parent.transform, false);
            go.transform.position = pos;
            var p = go.AddComponent<Puddle>();
            SetFloat(p, "radius", radius);
        }

        /// <summary>A copy of an Environment material with new tiling, saved under HandSpells/Art.</summary>
        private static Material TiledCopy(string sourcePath, string name, Vector2 tiling)
        {
            string path = $"{Art}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var src = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
            if (src == null) return null;
            EnsureFolder(Art);
            var m = new Material(src) { name = name };
            foreach (var prop in m.GetTexturePropertyNames())
                if (m.GetTexture(prop) != null) m.SetTextureScale(prop, tiling);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material DaySkyAsset()
        {
            string path = $"{Art}/HS_SkyDay.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            EnsureFolder(Art);
            var shader = Shader.Find("Skybox/Procedural");
            if (shader == null) return RenderSettings.skybox;
            m = new Material(shader);
            m.SetFloat("_Exposure", 1.05f);
            m.SetFloat("_AtmosphereThickness", 1.05f);
            m.SetFloat("_SunSize", 0.035f);
            m.SetColor("_SkyTint", new Color(0.5f, 0.55f, 0.65f));
            m.SetColor("_GroundColor", new Color(0.35f, 0.33f, 0.3f));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Scanned rocks for spell bodies; created once, then left to the Inspector.</summary>
        private static VfxLibrary VfxLibraryAsset()
        {
            var lib = Asset<VfxLibrary>($"{Data}/VfxLibrary.asset", out bool created);
            if (!created) return lib;
            var meshes = new System.Collections.Generic.List<Mesh>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Env + "/Photogrammetry/rock_moss_set_01/rock_moss_set_01_2k.fbx"))
                if (o is Mesh mesh) meshes.Add(mesh);
            lib.rockMeshes = meshes.ToArray();
            lib.rockMaterial = AssetDatabase.LoadAssetAtPath<Material>(EnvMats + "/Scan_rock_moss_set_01.mat");
            EditorUtility.SetDirty(lib);
            return lib;
        }

        internal static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"[HandSpells] Field '{field}' not found on {target.GetType().Name}"); return; }
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetColor(Object target, string field, Color value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) return;
            p.colorValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion

        internal static void BuildRig(Library lib, Camera cam, VfxLibrary vfx = null)
        {
            // Hand Spells rig.
            var rig = new GameObject("[HandSpells]");
            var hub = rig.AddComponent<HandTrackingHub>();

            var sourcesGo = Child(rig, "Hand Sources");
            var xr = sourcesGo.AddComponent<XRHandsSource>();
            var sim = sourcesGo.AddComponent<SimulatedHandSource>();

            var engineGo = Child(rig, "Gesture Engine");
            var engine = engineGo.AddComponent<GestureEngine>();
            engine.poses.AddRange(lib.Poses);
            engine.relations.AddRange(lib.Relations);
            var loadout = Child(rig, "Hand Loadout").AddComponent<HandLoadout>();
            loadout.options.AddRange(lib.BaseElements);

            var caster = Child(rig, "Spell Caster").AddComponent<SpellCaster>();
            var charge = Child(rig, "Charge FX").AddComponent<ChargeVisualizer>();
            var hands = Child(rig, "Hand Visuals").AddComponent<HandVisualizer>();
            var hud = Child(rig, "HUD").AddComponent<HandSpellsHUD>();

            Set(hub, "head", cam.transform);
            SetList(hub, "sources", xr, sim); // real hands first; simulator fills in when none are tracked
            Set(sim, "head", cam.transform);
            Set(sim, "hub", hub);
            Set(engine, "hub", hub);
            Set(engine, "spellBook", lib.Book);
            Set(caster, "loadout", loadout);
            Set(loadout, "left", lib.Water);
            Set(loadout, "right", lib.Fire);
            Set(caster, "engine", engine);
            Set(caster, "spellBook", lib.Book);
            Set(caster, "vfxLibrary", vfx != null ? vfx : VfxLibraryAsset());
            Set(charge, "engine", engine);
            Set(hands, "hub", hub);
            Set(hands, "engine", engine);
            Set(hud, "engine", engine);
            Set(hud, "caster", caster);
            EditorUtility.SetDirty(engine);
        }

        private static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        private static void Dummy(Transform parent, Vector3 pos, Material body, Material baseMat)
        {
            var root = new GameObject("TargetDummy");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.LookRotation(-new Vector3(pos.x, 0f, pos.z));

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            var torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            torso.name = "Body";
            torso.transform.SetParent(visual.transform, false);
            torso.transform.localPosition = new Vector3(0f, 1f, 0f);
            torso.transform.localScale = new Vector3(0.7f, 0.75f, 0.5f);
            torso.GetComponent<MeshRenderer>().sharedMaterial = body;

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(visual.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.95f, 0f);
            head.transform.localScale = Vector3.one * 0.42f;
            head.GetComponent<MeshRenderer>().sharedMaterial = body;

            var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stand.name = "Stand";
            stand.transform.SetParent(root.transform, false);
            stand.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            stand.transform.localScale = new Vector3(0.9f, 0.04f, 0.9f);
            stand.GetComponent<MeshRenderer>().sharedMaterial = baseMat;

            var d = root.AddComponent<TargetDummy>();
            Set(d, "visual", visual.transform);
        }

        private static Material SkyboxAsset()
        {
            string path = $"{Art}/HS_Sky.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            EnsureFolder(Art);
            var shader = Shader.Find("Skybox/Procedural");
            if (shader == null) return RenderSettings.skybox;
            m = new Material(shader);
            m.SetFloat("_Exposure", 0.45f);
            m.SetFloat("_AtmosphereThickness", 1.3f);
            m.SetColor("_SkyTint", new Color(0.45f, 0.5f, 0.65f));
            m.SetColor("_GroundColor", new Color(0.12f, 0.12f, 0.14f));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static VolumeProfile PostFxAsset()
        {
            string path = $"{Art}/HS_PostFX.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            EnsureFolder(Art);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(1.3f);
            bloom.scatter.Override(0.72f);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.25f);
            vignette.smoothness.Override(0.5f);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.2f);
            color.contrast.Override(8f);
            color.saturation.Override(8f);

            foreach (var c in profile.components)
            {
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            return profile;
        }

        internal static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[HandSpells] Field '{field}' not found on {target.GetType().Name}");
                return;
            }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetList(Object target, string field, params Object[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion
    }
}
