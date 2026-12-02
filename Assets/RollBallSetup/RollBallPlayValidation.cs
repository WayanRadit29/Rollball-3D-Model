#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class RollBallPlayValidation : MonoBehaviour
{
    private const string LogPath = "Builds/Validation/playtest.txt";
    private Keyboard keyboard;
    private Mouse mouse;
    private Gamepad gamepad;
    private PlayerController player;
    private RoundController round;
    private EnemyMovement enemy;
    private NavMeshAgent agent;
    private Rigidbody body;
    private Transform pickups;
    private Text score;
    private Text timer;
    private Text result;
    private GameObject resultPanel;
    private int runtimeErrors;
    private InputSettings.BackgroundBehavior previousBackgroundBehavior;
    private InputSettings.EditorInputBehaviorInPlayMode previousEditorBehavior;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        if (!SessionState.GetBool("RollBall.PlayValidation", false))
        {
            return;
        }

        SessionState.EraseBool("RollBall.PlayValidation");
        var runner = new GameObject("Temporary Roll-a-Ball Validation").AddComponent<RollBallPlayValidation>();
        DontDestroyOnLoad(runner.gameObject);
        File.WriteAllText(LogPath, "Unity Editor Play Mode validation\n");
        runner.StartCoroutine(runner.Run());
    }

    private IEnumerator Run()
    {
        Application.logMessageReceived += LogError;
        previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
        previousEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        gamepad = InputSystem.AddDevice<Gamepad>();
        yield return new WaitForSecondsRealtime(0.3f);
        FindSceneObjects();

        if (SessionState.GetBool("RollBall.LossTestsOnly", false))
        {
            SessionState.EraseBool("RollBall.LossTestsOnly");
            yield return ValidateDefeats();
            yield break;
        }

        if (!Check(score.text == "Pickups  0 / 12" && timer.text == "Time  60s" &&
            !resultPanel.activeSelf && agent.isOnNavMesh, "Scene starts at 0/12 and 60 seconds, baked NavMesh active"))
        {
            yield break;
        }

        Quaternion originalRotation = pickups.GetChild(0).rotation;
        Vector3 cameraOffset = Camera.main.transform.position - player.transform.position;
        Vector3 position = body.position;
        Vector3 agentPosition = enemy.transform.position;
        PlayerInput input = player.GetComponent<PlayerInput>();
        input.SwitchCurrentControlScheme("Keyboard&Mouse", keyboard, mouse);
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
        InputSystem.Update();
        yield return new WaitForSeconds(0.65f);
        File.AppendAllText(LogPath, $"D key {keyboard.dKey.isPressed}, action {input.actions["Move"].ReadValue<Vector2>()}, ball {FormatPosition(body.position)}, focus {Application.isFocused}\n");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());

        if (!Check(body.position.x > position.x + 0.6f && body.position.y > 0.4f, "WASD applies Rigidbody force and ball stays on the floor") ||
            !Check(Quaternion.Angle(originalRotation, pickups.GetChild(0).rotation) > 5f, "Pickups rotate in Play Mode") ||
            !Check(Vector3.Distance(Camera.main.transform.position - player.transform.position, cameraOffset) < 0.05f, "Camera follows at a fixed offset") ||
            !Check(Vector3.Distance(enemy.transform.position, agentPosition) > 0.2f && agent.hasPath,
                "NavMeshAgent paths toward the player"))
        {
            yield break;
        }

        position = body.position;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.DownArrow));
        InputSystem.Update();
        yield return new WaitForSeconds(0.55f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        if (!Check(body.position.z < position.z - 0.4f, "Arrow keys apply Rigidbody force"))
        {
            yield break;
        }
        yield return Capture("gameplay.png");

        input.SwitchCurrentControlScheme("Gamepad", gamepad);
        int[] route = { 6, 7, 8, 9, 10, 11, 0, 1, 2, 3, 4, 5 };
        int collected = 0;
        foreach (int index in route)
        {
            Transform pickup = pickups.GetChild(index);
            double limit = Time.timeAsDouble + 6;
            while (pickup.gameObject.activeSelf && round.IsPlaying && Time.timeAsDouble < limit)
            {
                Vector3 delta = pickup.position - body.position;
                Vector2 delta2 = new Vector2(delta.x, delta.z);
                Vector2 speed = new Vector2(body.linearVelocity.x, body.linearVelocity.z);
                Vector2 desired = delta2.normalized * Mathf.Min(5.7f, delta2.magnitude * 3.1f);
                Vector2 stick = Vector2.ClampMagnitude((desired * 3.2f + (desired - speed) * 3.5f) / 22f, 1f);
                InputSystem.QueueStateEvent(gamepad, new GamepadState { leftStick = stick });
                yield return null;
            }

            collected++;
            if (!Check(!pickup.gameObject.activeSelf && score.text == $"Pickups  {collected} / 12",
                $"Physics trigger collected {pickup.name}, score {collected}/12 ({FormatPosition(body.position)})"))
            {
                yield break;
            }
        }

        string frozenTimer = timer.text;
        if (!Check(resultPanel.activeSelf && result.text == "You win!" && !round.IsPlaying &&
            body.isKinematic && !enemy.gameObject.activeSelf && frozenTimer != "Time  00s",
            "Victory before timeout freezes player and removes enemy"))
        {
            yield break;
        }

        yield return Capture("game-result.png");
        yield return new WaitForSecondsRealtime(1.2f);
        if (!Check(frozenTimer == timer.text && result.text == "You win!", "Winning freezes countdown and result"))
        {
            yield break;
        }

        InputSystem.QueueStateEvent(gamepad, new GamepadState());
        InputSystem.Update();
        yield return SceneManager.LoadSceneAsync(0);
        yield return new WaitForSecondsRealtime(0.25f);
        FindSceneObjects();
        yield return ValidateDefeats();
    }

    private IEnumerator ValidateDefeats()
    {
        double caughtLimit = Time.timeAsDouble + 18;
        while (round.IsPlaying && Time.timeAsDouble < caughtLimit)
        {
            yield return null;
        }

        File.AppendAllText(LogPath, $"Catch result '{result.text}', panel {resultPanel.activeSelf}, on mesh {agent.isOnNavMesh}, player {FormatPosition(body.position)}, enemy {FormatPosition(enemy.transform.position)}, time '{timer.text}'\n");
        if (!Check(resultPanel.activeSelf && result.text == "You lose!" && !player.gameObject.activeSelf &&
            agent.isStopped && timer.text != "Time  00s", "Enemy chase results in actual collision defeat"))
        {
            yield break;
        }

        string frozenTimer = timer.text;
        yield return new WaitForSecondsRealtime(1.2f);
        if (!Check(frozenTimer == timer.text, "Being caught freezes the countdown"))
        {
            yield break;
        }

        yield return SceneManager.LoadSceneAsync(0);
        yield return new WaitForSecondsRealtime(0.25f);
        FindSceneObjects();
        agent.isStopped = true;
        Time.timeScale = 5f;
        double timeoutLimit = Time.realtimeSinceStartupAsDouble + 36;
        while (round.IsPlaying && Time.realtimeSinceStartupAsDouble < timeoutLimit)
        {
            yield return null;
        }
        Time.timeScale = 1f;

        if (!Check(resultPanel.activeSelf && result.text == "Time's up!" && !round.IsPlaying &&
            timer.text == "Time  00s" && body.isKinematic && agent.isStopped, "Actual 60-second countdown produces timeout defeat (clock accelerated, enemy held)"))
        {
            yield break;
        }

        round.Collect(pickups.GetChild(0).gameObject);
        round.CaughtByEnemy();
        yield return new WaitForSecondsRealtime(1.2f);
        if (Check(score.text == "Pickups  0 / 12" && timer.text == "Time  00s" && result.text == "Time's up!",
            "Terminal result cannot be overwritten by pickup or enemy events") &&
            Check(runtimeErrors == 0, "No runtime exceptions or errors in all rounds"))
        {
            Finish("PASS");
        }
    }

    private void FindSceneObjects()
    {
        player = FindAnyObjectByType<PlayerController>();
        round = FindAnyObjectByType<RoundController>();
        enemy = FindAnyObjectByType<EnemyMovement>();
        agent = enemy.GetComponent<NavMeshAgent>();
        body = player.GetComponent<Rigidbody>();
        pickups = GameObject.Find("Pick Ups").transform;
        var canvas = GameObject.Find("Canvas").transform;
        score = canvas.Find("Score Panel/CountText").GetComponent<Text>();
        timer = canvas.Find("Timer Panel/TimeText").GetComponent<Text>();
        resultPanel = canvas.Find("Result Panel").gameObject;
        result = canvas.Find("Result Panel/ResultText").GetComponent<Text>();
    }

    private IEnumerator Capture(string filename)
    {
        yield return new WaitForEndOfFrame();
        string directory = Path.GetFullPath("docs/screenshots");
        Directory.CreateDirectory(directory);
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture(2);
        File.WriteAllBytes(Path.Combine(directory, filename), shot.EncodeToPNG());
        File.AppendAllText(LogPath, $"Captured actual Game View: {filename} ({shot.width}x{shot.height})\n");
        Destroy(shot);
    }

    private bool Check(bool condition, string message)
    {
        File.AppendAllText(LogPath, $"{(condition ? "PASS" : "FAIL")} {message}\n");
        if (!condition)
        {
            Finish("FAIL");
        }
        return condition;
    }

    private void LogError(string message, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            runtimeErrors++;
            File.AppendAllText(LogPath, $"UNITY {type}: {message}\n{stack}\n");
        }
    }

    private void Finish(string status)
    {
        Time.timeScale = 1f;
        InputSystem.RemoveDevice(keyboard);
        InputSystem.RemoveDevice(mouse);
        InputSystem.RemoveDevice(gamepad);
        InputSystem.settings.backgroundBehavior = previousBackgroundBehavior;
        InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorBehavior;
        Application.logMessageReceived -= LogError;
        File.AppendAllText(LogPath, "RESULT " + status + "\n");
        EditorApplication.ExitPlaymode();
    }

    private static string FormatPosition(Vector3 value)
    {
        return $"{value.x:F2}, {value.y:F2}, {value.z:F2}";
    }
}
#endif
