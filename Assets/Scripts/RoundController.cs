using UnityEngine;
using UnityEngine.UI;

public sealed class RoundController : MonoBehaviour
{
    private enum RoundState
    {
        Playing,
        Won,
        TimedOut,
        Caught
    }

    [SerializeField, Min(1f)] private float durationSeconds = 60f;
    [SerializeField] private Transform pickups;
    [SerializeField] private PlayerController player;
    [SerializeField] private EnemyMovement enemy;
    [SerializeField] private Text scoreText;
    [SerializeField] private Text timerText;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private Text resultText;
    [SerializeField] private Text resultDetail;

    private RoundState state = RoundState.Playing;
    private double deadline;
    private int total;
    private int collected;
    private int displayedSeconds = -1;

    public bool IsPlaying => state == RoundState.Playing;

    private void Start()
    {
        total = pickups.childCount;
        deadline = Time.timeAsDouble + durationSeconds;
        resultPanel.SetActive(false);
        UpdateScore();
        UpdateTimer(durationSeconds);
    }

    private void Update()
    {
        if (CanPlay())
        {
            UpdateTimer(deadline - Time.timeAsDouble);
        }
    }

    public void Collect(GameObject pickup)
    {
        if (!CanPlay() || !pickup.activeSelf || pickup.transform.parent != pickups)
        {
            return;
        }

        pickup.SetActive(false);
        collected++;
        UpdateScore();

        if (collected == total)
        {
            Finish(RoundState.Won, "You win!", "All collectibles found.");
        }
    }

    public void CaughtByEnemy()
    {
        if (CanPlay())
        {
            Finish(RoundState.Caught, "You lose!", "The enemy caught you.");
        }
    }

    private bool CanPlay()
    {
        if (!IsPlaying)
        {
            return false;
        }

        // Physics callbacks can arrive before Update checks the countdown.
        if (Time.timeAsDouble >= deadline)
        {
            Finish(RoundState.TimedOut, "Time's up!", "The countdown reached zero.");
            return false;
        }

        return true;
    }

    private void UpdateScore()
    {
        scoreText.text = $"Pickups  {collected} / {total}";
    }

    private void UpdateTimer(double remaining)
    {
        int seconds = Mathf.CeilToInt(Mathf.Max(0f, (float)remaining));
        if (seconds == displayedSeconds)
        {
            return;
        }

        displayedSeconds = seconds;
        timerText.text = $"Time  {seconds:00}s";
    }

    private void Finish(RoundState outcome, string title, string detail)
    {
        state = outcome;
        UpdateTimer(outcome == RoundState.TimedOut ? 0 : deadline - Time.timeAsDouble);
        player.StopMovement();
        enemy.StopChasing();

        if (outcome == RoundState.Won)
        {
            enemy.gameObject.SetActive(false);
        }
        else if (outcome == RoundState.Caught)
        {
            player.gameObject.SetActive(false);
        }

        resultText.text = title;
        resultDetail.text = detail;
        resultPanel.SetActive(true);
    }
}
