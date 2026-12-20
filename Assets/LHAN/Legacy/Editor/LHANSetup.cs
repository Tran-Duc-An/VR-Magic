using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CyclingToWalking.HandSpells.EditorTools
{
    /// <summary>
    /// Builds the Crank Knight dungeon-crawler scene around the canonical <see cref="CrankKnightGame"/>
    /// run loop (Title -> Playing -> end-of-floor 1-of-3 Buff -> Victory / Death -> Instant Restart).
    /// The scene owns: camera, post-processing, materials, the Hand Spells rig (webcam / simulator
    /// tracking + gesture engine + spell caster), the player, the audio manager, the tracking hub,
    /// ArmTracker (software-only arm IK from any webcam), the face/head/eye tracker, and CrankKnightGame
    /// which builds the dungeon from primitives and runs combat + rooms + floors. Other CrankKnight
    /// scenes/assets are left untouched.
    /// Menu: Tools/LHAN/Build LHAN Scene, and Tools/LHAN/Build LHAN (macOS app).
    /// </summary>
    public static class LHANSetup
    {
        public const string ScenePath = "Assets/LHAN/Scenes/LHAN.unity";
        public const string StartScenePath = "Assets/LHAN/Scenes/Start.unity";
        public const string AbilitySelectScenePath = "Assets/LHAN/Scenes/AbilitySelect.unity";
        public const string EndScenePath = "Assets/LHAN/Scenes/End.unity";
        private const string Art = "Assets/LHAN/Art";
        private const string VfxLibraryPath = "Assets/HandSpells/Data/VfxLibrary.asset";
        private const string PostFxPath = "Assets/HandSpells/Art/HS_PostFX.asset";
        private const string VisionBridgeScript = "scripts/vision_hand/run.sh";

        [MenuItem("Tools/LHAN/Build All Scenes")]
        public static void BuildAllScenesMenu() => BuildAllScenes();

        [MenuItem("Tools/LHAN/Build LHAN Scene")]
        public static void BuildSceneMenu() => BuildScene();

        public static void BuildSceneBatch() => BuildScene();

        [MenuItem("Tools/LHAN/Build LHAN (macOS app)")]
        public static void BuildMacMenu()
        {
            BuildAllScenes();
            EnsureCameraUsageDescription("Crank Knight uses the Mac camera for hand-gesture spell casting and face/head tracking.");
            string dir = "Builds/LHAN";
            Directory.CreateDirectory(dir);
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { StartScenePath, AbilitySelectScenePath, ScenePath, EndScenePath },
                locationPathName = dir + "/LHAN.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[LHAN] Build {report.summary.result}: {report.summary.totalErrors} errors, " +
                      $"{report.summary.totalSize / (1024f * 1024f):0} MB -> {opts.locationPathName}");
        }

        public static void BuildAllScenes()
        {
            BuildStartScene();
            BuildAbilitySelectScene();
            BuildScene();
            BuildEndScene();
        }

        private static void BuildStartScene()
        {
            if (File.Exists(StartScenePath)) return;
            EnsureFolder(Path.GetDirectoryName(StartScenePath)?.Replace('\\', '/'));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.015f, 0.017f, 0.028f);
            }
            var startGo = new GameObject("Start Scene");
            startGo.AddComponent<StartScene>();
            EditorSceneManager.SaveScene(scene, StartScenePath);
            AddToBuildSettings(StartScenePath);
            Debug.Log("[LHAN] Scene built: " + StartScenePath);
        }

        private static void BuildAbilitySelectScene()
        {
            if (File.Exists(AbilitySelectScenePath)) return;
            EnsureFolder(Path.GetDirectoryName(AbilitySelectScenePath)?.Replace('\\', '/'));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.015f, 0.017f, 0.028f);
            }
            var selGo = new GameObject("Ability Select");
            selGo.AddComponent<AbilitySelectScene>();
            EditorSceneManager.SaveScene(scene, AbilitySelectScenePath);
            AddToBuildSettings(AbilitySelectScenePath);
            Debug.Log("[LHAN] Scene built: " + AbilitySelectScenePath);
        }

        private static void BuildEndScene()
        {
            if (File.Exists(EndScenePath)) return;
            EnsureFolder(Path.GetDirectoryName(EndScenePath)?.Replace('\\', '/'));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.015f, 0.017f, 0.028f);
            }
            var endGo = new GameObject("End Scene");
            endGo.AddComponent<EndScene>();
            EditorSceneManager.SaveScene(scene, EndScenePath);
            AddToBuildSettings(EndScenePath);
            Debug.Log("[LHAN] Scene built: " + EndScenePath);
        }

        public static void BuildScene()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogError("[LHAN] Save or discard changes in the open scene(s) first; building replaces the open scene.");
                    return;
                }
            }
            EnsureFolder(Path.GetDirectoryName(ScenePath)?.Replace('\\', '/'));
            EnsureFolder(Art);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var lib = HandSpellsSetup.CreateDefaultAssets();

            // ---------- Camera ----------
            var cam = Camera.main;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 4f, -6f), Quaternion.Euler(20f, 0f, 0f));
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 120f;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.015f, 0.017f, 0.028f);
            var camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            // ---------- Light / post ----------
            var sun = Object.FindAnyObjectByType<Light>();
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
                sun.intensity = 0.9f;
                sun.color = new Color(0.65f, 0.74f, 1f);
                sun.shadows = LightShadows.Soft;
            }
            var postProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostFxPath);
            if (postProfile != null)
            {
                var volGo = new GameObject("PostFX");
                var vol = volGo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = postProfile;
            }

            // ---------- Materials ----------
            Material floor = LitMat("CK_Floor", new Color(0.26f, 0.25f, 0.30f), 0.2f, Color.black);
            Material floorAlt = LitMat("CK_FloorAlt", new Color(0.16f, 0.16f, 0.21f), 0.25f, Color.black);
            Material wall = LitMat("CK_Wall", new Color(0.34f, 0.32f, 0.37f), 0.1f, Color.black);
            Material pillar = LitMat("CK_Pillar", new Color(0.42f, 0.39f, 0.43f), 0.15f, Color.black);
            Material door = LitMat("CK_Door", new Color(0.2f, 0.06f, 0.03f), 0.3f, new Color(2.4f, 0.5f, 0.14f));
            Material torch = LitMat("CK_Torch", new Color(0.3f, 0.15f, 0.05f), 0.1f, new Color(4f, 2f, 0.8f));
            Material playerMat = LitMat("CK_Player", new Color(0.64f, 0.70f, 0.84f), 0.45f, Color.black);
            Material playerAccent = LitMat("CK_PlayerAccent", new Color(0.72f, 0.15f, 0.12f), 0.35f, new Color(0.12f, 0.02f, 0.02f));
            Material dark = LitMat("CK_Dark", new Color(0.07f, 0.07f, 0.09f), 0.2f, Color.black);
            Material enemy = LitMat("CK_Enemy", new Color(0.33f, 0.42f, 0.28f), 0.2f, Color.black);
            Material casterMat = LitMat("CK_Caster", new Color(0.30f, 0.20f, 0.48f), 0.2f, Color.black);
            Material boss = LitMat("CK_Boss", new Color(0.32f, 0.08f, 0.06f), 0.25f, new Color(0.55f, 0.07f, 0.03f));
            Material eye = LitMat("CK_Eye", new Color(0.2f, 0.05f, 0.02f), 0.1f, new Color(4f, 0.5f, 0.2f));
            Material projectile = LitMat("CK_Projectile", new Color(0.3f, 0.1f, 0.3f), 0.2f, new Color(3.5f, 0.7f, 2.6f));
            Material coin = LitMat("CK_Coin", new Color(0.5f, 0.35f, 0.08f), 0.6f, new Color(2.6f, 1.8f, 0.3f));
            Material hpFill = LitMat("CK_HpFill", new Color(0.1f, 0.4f, 0.15f), 0.1f, new Color(0.5f, 2.4f, 0.7f));
            Material hpBack = LitMat("CK_HpBack", new Color(0.03f, 0.03f, 0.035f), 0.05f, Color.black);

            // ---------- Default buff assets (end-of-floor 1-of-3 picks) ----------
            var buffFolder = "Assets/LHAN/Data/Buffs";
            EnsureFolder(buffFolder);
            var buffPool = new List<BuffDef>();
            AddBuff(buffFolder, buffPool, "Iron Skin", lib.Water, 30f, 1f, "More heart for the long halls.");
            AddBuff(buffFolder, buffPool, "Firebrand", lib.Fire, 0f, 1.4f, "Spells hit harder.");
            AddBuff(buffFolder, buffPool, "Swift Step", lib.Wind, 0f, 1f, "Crank turns into speed.");
            AssetDatabase.SaveAssets();

            // ---------- Game root ----------
            var gameGo = new GameObject("[LHAN]");
            var crank = gameGo.AddComponent<CrankFeedClient>();
            var audioGo = new GameObject("Audio");
            var audio = audioGo.AddComponent<AudioManager>();
            var game = gameGo.AddComponent<CrankKnightGame>();
            Set(game, "crank", crank);
            Set(game, "totalFloors", 3);
            SetArray(game, "buffPool", buffPool.ToArray());
            Set(game, "buffsOffered", 3);
            EditorUtility.SetDirty(game);

            // ---------- Player ----------
            var playerGo = new GameObject("Player");
            var player = playerGo.AddComponent<CrankKnightPlayer>();
            player.Setup(crank, cam.transform);
            var vis = CrankKnightPlayer.BuildKnightVisual(playerGo.transform, playerMat, playerAccent, dark);
            player.BindVisual(vis);

            // ---------- Tracking hub + sources ----------
            var trackingHubGo = new GameObject("Tracking Hub");
            var trackingHub = trackingHubGo.AddComponent<TrackingInputHub>();
            var srcGo = new GameObject("Tracking Sources");
            srcGo.transform.SetParent(trackingHubGo.transform, false);
            var legCrank = srcGo.AddComponent<LegCrankSource>();
            Set(legCrank, "feed", crank);
            var headEye = srcGo.AddComponent<MacVisionHeadEyeSource>();
            var handSource = srcGo.AddComponent<MacVisionHandSource>();
            SetList(trackingHub, "sources", legCrank, headEye, handSource);
            var armTracker = srcGo.AddComponent<ArmTracker>();
            Set(armTracker, "hub", trackingHub);
            Set(armTracker, "head", cam.transform);

            // ---------- Hand Spells rig (Mac camera via Apple Vision -> UDP 5065) ----------
            var rig = new GameObject("[HandSpells]");
            var handHub = rig.AddComponent<HandTrackingHub>();
            var sourcesGo = new GameObject("Hand Sources");
            sourcesGo.transform.SetParent(rig.transform, false);
            var provider = sourcesGo.AddComponent<UdpHandLandmarkProvider>();
            var launcher = sourcesGo.AddComponent<HandBridgeLauncher>();
            var webcam = sourcesGo.AddComponent<WebcamHandSource>();
            var sim = sourcesGo.AddComponent<SimulatedHandSource>();
            var faceTracker = sourcesGo.AddComponent<UdpFaceTracker>();
            var faceController = gameGo.AddComponent<CrankFaceController>();
            var debugViews = gameGo.AddComponent<CrankKnightDebugViews>();

            Set(launcher, "script", VisionBridgeScript);
            Set(launcher, "arguments", "");
            Set(launcher, "autoLaunch", true);
            sim.enabled = false;

            var engine = Child(rig, "Gesture Engine").AddComponent<GestureEngine>();
            engine.poses.AddRange(lib.Poses);
            engine.relations.AddRange(lib.Relations);
            var loadout = Child(rig, "Hand Loadout").AddComponent<HandLoadout>();
            loadout.options.AddRange(lib.BaseElements);
            var caster = Child(rig, "Spell Caster").AddComponent<SpellCaster>();
            var charge = Child(rig, "Charge FX").AddComponent<ChargeVisualizer>();
            var hands = Child(rig, "Hand Visuals").AddComponent<HandVisualizer>();
            hands.gameObject.SetActive(false);

            Set(handHub, "head", cam.transform);
            SetList(handHub, "sources", webcam, sim);
            Set(sim, "head", cam.transform);
            Set(sim, "hub", handHub);
            Set(webcam, "hub", handHub);
            Set(webcam, "landmarkProvider", provider);
            Set(engine, "hub", handHub);
            Set(engine, "spellBook", lib.Book);
            Set(caster, "engine", engine);
            Set(caster, "spellBook", lib.Book);
            Set(caster, "loadout", loadout);
            Set(caster, "vfxLibrary", AssetDatabase.LoadAssetAtPath<VfxLibrary>(VfxLibraryPath));
            Set(caster, "aimAssistAngle", 26f);
            Set(caster, "aimRange", 34f);
            Set(caster, "castOrigin", player.transform);
            Set(charge, "engine", engine);
            Set(hands, "hub", handHub);
            Set(hands, "engine", engine);
            Set(loadout, "left", lib.Water);
            Set(loadout, "right", lib.Fire);
            loadout.showPicker = false;
            Set(faceController, "face", faceTracker);
            Set(debugViews, "commandPort", 5068);
            EditorUtility.SetDirty(engine);

            // ---------- CrankKnightGame (canonical run loop) ----------
            Set(game, "crank", crank);
            Set(game, "caster", caster);
            Set(game, "loadout", loadout);
            Set(game, "hub", handHub);
            Set(game, "engine", engine);
            Set(game, "cameraTransform", cam.transform);
            Set(game, "floorMat", floor);
            Set(game, "floorAltMat", floorAlt);
            Set(game, "wallMat", wall);
            Set(game, "pillarMat", pillar);
            Set(game, "doorMat", door);
            Set(game, "torchMat", torch);
            Set(game, "playerMat", playerMat);
            Set(game, "playerAccentMat", playerAccent);
            Set(game, "darkMat", dark);
            Set(game, "enemyMat", enemy);
            Set(game, "casterMat", casterMat);
            Set(game, "bossMat", boss);
            Set(game, "eyeMat", eye);
            Set(game, "projectileMat", projectile);
            Set(game, "coinMat", coin);
            Set(game, "healthMat", hpFill);
            Set(game, "healthBackMat", hpBack);
            EditorUtility.SetDirty(game);

            // ---------- HUD ----------
            var hud = Child(rig, "HUD").AddComponent<CrankKnightHUD>();
            Set(hud, "game", game);
            Set(hud, "crank", crank);
            Set(hud, "hub", handHub);
            Set(hud, "caster", caster);
            Set(hud, "face", faceTracker);
            Set(hud, "faceController", faceController);
            Set(hud, "debugViews", debugViews);
            EditorUtility.SetDirty(hud);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[LHAN] Scene built: " + ScenePath);
        }

        private static void AddBuff(string folder, List<BuffDef> pool, string name, ElementDef element, float maxHealthAdd, float damageMul, string flavor)
        {
            string path = folder + "/" + name + ".asset";
            var b = AssetDatabase.LoadAssetAtPath<BuffDef>(path);
            if (b == null)
            {
                b = ScriptableObject.CreateInstance<BuffDef>();
                AssetDatabase.CreateAsset(b, path);
            }
            b.displayName = name;
            b.element = element;
            b.maxHealthAdd = maxHealthAdd;
            b.damageMul = damageMul;
            b.flavor = flavor;
            EditorUtility.SetDirty(b);
            pool.Add(b);
        }

        private static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        private static void EnsureCameraUsageDescription(string text)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var p = so.FindProperty("cameraUsageDescription");
            if (p != null && string.IsNullOrEmpty(p.stringValue))
            {
                p.stringValue = text;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void AddToBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == path))
            {
                list.Add(new EditorBuildSettingsScene(path, true));
                EditorBuildSettings.scenes = list.ToArray();
            }
        }

        private static Material LitMat(string name, Color color, float smoothness, Color emission)
        {
            string path = $"{Art}/{name}.mat";
            EnsureFolder(Art);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        private static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[LHAN] Field '{field}' not found on {target.GetType().Name}");
                return;
            }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Set(Object target, string field, string value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[LHAN] Field '{field}' not found on {target.GetType().Name}");
                return;
            }
            p.stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Set(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[LHAN] Field '{field}' not found on {target.GetType().Name}");
                return;
            }
            p.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Set(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[LHAN] Field '{field}' not found on {target.GetType().Name}");
                return;
            }
            p.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Set(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[LHAN] Field '{field}' not found on {target.GetType().Name}");
                return;
            }
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetList(Object target, string field, params Object[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[LHAN] Field '{field}' not found on {target.GetType().Name}");
                return;
            }
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[LHAN] Field '{field}' not found on {target.GetType().Name}");
                return;
            }
            p.ClearArray();
            foreach (var v in values)
            {
                p.InsertArrayElementAtIndex(p.arraySize);
                p.GetArrayElementAtIndex(p.arraySize - 1).objectReferenceValue = v;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
