using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJ
{
    /// <summary>
    /// 모든 패널의 소유자. 화면 전환은 씬이 아니라 패널 활성/비활성으로 처리한다.
    ///
    /// 중요: 게임이 멈춘 상태(timeScale = 0)에서 UI가 동작해야 하므로
    /// 모든 애니메이션과 대기는 unscaledDeltaTime / WaitForSecondsRealtime 을 쓴다.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("패널")]
        public GameObject startGate;
        public HUDView hud;
        public LevelUpPanel levelUpPanel;
        public FusionPanel fusionPanel;
        public ResultPanel resultPanel;
        public GameObject pausePanel;
        public Text toastText;

        [Header("참조")]
        public GameManager game;
        public LevelSystem level;
        public PartManager partManager;
        public PartDatabase database;

        bool paused;
        float toastTimer;

        void Start()
        {
            if (level != null)
            {
                level.OnLevelUp += HandleLevelUp;
                level.OnFusionLevel += HandleFusionLevel;
            }
            HideAll();
            if (startGate != null) startGate.SetActive(true);
        }

        void Update()
        {
            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastTimer <= 0f && toastText != null) toastText.gameObject.SetActive(false);
            }
        }

        void HideAll()
        {
            if (startGate != null) startGate.SetActive(false);
            if (levelUpPanel != null) levelUpPanel.gameObject.SetActive(false);
            if (fusionPanel != null) fusionPanel.gameObject.SetActive(false);
            if (resultPanel != null) resultPanel.gameObject.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (toastText != null) toastText.gameObject.SetActive(false);
        }

        // ---------- 시작 ----------

        public void ShowStartGate()
        {
            if (startGate != null) startGate.SetActive(true);
        }

        /// <summary>"클릭해서 시작" 버튼에 연결. 브라우저 오디오 정책상 반드시 사용자 입력이 필요하다.</summary>
        public void OnClickStart()
        {
            if (startGate != null) startGate.SetActive(false);
            AudioManager.Instance?.StartMusic();
            game?.BeginRun();
        }

        // ---------- 레벨업 ----------

        void HandleLevelUp(int lv)
        {
            if (database == null || levelUpPanel == null) return;

            game?.SetState(GameState.LevelUp);
            AudioManager.Play(AudioManager.Sfx.LevelUp);

            var choices = database.Draw(3);
            levelUpPanel.Show(choices, chosen =>
            {
                partManager?.Equip(chosen);
                AudioManager.Play(AudioManager.Sfx.PartEquip);
                levelUpPanel.gameObject.SetActive(false);
                ResumeAfterPanel();
            });
        }

        // ---------- 융합 ----------

        void HandleFusionLevel(int lv)
        {
            if (partManager == null || fusionPanel == null) return;

            if (!partManager.CanStartFusion())
            {
                // 기본 부품이 2개 미만이면 다음 융합 레벨로 이월
                partManager.DeferFusion();
                Toast("융합 보류 — 기본 부품이 부족합니다");
                HandleLevelUp(lv);      // 대신 일반 부품 선택을 준다
                return;
            }

            game?.SetState(GameState.Fusion);
            AudioManager.Play(AudioManager.Sfx.FusionStart);

            fusionPanel.Show(partManager.BaseParts, () =>
            {
                fusionPanel.gameObject.SetActive(false);
                ResumeAfterPanel();
            });
        }

        void ResumeAfterPanel()
        {
            // 이월된 융합이 있고 조건이 충족되면 곧바로 이어서 진행
            if (partManager != null && partManager.TryConsumePendingFusion())
            {
                HandleFusionLevel(-1);
                return;
            }

            bool boss = game != null && game.Elapsed >= game.bossTime;
            game?.SetState(boss ? GameState.Boss : GameState.Playing);
        }

        // ---------- 일시정지 ----------

        /// <summary>
        /// 일시정지는 GameState를 바꾸지 않는다. timeScale만 만진다.
        /// 상태를 바꾸면 보스전 중 일시정지 후 일반 상태로 복귀하는 버그가 생긴다.
        /// </summary>
        public void TogglePause()
        {
            if (game == null) return;
            if (!paused && game.State != GameState.Playing && game.State != GameState.Boss) return;

            paused = !paused;
            if (pausePanel != null) pausePanel.SetActive(paused);
            Time.timeScale = paused ? 0f : 1f;
        }

        // ---------- 결과 ----------

        public void ShowResult(RunStats stats, bool victory)
        {
            HideAll();
            resultPanel?.Show(stats, victory);
        }

        public void OnClickRestart() => game?.Restart();

        // ---------- 토스트 ----------

        public void Toast(string message, float seconds = 2.2f)
        {
            if (toastText == null) return;
            toastText.text = message;
            toastText.gameObject.SetActive(true);
            toastTimer = seconds;
        }
    }

    /// <summary>상시 표시 HUD. 체력 / XP / 타이머 / 무게 / 부품 아이콘 / 대시 쿨.</summary>
    public class HUDView : MonoBehaviour
    {
        [Header("참조")]
        public PlayerHealth health;
        public PlayerController player;
        public LevelSystem level;
        public WeightSystem weight;
        public PartManager partManager;
        public GameManager game;
        public BossController boss;

        [Header("위젯")]
        public Image hpFill;
        public Text hpText;
        public Image xpFill;
        public Text levelText;
        public Text timerText;
        public Text weightText;
        public Image dashFill;
        public Text clampText;
        public Transform partIconRoot;
        public Image partIconPrefab;

        [Header("보스")]
        public GameObject bossBar;
        public Image bossFill;
        public Text bossPhaseText;

        readonly List<Image> icons = new List<Image>();

        void Start()
        {
            if (health != null) health.OnHpChanged += OnHp;
            if (partManager != null) partManager.OnPartsChanged += RebuildIcons;
            if (bossBar != null) bossBar.SetActive(false);
            if (game != null) game.OnStateChanged += OnState;
            RebuildIcons();
        }

        void OnState(GameState s)
        {
            if (bossBar != null) bossBar.SetActive(s == GameState.Boss);
        }

        void OnHp(float cur, float max)
        {
            if (hpFill != null) hpFill.fillAmount = max <= 0f ? 0f : cur / max;
            if (hpText != null) hpText.text = $"{Mathf.CeilToInt(cur)} / {Mathf.CeilToInt(max)}";
        }

        void Update()
        {
            if (level != null)
            {
                if (xpFill != null) xpFill.fillAmount = level.Progress01;
                if (levelText != null) levelText.text = level.Level.ToString();
            }

            if (game != null && timerText != null)
            {
                float remain = Mathf.Max(0f, game.bossTime - game.Elapsed);
                timerText.text = $"{Mathf.FloorToInt(remain / 60f):0}:{Mathf.FloorToInt(remain % 60f):00}";
            }

            if (weight != null && weightText != null)
                weightText.text = $"{weight.TierLabel}  {weight.TotalWeight}";

            if (player != null && dashFill != null)
                dashFill.fillAmount = player.DashCooldown01;

            if (clampText != null)
            {
                bool any = AtomApplier.LastClamped.Count > 0;
                clampText.gameObject.SetActive(any);
                if (any) clampText.text = "출력 제한: " + string.Join(", ", AtomApplier.LastClamped);
            }

            if (boss != null && bossFill != null && bossBar != null && bossBar.activeSelf)
            {
                bossFill.fillAmount = boss.Hp01;
                if (bossPhaseText != null)
                    bossPhaseText.text = boss.CurrentPhase == BossController.Phase.Two ? "압축" : "수거";
            }
        }

        void RebuildIcons()
        {
            if (partIconRoot == null || partIconPrefab == null || partManager == null) return;

            for (int i = 0; i < icons.Count; i++) Destroy(icons[i].gameObject);
            icons.Clear();

            foreach (var p in partManager.Parts)
            {
                var img = Instantiate(partIconPrefab, partIconRoot);
                if (p.source != null && p.source.icon != null) img.sprite = p.source.icon;
                img.color = p.isFused ? p.glowColor : Color.white;
                icons.Add(img);
            }
        }
    }
}
