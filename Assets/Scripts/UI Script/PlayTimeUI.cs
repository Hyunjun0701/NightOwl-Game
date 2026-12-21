using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayTimeUI : MonoBehaviour
{
    enum LoopState
    {
        Ready,
        Stage,
        Ended,
    }

    [SerializeField] int mainStageIndex;

    [SerializeField] TextMeshProUGUI timeUIText;

    [SerializeField] MonsterSpawner enemySpawner;
    [SerializeField] ShopUI shopUI;

    [SerializeField] Image stageFillImage;
    [SerializeField] Image readyFillImage;

    [SerializeField] float[] stageTime; // 스테이지 시간
    [SerializeField] float[] readyTime; // 준비(정비)시간

    [SerializeField] EventTextUI clearText;
    [SerializeField] GameEndUI gameEnd;

    public float allPlayTime;

    [SerializeField] float difficultyTime = 30f;

    LoopState loopState;
    float stateTimer;
    float difficultyRate;

    public int CurrentStageIndex => mainStageIndex;
    public bool IsReadyTime => loopState == LoopState.Ready;
    public bool IsStageTime => loopState == LoopState.Stage;
    public bool IsGameEnded => loopState == LoopState.Ended;

    public void Configure(MonsterSpawner spawner, ShopUI shop, EventTextUI eventText, GameEndUI gameEndUI, float[] readyDurations, float[] stageDurations)
    {
        enemySpawner = spawner;
        shopUI = shop;
        clearText = eventText;
        gameEnd = gameEndUI;
        readyTime = readyDurations;
        stageTime = stageDurations;
        mainStageIndex = 0;
    }

    private void Start()
    {
        if (shopUI == null)
            shopUI = FindAnyObjectByType<ShopUI>(FindObjectsInactive.Include);

        BeginReadyTime();
    }

    private void Update()
    {
        allPlayTime += Time.deltaTime;

        if (loopState == LoopState.Ended)
            return;

        stateTimer += Time.deltaTime;

        if (loopState == LoopState.Ready)
            UpdateReadyTime();
        else if (loopState == LoopState.Stage)
            UpdateStageTime();
    }

    void BeginReadyTime()
    {
        loopState = LoopState.Ready;
        stateTimer = 0f;
        difficultyRate = 0f;

        if (enemySpawner != null)
            enemySpawner.OffSpawn();

        SetFillVisibility(ready: true);
        ShowEvent($"스테이지 {mainStageIndex + 1} 준비 시간");
    }

    void BeginStageTime()
    {
        loopState = LoopState.Stage;
        stateTimer = 0f;
        difficultyRate = 0f;

        if (shopUI != null)
            shopUI.Close();

        if (enemySpawner != null)
            enemySpawner.OnSpawn();

        SetFillVisibility(ready: false);
        ShowEvent($"스테이지 {mainStageIndex + 1} 시작");
    }

    void UpdateReadyTime()
    {
        float duration = GetDuration(readyTime, mainStageIndex, 10f);
        SetReadyTimeFill(duration);
        UpdateTimeText("READY", duration);

        if (stateTimer >= duration)
            BeginStageTime();
    }

    void UpdateStageTime()
    {
        float duration = GetDuration(stageTime, mainStageIndex, 120f);
        SetStageTimeFill(duration);
        UpdateTimeText($"STAGE {mainStageIndex + 1}", duration);
        UpdateDifficulty();

        if (stateTimer >= duration)
            CompleteStage();
    }

    void UpdateDifficulty()
    {
        difficultyRate += Time.deltaTime;
        if (difficultyRate < difficultyTime)
            return;

        difficultyRate = 0f;
        ShowEvent("난이도가 올라갑니다! 조심하세요!");

        if (enemySpawner != null)
            enemySpawner.DifficultUp(mainStageIndex);
    }

    void CompleteStage()
    {
        if (enemySpawner != null)
            enemySpawner.OffSpawn();

        ClearAliveEnemies();

        if (mainStageIndex + 1 >= GetStageCount())
        {
            loopState = LoopState.Ended;
            SetFillVisibility(ready: false);

            if (gameEnd != null)
                gameEnd.OnPanel("STAGE CLEAR", (int)allPlayTime);

            return;
        }

        ShowEvent($"스테이지 {mainStageIndex + 1} 클리어");
        mainStageIndex++;
        BeginReadyTime();
    }

    void ClearAliveEnemies()
    {
        Enemy[] aliveEnemies = FindObjectsByType<Enemy>(FindObjectsInactive.Exclude);
        foreach (Enemy enemy in aliveEnemies)
        {
            if (enemy != null)
                enemy.StageEnd();
        }
    }

    void SetStageTimeFill(float duration)
    {
        if (stageFillImage != null)
            stageFillImage.fillAmount = Mathf.Clamp01(stateTimer / duration);
    }

    void SetReadyTimeFill(float duration)
    {
        if (readyFillImage != null)
            readyFillImage.fillAmount = Mathf.Clamp01(stateTimer / duration);
    }

    void SetFillVisibility(bool ready)
    {
        if (readyFillImage != null)
            readyFillImage.gameObject.SetActive(ready);

        if (stageFillImage != null)
            stageFillImage.gameObject.SetActive(!ready);
    }

    void UpdateTimeText(string label, float duration)
    {
        if (timeUIText == null)
            return;

        float remainTime = Mathf.Max(0f, duration - stateTimer);
        int remainSeconds = Mathf.CeilToInt(remainTime);
        timeUIText.text = $"{label} {remainSeconds / 60:00}:{remainSeconds % 60:00}";
    }

    void ShowEvent(string message)
    {
        if (clearText != null)
            clearText.OnEventPanel(message);
    }

    float GetDuration(float[] durations, int index, float fallback)
    {
        if (durations == null || durations.Length == 0)
            return fallback;

        if (index < 0 || index >= durations.Length)
            return fallback;

        return Mathf.Max(0.1f, durations[index]);
    }

    int GetStageCount()
    {
        int stageCount = stageTime != null && stageTime.Length > 0 ? stageTime.Length : 1;
        if (readyTime != null && readyTime.Length > 0)
            stageCount = Mathf.Min(stageCount, readyTime.Length);

        return Mathf.Max(1, stageCount);
    }
}
