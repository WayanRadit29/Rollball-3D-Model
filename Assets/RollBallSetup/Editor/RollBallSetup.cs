using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class RollBallSetup
{
    public const string ScenePath = "Assets/Scenes/MiniGame.unity";
    private const string ContentPath = "Assets/RollABall";
    private static Font font;
    private static readonly Color ink = Hex("#ECF9FF");
    private static readonly Color panel = Hex("#10213BF5");
    private static double nextCheck;
    internal static bool RollBallBuildInProgress { get; private set; }

    [InitializeOnLoadMethod]
    private static void MonitorLocalValidation()
    {
        EditorApplication.update += RunLocalValidation;
    }

    private static void RunLocalValidation()
    {
        if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isUpdating || EditorApplication.timeSinceStartup < nextCheck)
        {
            return;
        }

        nextCheck = EditorApplication.timeSinceStartup + 1;
        const string request = "Builds/Validation/editor-request.txt";
        if (!File.Exists(request))
        {
            return;
        }

        string command = File.ReadAllText(request).Trim();
        File.Delete(request);
        const string report = "Builds/Validation/editor-result.txt";
        File.WriteAllText(report, $"Running {command}");
        try
        {
            switch (command)
            {
                case "scene": CreateScene(); break;
                case "build": VerifyAndBuild(); break;
                case "playtest": StartPlayValidation(false); break;
                case "loss-tests": StartPlayValidation(true); break;
                default: throw new ArgumentException("Unknown validation step: " + command);
            }

            File.WriteAllText(report, $"PASS {command}");
        }
        catch (Exception error)
        {
            File.WriteAllText(report, error.ToString());
            Debug.LogException(error);
        }
    }

    [MenuItem("Tools/Roll-a-Ball/1. Create MiniGame Scene")]
    public static void CreateScene()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!font)
        {
            throw new InvalidOperationException("Unity UI's built-in font could not be loaded.");
        }

        EnsureFolder(ContentPath);
        EnsureFolder(ContentPath + "/Materials");
        EnsureFolder(ContentPath + "/Navigation");
        EnsureFolder(ContentPath + "/Prefabs");

        AddTag("PickUp");
        AddTag("Enemy");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Hex("#869BB1");
        var lighting = new GameObject("Directional Light").AddComponent<Light>();
        lighting.type = LightType.Directional;
        lighting.color = Hex("#FFF5E6");
        lighting.intensity = 1.45f;
        lighting.shadows = LightShadows.Soft;
        lighting.transform.rotation = Quaternion.Euler(52, -32, 0);
        RenderSettings.sun = lighting;

        var fieldMaterial = Material("Ground", "#294E66", 0.31f);
        var wallMaterial = Material("Walls", "#426981", 0.32f);
        var trimMaterial = Material("Wall Trim", "#6FA5BA", 0.39f);
        var obstacleMaterial = Material("Obstacles", "#365574", 0.31f);
        var crateMaterial = Material("Movable Crate", "#8A663D", 0.2f);
        var pickupMaterial = Material("PickUp", "#FFC143", 0.44f);
        var enemyMaterial = Material("Enemy", "#EF665A", 0.28f);
        var playerMaterial = Material("Player", "#41E4E6", 0.55f);

        var arena = new GameObject("Arena").transform;
        Primitive("Ground", PrimitiveType.Plane, arena, Vector3.zero,
            new Vector3(2, 1, 2), fieldMaterial);

        var walls = new GameObject("Walls").transform;
        walls.SetParent(arena, false);
        Wall(walls, "West", new Vector3(-10, 0.34f, 0), new Vector3(0.55f, 0.68f, 20.55f), wallMaterial, trimMaterial);
        Wall(walls, "East", new Vector3(10, 0.34f, 0), new Vector3(0.55f, 0.68f, 20.55f), wallMaterial, trimMaterial);
        Wall(walls, "South", new Vector3(0, 0.34f, -10), new Vector3(19.45f, 0.68f, 0.55f), wallMaterial, trimMaterial);
        Wall(walls, "North", new Vector3(0, 0.34f, 10), new Vector3(19.45f, 0.68f, 0.55f), wallMaterial, trimMaterial);

        var staticObstacles = new GameObject("Static Obstacles").transform;
        staticObstacles.SetParent(arena, false);
        Primitive("West Block", PrimitiveType.Cube, staticObstacles, new Vector3(-4.3f, 0.61f, 0.5f),
            new Vector3(2, 1.22f, 1.35f), obstacleMaterial);
        Primitive("East Block", PrimitiveType.Cube, staticObstacles, new Vector3(4.5f, 0.48f, 2.6f),
            new Vector3(1.35f, 0.96f, 2.4f), obstacleMaterial);
        var ramp = Primitive("Ramp", PrimitiveType.Cube, staticObstacles, new Vector3(4.5f, 0.32f, -3.65f),
            new Vector3(2.7f, 0.34f, 1.6f), obstacleMaterial);
        ramp.transform.localRotation = Quaternion.Euler(0, 0, 16);

        var surface = arena.gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        if (surface.navMeshData == null || NavMesh.CalculateTriangulation().vertices.Length == 0)
        {
            throw new InvalidOperationException("The arena NavMesh did not bake.");
        }

        string navMeshPath = ContentPath + "/Navigation/Arena NavMesh.asset";
        AssetDatabase.DeleteAsset(navMeshPath);
        AssetDatabase.CreateAsset(surface.navMeshData, navMeshPath);
        EditorUtility.SetDirty(surface);
        Debug.Log($"ROLLBALL baked NavMesh with {NavMesh.CalculateTriangulation().vertices.Length} vertices");

        var backdrop = Primitive("Backdrop", PrimitiveType.Plane, null, new Vector3(0, -0.24f, 0),
            new Vector3(16, 1, 16), Material("Backdrop", "#17273B", 0.24f));
        Object.DestroyImmediate(backdrop.GetComponent<Collider>());

        var player = Primitive("Player", PrimitiveType.Sphere, null, new Vector3(0, 0.52f, 0), Vector3.one, playerMaterial);
        var body = player.AddComponent<Rigidbody>();
        body.linearDamping = 3.2f;
        body.angularDamping = 0.45f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var input = player.AddComponent<PlayerInput>();
        input.actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
        input.defaultActionMap = "Player";
        input.notificationBehavior = PlayerNotifications.SendMessages;
        var playerController = player.AddComponent<PlayerController>();

        var camera = new GameObject("Main Camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Hex("#17273B");
        camera.orthographic = true;
        camera.orthographicSize = 12.25f;
        camera.transform.SetPositionAndRotation(new Vector3(0, 19.4f, -13.6f), Quaternion.Euler(55, 0, 0));
        camera.gameObject.AddComponent<AudioListener>();
        Link(camera.gameObject.AddComponent<CameraController>(), "player", player.transform);

        var pickup = Primitive("PickUp", PrimitiveType.Cube, null, Vector3.zero,
            Vector3.one * 0.55f, pickupMaterial);
        pickup.tag = "PickUp";
        pickup.transform.rotation = Quaternion.Euler(35, 45, 18);
        pickup.GetComponent<Collider>().isTrigger = true;
        var pickupBody = pickup.AddComponent<Rigidbody>();
        pickupBody.isKinematic = true;
        pickupBody.useGravity = false;
        pickup.AddComponent<Rotator>();
        var pickupPrefab = PrefabUtility.SaveAsPrefabAsset(pickup, ContentPath + "/Prefabs/PickUp.prefab");
        Object.DestroyImmediate(pickup);

        var pickups = new GameObject("Pick Ups").transform;
        var positions = new[]
        {
            new Vector2(0, 7.4f), new Vector2(3.65f, 7.2f), new Vector2(7.65f, 5.35f),
            new Vector2(8.1f, 0.8f), new Vector2(7.4f, -4.8f), new Vector2(4, -7.2f),
            new Vector2(0, -7.6f), new Vector2(-4.05f, -7.2f), new Vector2(-7.45f, -4.9f),
            new Vector2(-8.1f, 0), new Vector2(-7.5f, 4.85f), new Vector2(-4.2f, 7.1f)
        };
        for (int index = 0; index < positions.Length; index++)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab, pickups);
            instance.name = $"PickUp {index + 1:00}";
            instance.transform.localPosition = new Vector3(positions[index].x, 0.62f, positions[index].y);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
        }

        var enemy = new GameObject("Enemy");
        var desiredSpawn = new Vector3(7.5f, 0.1f, 7.9f);
        if (!NavMesh.SamplePosition(desiredSpawn, out NavMeshHit spawn, 1f, NavMesh.AllAreas))
        {
            throw new InvalidOperationException("The Enemy spawn could not be placed on the baked NavMesh.");
        }
        enemy.transform.position = spawn.position;
        var enemyBody = Primitive("EnemyBody", PrimitiveType.Cube, enemy.transform, new Vector3(0, 0.48f, 0),
            new Vector3(0.95f, 0.96f, 0.95f), enemyMaterial);
        enemyBody.tag = "Enemy";
        var enemyBodyPhysics = enemy.AddComponent<Rigidbody>();
        enemyBodyPhysics.isKinematic = true;
        enemyBodyPhysics.useGravity = false;
        var agent = enemy.AddComponent<NavMeshAgent>();
        agent.enabled = false;
        agent.speed = 1.75f;
        agent.acceleration = 7f;
        agent.angularSpeed = 540f;
        agent.radius = 0.48f;
        agent.height = 0.96f;
        var enemyMovement = enemy.AddComponent<EnemyMovement>();
        Link(enemyMovement, "player", player.transform);

        var crate = Primitive("Movable Crate", PrimitiveType.Cube, null, new Vector3(-2.45f, 0.52f, -3.2f),
            Vector3.one, crateMaterial);
        var crateBody = crate.AddComponent<Rigidbody>();
        crateBody.mass = 0.5f;
        crateBody.linearDamping = 2.1f;
        crateBody.angularDamping = 1.8f;
        var carving = crate.AddComponent<NavMeshObstacle>();
        carving.shape = NavMeshObstacleShape.Box;
        carving.size = Vector3.one;
        carving.carving = true;
        PrefabUtility.SaveAsPrefabAssetAndConnect(crate, ContentPath + "/Prefabs/Movable Crate.prefab", InteractionMode.AutomatedAction);

        var round = new GameObject("Round Controller").AddComponent<RoundController>();
        Link(playerController, "round", round);
        Link(round, "pickups", pickups);
        Link(round, "player", playerController);
        Link(round, "enemy", enemyMovement);
        CreateHud(round);

        EditorSceneManager.SaveScene(scene, ScenePath);
        var preserved = EditorBuildSettings.scenes.Where(sceneEntry => sceneEntry.path != ScenePath)
            .Select(sceneEntry => new EditorBuildSettingsScene(sceneEntry.path, false));
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }.Concat(preserved).ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("ROLLBALL scene saved to " + ScenePath);
    }

    [MenuItem("Tools/Roll-a-Ball/2. Validate and Build Windows")]
    public static void VerifyAndBuild()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var objects = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
        int missingScripts = objects.Sum(item => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject));
        var player = Object.FindAnyObjectByType<PlayerController>();
        var round = Object.FindAnyObjectByType<RoundController>();
        var enemy = Object.FindAnyObjectByType<EnemyMovement>();
        var camera = Object.FindAnyObjectByType<CameraController>();
        var surface = Object.FindAnyObjectByType<NavMeshSurface>();
        if (missingScripts > 0 || objects.Count(item => item.CompareTag("PickUp")) != 12 ||
            !surface || !surface.navMeshData || !player || !round || !enemy || !camera)
        {
            throw new InvalidOperationException($"Scene verification failed. Missing scripts: {missingScripts}.");
        }

        CheckLinks(player, "round");
        CheckLinks(camera, "player");
        CheckLinks(enemy, "player");
        CheckLinks(round, "pickups", "player", "enemy", "scoreText", "timerText", "resultPanel", "resultText", "resultDetail");
        var enemyBody = enemy.GetComponent<Rigidbody>();
        if (enemyBody == null || !enemyBody.isKinematic)
        {
            throw new InvalidOperationException("The enemy needs a kinematic Rigidbody for collision callbacks.");
        }

        if (player.GetComponent<PlayerInput>().actions.FindAction("Player/Move") == null ||
            objects.Where(item => item.CompareTag("PickUp")).Any(item => !item.GetComponent<Collider>().isTrigger ||
                !item.GetComponent<Rigidbody>().isKinematic || !item.GetComponent<Rotator>()))
        {
            throw new InvalidOperationException("Input actions or pickup setup is incomplete.");
        }

        Debug.Log($"ROLLBALL scene checks PASS: {objects.Length} objects, {missingScripts} missing scripts, all gameplay references assigned.");
        string destination = Path.GetFullPath("Builds/Windows/Roll-a-Ball.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        BuildReport report;
        RollBallBuildInProgress = true;
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = destination,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.StrictMode
            });
        }
        finally
        {
            RollBallBuildInProgress = false;
        }

        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new InvalidOperationException($"Build result: {report.summary.result}, errors: {report.summary.totalErrors}");
        }

        Debug.Log($"ROLLBALL Windows build PASS: {report.summary.totalErrors} errors, {report.summary.totalWarnings} warnings, {report.summary.totalSize} bytes.");
        File.WriteAllText("Builds/Validation/build-result.txt",
            $"{report.summary.result}: {report.summary.totalErrors} errors, {report.summary.totalWarnings} warnings, {report.summary.totalSize} bytes.");
    }

    private static void StartPlayValidation(bool lossTestsOnly)
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        SessionState.SetBool("RollBall.PlayValidation", true);
        SessionState.SetBool("RollBall.LossTestsOnly", lossTestsOnly);
        Type gameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        EditorWindow.GetWindow(gameView).Focus();
        EditorApplication.EnterPlaymode();
    }

    private static void CreateHud(RoundController round)
    {
        var root = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scale = root.GetComponent<CanvasScaler>();
        scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution = new Vector2(1280, 720);
        scale.matchWidthOrHeight = 0.5f;

        var scoreBox = Box("Score Panel", root.transform, new Vector2(0, 1), new Vector2(26, -24), new Vector2(216, 51));
        scoreBox.pivot = new Vector2(0, 1);
        var score = Label("CountText", scoreBox, "Pickups  0 / 12", 25, ink, Vector2.zero, new Vector2(210, 49));

        var timerBox = Box("Timer Panel", root.transform, new Vector2(1, 1), new Vector2(-26, -24), new Vector2(180, 51));
        timerBox.pivot = Vector2.one;
        var timer = Label("TimeText", timerBox, "Time  60s", 25, Hex("#FFE09C"), Vector2.zero, new Vector2(177, 49));

        var controls = Box("Controls Panel", root.transform, new Vector2(0.5f, 0), new Vector2(0, 21), new Vector2(318, 40));
        controls.pivot = new Vector2(0.5f, 0);
        Label("Controls", controls, "Move with WASD or arrow keys", 19, ink, Vector2.zero, new Vector2(310, 40));

        var result = Box("Result Panel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 22), new Vector2(390, 136));
        var resultText = Label("ResultText", result, "You win!", 42, ink, new Vector2(0, 20), new Vector2(380, 58));
        var detail = Label("ResultDetail", result, "All collectibles found.", 21, Hex("#B2D1DF"), new Vector2(0, -30), new Vector2(375, 36));
        result.gameObject.SetActive(false);

        Link(round, "scoreText", score);
        Link(round, "timerText", timer);
        Link(round, "resultPanel", result.gameObject);
        Link(round, "resultText", resultText);
        Link(round, "resultDetail", detail);
    }

    private static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var node = new GameObject(name, typeof(RectTransform));
        var image = node.AddComponent<Image>();
        image.color = panel;
        image.raycastTarget = false;
        return Rect(node, parent, anchor, position, size);
    }

    private static Text Label(string name, Transform parent, string contents, int size, Color color,
        Vector2 position, Vector2 dimensions)
    {
        var node = new GameObject(name, typeof(RectTransform));
        Rect(node, parent, new Vector2(0.5f, 0.5f), position, dimensions);
        var label = node.AddComponent<Text>();
        label.font = font;
        label.text = contents;
        label.fontSize = size;
        label.fontStyle = size >= 25 ? FontStyle.Bold : FontStyle.Normal;
        label.color = color;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Rect(GameObject node, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var rect = node.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static void Wall(Transform parent, string name, Vector3 position, Vector3 size, Material body, Material trim)
    {
        Primitive(name + " Wall", PrimitiveType.Cube, parent, position, size, body);
        var cap = Primitive(name + " Trim", PrimitiveType.Cube, parent, position + new Vector3(0, 0.35f, 0),
            new Vector3(size.x, 0.08f, size.z), trim);
        Object.DestroyImmediate(cap.GetComponent<Collider>());
    }

    private static GameObject Primitive(string name, PrimitiveType type, Transform parent, Vector3 position,
        Vector3 scale, Material material)
    {
        var node = GameObject.CreatePrimitive(type);
        node.name = name;
        node.transform.SetParent(parent, false);
        node.transform.localPosition = position;
        node.transform.localScale = scale;
        node.GetComponent<Renderer>().sharedMaterial = material;
        return node;
    }

    private static Material Material(string name, string color, float smoothness)
    {
        string path = ContentPath + "/Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", Hex(color));
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Color Hex(string value)
    {
        ColorUtility.TryParseHtmlString(value, out Color parsed);
        return parsed;
    }

    private static void EnsureFolder(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }
    }

    private static void Link(Object target, string field, Object value)
    {
        var data = new SerializedObject(target);
        data.FindProperty(field).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CheckLinks(Object target, params string[] fields)
    {
        var data = new SerializedObject(target);
        foreach (string field in fields)
        {
            if (data.FindProperty(field).objectReferenceValue == null)
            {
                throw new InvalidOperationException($"{target.name}.{field} is not assigned.");
            }
        }
    }

    private static void AddTag(string name)
    {
        var data = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var tags = data.FindProperty("tags");
        for (int index = 0; index < tags.arraySize; index++)
        {
            if (tags.GetArrayElementAtIndex(index).stringValue == name)
            {
                return;
            }
        }

        int end = tags.arraySize;
        tags.InsertArrayElementAtIndex(end);
        tags.GetArrayElementAtIndex(end).stringValue = name;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}

public sealed class RollBallBuildShaderFilter : IPreprocessComputeShaders
{
    public int callbackOrder => 0;

    public void OnProcessComputeShader(ComputeShader shader, string kernelName, IList<ShaderCompilerData> variants)
    {
        if (RollBallSetup.RollBallBuildInProgress &&
            AssetDatabase.GetAssetPath(shader).StartsWith("Packages/com.unity.ai.inference/", StringComparison.Ordinal))
        {
            variants.Clear();
        }
    }
}
