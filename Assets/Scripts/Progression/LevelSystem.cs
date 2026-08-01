using System;
using UnityEngine;

namespace MJ
{
    /// <summary>바닥의 고철. 콜라이더 없이 거리 계산으로만 처리한다(수백 개가 동시에 있을 수 있음).</summary>
    public class ScrapPickup : MonoBehaviour
    {
        public int value = 1;
        public float attractSpeed = 11f;
        public float lifetime = 25f;

        static Transform player;
        static PlayerController pc;

        float life;
        bool attracting;

        public void Init(int v)
        {
            value = v;
            life = lifetime;
            attracting = false;
        }

        void OnEnable()
        {
            if (player == null)
            {
                var go = GameObject.FindGameObjectWithTag("Player");
                if (go != null) { player = go.transform; pc = go.GetComponent<PlayerController>(); }
            }
            if (life <= 0f) life = lifetime;
        }

        void Update()
        {
            if (player == null) return;

            life -= Time.deltaTime;
            if (life <= 0f) { gameObject.SetActive(false); return; }

            float baseRange = 1.8f;
            float range = baseRange * (pc != null ? pc.stats.pickupRangeMult : 1f);

            Vector2 d = (Vector2)player.position - (Vector2)transform.position;
            float sq = d.sqrMagnitude;

            if (!attracting && sq <= range * range) attracting = true;

            if (attracting)
            {
                transform.position = Vector3.MoveTowards(
                    transform.position, player.position, attractSpeed * Time.deltaTime);

                if (sq < 0.16f)
                {
                    LevelSystem.Instance?.AddScrap(value);
                    gameObject.SetActive(false);
                }
            }
        }
    }

    /// <summary>
    /// 고철 → 레벨업. 일반 레벨업과 융합 레벨을 분기해서 알린다.
    /// 융합 레벨은 4·8·12 (설계 초기값. D3 실측으로 조정).
    /// </summary>
    public class LevelSystem : MonoBehaviour
    {
        public static LevelSystem Instance { get; private set; }

        [Header("성장 곡선")]
        public int baseRequirement = 5;
        public float growth = 1.32f;

        [Header("융합")]
        public int[] fusionLevels = { 4, 8, 12 };

        public int Level { get; private set; } = 1;
        public int Scrap { get; private set; }
        public int Required { get; private set; }
        public int TotalScrap { get; private set; }

        public event Action<int> OnLevelUp;
        public event Action<int> OnFusionLevel;
        public event Action OnScrapChanged;

        void Awake()
        {
            Instance = this;
            Required = baseRequirement;
        }

        public void AddScrap(int amount)
        {
            Scrap += amount;
            TotalScrap += amount;
            if (GameManager.Instance != null) GameManager.Instance.Stats.scrapCollected += amount;

            AudioManager.Play(AudioManager.Sfx.Scrap);

            while (Scrap >= Required)
            {
                Scrap -= Required;
                Level++;
                Required = Mathf.RoundToInt(baseRequirement * Mathf.Pow(growth, Level - 1));

                if (IsFusionLevel(Level)) OnFusionLevel?.Invoke(Level);
                else OnLevelUp?.Invoke(Level);
            }

            OnScrapChanged?.Invoke();
        }

        bool IsFusionLevel(int lv)
        {
            for (int i = 0; i < fusionLevels.Length; i++)
                if (fusionLevels[i] == lv) return true;
            return false;
        }

        public float Progress01 => Required <= 0 ? 0f : (float)Scrap / Required;
    }

    /// <summary>효과음 재생. WebGL 제약 때문에 AudioMixer 스냅샷 대신 AudioSource를 직접 다룬다.</summary>
    public class AudioManager : MonoBehaviour
    {
        public enum Sfx
        {
            Shoot, EnemyHit, EnemyDie, Scrap, LevelUp,
            PartEquip, PartEject, PlayerHit, Dash,
            FusionStart, FusionDone, Telegraph, BossWarning, Shutter
        }

        public static AudioManager Instance { get; private set; }

        [Serializable]
        public class Entry
        {
            public Sfx id;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.8f;
            [Tooltip("초당 최대 재생 횟수. 총알 소리가 겹쳐 터지는 것을 막는다.")]
            public float minInterval = 0.04f;
        }

        [Header("효과음")]
        public Entry[] entries;
        public int voiceCount = 12;

        [Header("음악")]
        public AudioSource musicLayerBase;
        public AudioSource musicLayerMid;
        public AudioSource musicLayerBoss;
        public float layerFadeSpeed = 1.5f;

        AudioSource[] voices;
        int next;
        readonly System.Collections.Generic.Dictionary<Sfx, float> lastPlay
            = new System.Collections.Generic.Dictionary<Sfx, float>();

        float midTarget, bossTarget;

        void Awake()
        {
            Instance = this;
            voices = new AudioSource[voiceCount];
            for (int i = 0; i < voiceCount; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(transform);
                voices[i] = go.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
            }
        }

        void Start()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.OnStateChanged += OnState;
        }

        void OnState(GameState s)
        {
            if (s == GameState.Boss) { midTarget = 0f; bossTarget = 0.8f; }
            else if (s == GameState.Playing) { bossTarget = 0f; }
        }

        void Update()
        {
            float t = GameManager.Instance != null ? GameManager.Instance.Elapsed : 0f;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
                midTarget = t > 180f ? 0.7f : 0f;

            float dt = Time.unscaledDeltaTime * layerFadeSpeed;
            if (musicLayerMid != null)
                musicLayerMid.volume = Mathf.MoveTowards(musicLayerMid.volume, midTarget, dt);
            if (musicLayerBoss != null)
                musicLayerBoss.volume = Mathf.MoveTowards(musicLayerBoss.volume, bossTarget, dt);
        }

        public static void Play(Sfx id)
        {
            if (Instance == null) return;
            Instance.PlayInternal(id);
        }

        void PlayInternal(Sfx id)
        {
            Entry e = null;
            for (int i = 0; i < entries.Length; i++)
                if (entries[i].id == id) { e = entries[i]; break; }
            if (e == null || e.clip == null) return;

            float now = Time.unscaledTime;
            if (lastPlay.TryGetValue(id, out float t) && now - t < e.minInterval) return;
            lastPlay[id] = now;

            var v = voices[next];
            next = (next + 1) % voices.Length;
            v.clip = e.clip;
            v.volume = e.volume;
            v.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
            v.Play();
        }

        /// <summary>브라우저 오디오 정책 대응. 첫 사용자 입력 이후에 호출한다.</summary>
        public void StartMusic()
        {
            if (musicLayerBase != null) { musicLayerBase.volume = 0.7f; musicLayerBase.Play(); }
            if (musicLayerMid != null) { musicLayerMid.volume = 0f; musicLayerMid.Play(); }
            if (musicLayerBoss != null) { musicLayerBoss.volume = 0f; musicLayerBoss.Play(); }
        }
    }
}
