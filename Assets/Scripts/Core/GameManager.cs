using System;
using System.Collections.Generic;
using UnityEngine;

namespace MJ
{
    /// <summary>한 판의 결과 집계. 결과 화면과 AI 로그에 함께 쓰인다.</summary>
    [Serializable]
    public class RunStats
    {
        public float survivedSeconds;
        public int kills;
        public int scrapCollected;
        public int maxWeight;
        public int fusionCount;
        public int fusionDiscarded;
        public int fallbackCount;
        public int partsEjected;
        public bool bossDefeated;
        public bool tookNoDamage = true;
        public List<string> finalPartNames = new List<string>();

        public int Score()
        {
            int s = 0;
            s += kills * 10;
            s += scrapCollected * 2;
            s += Mathf.RoundToInt(survivedSeconds) * 5;
            s += fusionCount * 150;
            if (bossDefeated) s += 3000;
            if (tookNoDamage) s += 2000;
            return s;
        }

        public void Reset()
        {
            survivedSeconds = 0; kills = 0; scrapCollected = 0; maxWeight = 0;
            fusionCount = 0; fusionDiscarded = 0; fallbackCount = 0; partsEjected = 0;
            bossDefeated = false; tookNoDamage = true;
            finalPartNames.Clear();
        }
    }

    /// <summary>
    /// 게임 상태 기계. 씬은 하나이고 화면 전환은 패널 활성/비활성으로만 처리한다.
    /// timeScale을 만지는 유일한 주체(HitStop 제외)여야 한다.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("참조")]
        public PlayerController player;
        public PlayerHealth playerHealth;
        public PartManager partManager;
        public EnemySpawner spawner;
        public BossController boss;
        public UIManager ui;

        [Header("진행")]
        [Tooltip("보스 등장까지의 시간(초)")]
        public float bossTime = 420f;

        public GameState State { get; private set; } = GameState.Boot;
        public float Elapsed { get; private set; }
        public readonly RunStats Stats = new RunStats();

        public event Action<GameState> OnStateChanged;

        bool bossSpawned;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 0f;    // "클릭해서 시작" 전까지 정지
            FusionPanel.ResetStatic();   // 이전 판의 융합 기록이 남지 않도록
        }

        void Start()
        {
            if (playerHealth != null) playerHealth.OnDeath += HandleDeath;
            if (boss != null) boss.OnBossDefeated += HandleVictory;
            ui?.ShowStartGate();
        }

        /// <summary>브라우저 오디오 정책 때문에 첫 사용자 입력이 반드시 필요하다.</summary>
        public void BeginRun()
        {
            Stats.Reset();
            Elapsed = 0f;
            bossSpawned = false;
            SetState(GameState.Playing);
        }

        void Update()
        {
            if (State != GameState.Playing && State != GameState.Boss) return;

            Elapsed += Time.deltaTime;
            Stats.survivedSeconds = Elapsed;

            if (!bossSpawned && Elapsed >= bossTime)
            {
                bossSpawned = true;
                SpawnBoss();
            }

            if (Input.GetKeyDown(KeyCode.Escape)) ui?.TogglePause();
        }

        void SpawnBoss()
        {
            spawner?.StopSpawning();
            spawner?.ClearAll();
            SetState(GameState.Boss);
            boss?.Appear();
        }

        public void SetState(GameState s)
        {
            State = s;
            // Playing/Boss 외에는 게임을 멈춘다. 모든 UI는 unscaled 시간을 써야 한다.
            Time.timeScale = (s == GameState.Playing || s == GameState.Boss) ? 1f : 0f;
            OnStateChanged?.Invoke(s);
        }

        void HandleDeath()
        {
            if (State == GameState.Result) return;
            FinishRun(false);
        }

        void HandleVictory()
        {
            if (State == GameState.Result) return;
            Stats.bossDefeated = true;
            FinishRun(true);
        }

        void FinishRun(bool victory)
        {
            if (partManager != null)
            {
                Stats.maxWeight = Mathf.Max(Stats.maxWeight, partManager.TotalWeight);
                Stats.finalPartNames.Clear();
                foreach (var p in partManager.Parts) Stats.finalPartNames.Add(p.displayName);
            }
            SetState(GameState.Result);
            SaveManager.SubmitScore(Stats.Score());
            ui?.ShowResult(Stats, victory);
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }
    }

    /// <summary>최고 기록 저장. WebGL의 PlayerPrefs는 IndexedDB라 시크릿 모드에서 실패할 수 있다.</summary>
    public static class SaveManager
    {
        const string KEY = "mj_best_score";

        public static int BestScore
        {
            get
            {
                try { return PlayerPrefs.GetInt(KEY, 0); }
                catch { return 0; }
            }
        }

        public static void SubmitScore(int score)
        {
            try
            {
                if (score > PlayerPrefs.GetInt(KEY, 0))
                {
                    PlayerPrefs.SetInt(KEY, score);
                    PlayerPrefs.Save();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] 저장 실패(무시): " + e.Message);
            }
        }
    }
}
