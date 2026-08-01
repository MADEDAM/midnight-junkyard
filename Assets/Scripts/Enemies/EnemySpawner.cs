using System.Collections.Generic;
using UnityEngine;

namespace MJ
{
    /// <summary>
    /// 시간 기반 3종 스폰 + 풀링.
    /// 동시 생존 상한(기본 150)을 반드시 지킨다. WebGL에서 이 값을 넘기면 프레임이 무너진다.
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        [System.Serializable]
        public class Prefabs
        {
            public EnemyKind kind;
            public EnemyBase prefab;
            public int prewarm = 40;
        }

        [Header("데이터")]
        public WaveTable waveTable;
        public List<Prefabs> prefabs = new List<Prefabs>();

        [Header("정예 개체")]
        [Tooltip("이 시각(초) 이후 일정 확률로 강화 개체가 등장")]
        public float eliteStartTime = 300f;
        [Range(0f, 1f)] public float eliteChance = 0.12f;
        public float eliteHpMult = 3.5f;
        public float eliteScale = 1.4f;

        readonly Dictionary<EnemyKind, SimplePool<EnemyBase>> pools = new Dictionary<EnemyKind, SimplePool<EnemyBase>>();
        readonly List<EnemyBase> alive = new List<EnemyBase>();
        readonly Dictionary<EnemyKind, float> accumulators = new Dictionary<EnemyKind, float>();

        Transform player;
        bool spawning = true;

        public int AliveCount => alive.Count;

        void Start()
        {
            var go = GameObject.FindGameObjectWithTag("Player");
            if (go != null) player = go.transform;

            for (int i = 0; i < prefabs.Count; i++)
            {
                var p = prefabs[i];
                if (p.prefab == null) continue;

                var root = new GameObject($"Pool_{p.kind}").transform;
                root.SetParent(transform);
                pools[p.kind] = new SimplePool<EnemyBase>(p.prefab, root, p.prewarm, 200);
                accumulators[p.kind] = 0f;
            }
        }

        void Update()
        {
            if (!spawning || player == null || waveTable == null) return;

            var gm = GameManager.Instance;
            if (gm != null && gm.State != GameState.Playing) return;

            float t = gm != null ? gm.Elapsed : Time.timeSinceLevelLoad;
            float dt = Time.deltaTime;

            for (int i = 0; i < waveTable.entries.Count; i++)
            {
                var e = waveTable.entries[i];
                if (t < e.startTime) continue;
                if (!accumulators.ContainsKey(e.kind)) continue;

                accumulators[e.kind] += e.ratePerSecond.Evaluate(t) * dt;

                while (accumulators[e.kind] >= 1f)
                {
                    accumulators[e.kind] -= 1f;
                    if (alive.Count >= waveTable.maxAlive)
                    {
                        accumulators[e.kind] = 0f;
                        break;
                    }
                    Spawn(e.kind, t);
                }
            }
        }

        void Spawn(EnemyKind kind, float elapsed)
        {
            if (!pools.TryGetValue(kind, out var pool)) return;
            var e = pool.Get();
            if (e == null) return;

            float ang = Random.value * Mathf.PI * 2f;
            Vector2 pos = (Vector2)player.position
                        + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * waveTable.spawnRadius;

            e.transform.position = pos;
            e.transform.localScale = Vector3.one;
            e.owner = this;
            e.gameObject.SetActive(true);

            // 정예 개체
            if (elapsed >= eliteStartTime && Random.value < eliteChance)
                e.SetElite(eliteHpMult, eliteScale);

            alive.Add(e);
        }

        public void Release(EnemyBase e)
        {
            alive.Remove(e);
            e.gameObject.SetActive(false);
        }

        public void StopSpawning() => spawning = false;
        public void ResumeSpawning() => spawning = true;

        /// <summary>보스전 진입 시 화면 정리.</summary>
        public void ClearAll()
        {
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                if (alive[i] != null) alive[i].gameObject.SetActive(false);
            }
            alive.Clear();
        }
    }

    /// <summary>고철 드롭 전용 스포너. 정적 접근으로 EnemyBase에서 바로 호출한다.</summary>
    public class ScrapSpawner : MonoBehaviour
    {
        public static ScrapSpawner Instance { get; private set; }

        public ScrapPickup scrapPrefab;
        public int poolSize = 220;

        SimplePool<ScrapPickup> pool;

        void Awake()
        {
            Instance = this;
            var root = new GameObject("ScrapPool").transform;
            pool = new SimplePool<ScrapPickup>(scrapPrefab, root, poolSize, poolSize + 100);
        }

        public static void Spawn(Vector3 pos, int value)
        {
            if (Instance == null) return;
            var s = Instance.pool.Get();
            if (s == null) return;

            s.transform.position = pos + (Vector3)(Random.insideUnitCircle * 0.25f);
            s.gameObject.SetActive(true);
            s.Init(value);
        }
    }
}
