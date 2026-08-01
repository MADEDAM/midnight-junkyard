using System.Collections.Generic;
using UnityEngine;

namespace MJ
{
    /// <summary>기본 부품 8종. 융합 결과는 이 SO가 아니라 RuntimePart로 만든다.</summary>
    [CreateAssetMenu(menuName = "MJ/Part Definition", fileName = "Part_")]
    public class PartDefinition : ScriptableObject
    {
        [Header("식별")]
        [Tooltip("캐시 키 정렬에 쓰이므로 소문자 영문. 예: saw, nailgun, coil")]
        public string partId = "saw";
        public string displayName = "회전 톱날";
        [TextArea] public string roleText = "근접 방어 및 지속 피해";

        [Header("행동")]
        public BehaviorBase behavior = BehaviorBase.orbit;

        [Header("무게")]
        [Range(1, 6)] public int weight = 3;

        [Header("효과")]
        public List<AtomModifier> atoms = new List<AtomModifier>();

        [Header("표현")]
        public Sprite icon;
        [Tooltip("기체에 붙는 실루엣. 아이콘과 별개로 단순하게 만든다.")]
        public GameObject attachmentPrefab;
        public SocketId socket = SocketId.RightArm;
        public Color glowColor = new Color(0.2f, 0.9f, 1f);
    }

    public enum SocketId { RightArm, LeftArm, Back, Head, None }

    [CreateAssetMenu(menuName = "MJ/Part Database", fileName = "PartDatabase")]
    public class PartDatabase : ScriptableObject
    {
        public List<PartDefinition> allParts = new List<PartDefinition>();

        /// <summary>레벨업 시 제시할 후보 3개를 뽑는다. 중복 없이.</summary>
        public List<PartDefinition> Draw(int count)
        {
            var pool = new List<PartDefinition>(allParts);
            var result = new List<PartDefinition>();
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int idx = Random.Range(0, pool.Count);
                result.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            return result;
        }
    }

    [CreateAssetMenu(menuName = "MJ/Enemy Definition", fileName = "Enemy_")]
    public class EnemyDefinition : ScriptableObject
    {
        public EnemyKind kind = EnemyKind.Rat;
        public string displayName = "고철 쥐";

        [Header("능력치")]
        public float maxHp = 20f;
        public float moveSpeed = 2.4f;
        public float contactDamage = 8f;
        public float contactInterval = 0.6f;

        [Header("드롭")]
        public int scrapValue = 1;
        [Range(0f, 1f)] public float dropChance = 1f;

        [Header("시간에 따른 강화")]
        [Tooltip("경과 시간(초) → 체력 배율")]
        public AnimationCurve hpScale = AnimationCurve.Linear(0, 1, 420, 3.2f);
    }

    [CreateAssetMenu(menuName = "MJ/Wave Table", fileName = "WaveTable")]
    public class WaveTable : ScriptableObject
    {
        [System.Serializable]
        public class Entry
        {
            public EnemyKind kind;
            [Tooltip("이 적이 등장하기 시작하는 시각(초)")]
            public float startTime = 0f;
            [Tooltip("경과 시간(초) → 초당 스폰 수")]
            public AnimationCurve ratePerSecond = AnimationCurve.Linear(0, 1, 420, 6);
        }

        public List<Entry> entries = new List<Entry>();

        [Header("전역")]
        public int maxAlive = 150;
        public float spawnRadius = 13f;
    }

    [CreateAssetMenu(menuName = "MJ/Player Base Stats", fileName = "PlayerBaseStats")]
    public class PlayerBaseStats : ScriptableObject
    {
        public float maxHp = 100f;
        public float moveSpeed = 5.5f;
        public float attackDamage = 10f;
        public float attackInterval = 0.45f;
        public float projectileSpeed = 11f;
        public float dashDistance = 3.2f;
        public float dashDuration = 0.14f;
        public float dashCooldown = 1.6f;
        public float pickupRange = 1.8f;
    }
}
