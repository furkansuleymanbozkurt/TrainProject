using System.Collections.Generic;
using System.Linq;
using Game.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;

namespace Game.Editor
{
    /// <summary>Menu: Iron Caravan/Build Scene. Writes Assets/Scenes/IronCaravan.unity with camera, light, game and event system.</summary>
    public static class IronCaravanSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/IronCaravan.unity";
        private const string FlatPath = "Assets/Main/Game/Prefabs/Rail_Flat.prefab";
        private const string TurnPath = "Assets/Main/Game/Prefabs/Rail_Turn.prefab";

        [MenuItem("Iron Caravan/Build Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Load assets only after NewScene: a new scene can unload what was loaded before it.
            var flat = AssetDatabase.LoadAssetAtPath<GameObject>(FlatPath);
            var turn = AssetDatabase.LoadAssetAtPath<GameObject>(TurnPath);
            if (flat == null || turn == null)
                Debug.LogWarning("Iron Caravan: rail prefabs not found, rails will be drawn from cubes.");

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.98f, 0.86f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.8f, 0.62f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.32f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.93f, 0.76f, 0.56f);
            RenderSettings.fogStartDistance = 120f;
            RenderSettings.fogEndDistance = 260f;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.9f, 0.75f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.93f, 0.76f, 0.56f);
            cam.orthographic = true;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 400f;
            camGo.AddComponent<AudioListener>();
            var follow = camGo.AddComponent<CameraFollow>();
            var followSo = new SerializedObject(follow);
            followSo.FindProperty("distance").floatValue = 90f;
            followSo.FindProperty("orthographicSize").floatValue = 22f;
            followSo.FindProperty("pitch").floatValue = 40f;
            followSo.FindProperty("yaw").floatValue = 45f;
            followSo.FindProperty("maxSize").floatValue = 48f;
            followSo.ApplyModifiedPropertiesWithoutUndo();

            var gameGo = new GameObject("Iron Caravan");
            gameGo.AddComponent<Sfx>();
            gameGo.AddComponent<BuildController>();
            gameGo.AddComponent<GameUI>();
            var game = gameGo.AddComponent<IronCaravanGame>();
            var so = new SerializedObject(game);
            so.FindProperty("rails.flatPrefab").objectReferenceValue = flat;
            so.FindProperty("rails.turnPrefab").objectReferenceValue = turn;
            so.FindProperty("cameraRig").objectReferenceValue = follow;
            so.FindProperty("viewCamera").objectReferenceValue = cam;
            so.ApplyModifiedPropertiesWithoutUndo();

            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild(ScenePath);
            Debug.Log("Iron Caravan: scene built at " + ScenePath + ". Press Play.");
        }

        private static void AddToBuild(string path)
        {
            var list = EditorBuildSettings.scenes.ToList();
            list.RemoveAll(s => s.path == path);
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
