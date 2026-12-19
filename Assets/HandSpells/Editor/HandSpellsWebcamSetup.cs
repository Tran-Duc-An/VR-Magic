using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CyclingToWalking.HandSpells.EditorTools
{
    /// <summary>
    /// Adds the PC webcam hand source to the open Hand Spells scene: WebcamCapture + in-Unity hand models +
    /// WebcamHandSource + preview overlay, registered with the HandTrackingHub. The simulator is disabled,
    /// because the hub picks the most confident source and the simulator always reports 1.0.
    /// Re-running updates the existing rig instead of adding another.
    /// </summary>
    public static class HandSpellsWebcamSetup
    {
        private const string Models = "Assets/HandSpells/Models";
        private const string PalmModel = Models + "/hand_detector.onnx";
        private const string LandmarkModel = Models + "/hand_landmarks_detector.onnx";
        private const string RigName = "Webcam";

        [MenuItem("Tools/Hand Spells/Add Webcam Rig to Open Scene")]
        public static void AddWebcamRigMenu()
        {
            var hub = Object.FindAnyObjectByType<HandTrackingHub>(FindObjectsInactive.Include);
            if (hub == null)
            {
                Debug.LogError("[HandSpells] No HandTrackingHub in the open scene. Build the test scene first.");
                return;
            }

            Transform parent = hub.transform.Find("Hand Sources") ?? hub.transform;
            Transform existing = parent.Find(RigName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(RigName);
            if (existing == null)
            {
                go.transform.SetParent(parent, false);
                Undo.RegisterCreatedObjectUndo(go, "Add Webcam Rig");
            }
            else if (!go.activeSelf)
            {
                Undo.RecordObject(go, "Enable webcam");
                go.SetActive(true);
            }

            var capture = GetOrAdd<WebcamCapture>(go);
            var source = GetOrAdd<WebcamHandSource>(go);
            var preview = GetOrAdd<WebcamPreview>(go);
            MonoBehaviour provider = null;
#if HANDSPELLS_INFERENCE
            var inference = GetOrAdd<InferenceHandLandmarkProvider>(go);
            Set(inference, "capture", capture);
            Set(inference, "palmDetector", AssetDatabase.LoadAssetAtPath<Object>(PalmModel));
            Set(inference, "handLandmark", AssetDatabase.LoadAssetAtPath<Object>(LandmarkModel));
            provider = inference;
            if (AssetDatabase.LoadAssetAtPath<Object>(PalmModel) == null || AssetDatabase.LoadAssetAtPath<Object>(LandmarkModel) == null)
                Debug.LogWarning($"[HandSpells] Hand models missing in {Models}; assign them on InferenceHandLandmarkProvider.");
#else
            Debug.LogWarning("[HandSpells] Package com.unity.ai.inference is not installed; the webcam rig has no landmark provider.");
#endif
            Set(source, "landmarkProvider", provider);
            Set(source, "hub", hub);
            Set(preview, "capture", capture);
            Set(preview, "landmarkProvider", provider);

            // Hub priority: XR hands, then webcam; simulator kept in the list but disabled.
            var so = new SerializedObject(hub);
            var list = so.FindProperty("sources");
            var sources = new List<Object>();
            for (int i = 0; i < list.arraySize; i++)
            {
                var s = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (s != null && s != source) sources.Add(s);
            }
            int simIndex = sources.FindIndex(s => s is SimulatedHandSource);
            sources.Insert(simIndex >= 0 ? simIndex : sources.Count, source);
            list.arraySize = sources.Count;
            for (int i = 0; i < sources.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sources[i];
            so.ApplyModifiedProperties();

            foreach (var sim in Object.FindObjectsByType<SimulatedHandSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(sim, "Disable simulator");
                sim.enabled = false;
            }

            EditorSceneManager.MarkSceneDirty(hub.gameObject.scene);
            Selection.activeGameObject = go;
            Debug.Log("[HandSpells] Webcam rig ready (simulator disabled). Enter Play mode and show your hands to the camera.");
        }

        [MenuItem("Tools/Hand Spells/Use Simulator Instead of Webcam")]
        public static void UseSimulatorMenu()
        {
            foreach (var sim in Object.FindObjectsByType<SimulatedHandSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(sim, "Enable simulator");
                sim.enabled = true;
            }
            foreach (var cam in Object.FindObjectsByType<WebcamHandSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(cam.gameObject, "Disable webcam");
                cam.gameObject.SetActive(false);
                EditorSceneManager.MarkSceneDirty(cam.gameObject.scene);
            }
            Debug.Log("[HandSpells] Simulator enabled, webcam rig disabled.");
        }

        [MenuItem("Tools/Hand Spells/Webcam Rig: Use Phone Stream (MJPEG over WiFi)")]
        public static void UsePhoneStreamMenu()
        {
            string current = "http://192.168.1.2:8080/video";
            var existing = Object.FindAnyObjectByType<MjpegCapture>(FindObjectsInactive.Include);
            if (existing != null) current = new SerializedObject(existing).FindProperty("url").stringValue;
            UseCapture<MjpegCapture>(m => SetString(m, "url", current));
            Debug.Log($"[HandSpells] Webcam rig now reads the phone stream {current}. Change the URL on MjpegCapture in the Inspector.");
        }

        [MenuItem("Tools/Hand Spells/Webcam Rig: Use PC Webcam")]
        public static void UsePcWebcamMenu()
        {
            UseCapture<WebcamCapture>(null);
            Debug.Log("[HandSpells] Webcam rig now reads the local webcam (WebCamTexture).");
        }

        /// <summary>Enables capture T on the webcam rig, disables the other camera sources, and points the provider and preview at it.</summary>
        private static void UseCapture<T>(System.Action<T> configure) where T : MonoBehaviour, ICameraFrameSource
        {
            var rig = Object.FindAnyObjectByType<WebcamHandSource>(FindObjectsInactive.Include);
            if (rig == null) { AddWebcamRigMenu(); rig = Object.FindAnyObjectByType<WebcamHandSource>(FindObjectsInactive.Include); }
            if (rig == null) return;
            GameObject go = rig.gameObject;
            var chosen = GetOrAdd<T>(go);
            configure?.Invoke(chosen);
            foreach (var mb in go.GetComponents<MonoBehaviour>())
            {
                if (!(mb is ICameraFrameSource)) continue;
                Undo.RecordObject(mb, "Switch camera source");
                mb.enabled = mb == chosen;
            }
#if HANDSPELLS_INFERENCE
            var inference = go.GetComponent<InferenceHandLandmarkProvider>();
            if (inference != null) Set(inference, "capture", chosen);
#endif
            var preview = go.GetComponent<WebcamPreview>();
            if (preview != null) Set(preview, "capture", chosen);
            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
        }

        private static void SetString(Object target, string field, string value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) return;
            p.stringValue = value;
            so.ApplyModifiedProperties();
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : Undo.AddComponent<T>(go);
        }

        private static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[HandSpells] Field '{field}' not found on {target.GetType().Name}");
                return;
            }
            p.objectReferenceValue = value;
            so.ApplyModifiedProperties();
        }
    }
}
