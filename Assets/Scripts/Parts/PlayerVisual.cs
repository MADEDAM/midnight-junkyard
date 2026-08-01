using System.Collections.Generic;
using UnityEngine;

namespace MJ
{
    /// <summary>
    /// 무게 단계별 몸통 스프라이트 교체 + 부품 소켓 부착.
    ///
    /// 중요: 4단계 스프라이트는 같은 캔버스 크기·같은 발바닥 기준선으로 제작해야 한다.
    /// 크기가 다르면 아래 소켓 좌표가 전부 어긋난다.
    /// 그래도 미세 조정이 필요하므로 단계별 소켓 오프셋을 따로 둔다.
    /// </summary>
    public class PlayerVisual : MonoBehaviour
    {
        [System.Serializable]
        public class TierVisual
        {
            public Sprite bodySprite;
            [Tooltip("이 단계에서의 소켓 위치 보정(로컬 좌표)")]
            public Vector2 rightArmOffset = new Vector2(0.35f, 0.0f);
            public Vector2 leftArmOffset = new Vector2(-0.35f, 0.0f);
            public Vector2 backOffset = new Vector2(0f, 0.25f);
            public Vector2 headOffset = new Vector2(0f, 0.5f);
            [Tooltip("과적일수록 실루엣이 커진다")]
            public float scale = 1f;
        }

        [Header("몸통")]
        public SpriteRenderer bodyRenderer;
        [Tooltip("0=기본/경량, 1=중량, 2=과적. 경량 개조 시안은 index 0의 대체 스프라이트로 써도 된다.")]
        public TierVisual[] tiers = new TierVisual[3];

        [Header("소켓")]
        public Transform socketRightArm;
        public Transform socketLeftArm;
        public Transform socketBack;
        public Transform socketHead;

        [Header("궤도 부품")]
        public Transform orbitRoot;
        public OrbitPart orbitPartPrefab;

        [Header("과적 연출")]
        public ParticleSystem overloadDust;
        public ParticleSystem thrusterFlame;

        readonly Dictionary<RuntimePart, GameObject> attached = new Dictionary<RuntimePart, GameObject>();
        WeightTier currentTier = (WeightTier)(-1);

        void Awake()
        {
            RefreshTier(WeightTier.Light);
        }

        public void RefreshTier(WeightTier tier)
        {
            if (tier == currentTier) return;
            currentTier = tier;

            int i = Mathf.Clamp((int)tier, 0, tiers.Length - 1);
            var tv = tiers[i];
            if (tv == null) return;

            if (bodyRenderer != null && tv.bodySprite != null)
                bodyRenderer.sprite = tv.bodySprite;

            transform.localScale = Vector3.one * tv.scale;

            if (socketRightArm != null) socketRightArm.localPosition = tv.rightArmOffset;
            if (socketLeftArm != null) socketLeftArm.localPosition = tv.leftArmOffset;
            if (socketBack != null) socketBack.localPosition = tv.backOffset;
            if (socketHead != null) socketHead.localPosition = tv.headOffset;

            bool overloaded = tier == WeightTier.Overload;
            if (overloadDust != null)
            {
                var em = overloadDust.emission;
                em.enabled = overloaded;
            }
            if (thrusterFlame != null)
            {
                var em = thrusterFlame.emission;
                em.enabled = tier != WeightTier.Light;
            }
        }

        public void AttachPart(RuntimePart part)
        {
            // 궤도형은 소켓이 아니라 회전 오브젝트로 붙인다
            if (part.behavior == BehaviorBase.orbit && orbitPartPrefab != null && orbitRoot != null)
            {
                var orb = Instantiate(orbitPartPrefab, orbitRoot);
                orb.Setup(part, orbitRoot.childCount - 1);
                attached[part] = orb.gameObject;
                return;
            }

            var socket = ResolveSocket(part);
            if (socket == null) return;

            GameObject prefab = part.source != null ? part.source.attachmentPrefab : null;
            if (prefab == null) return;   // 융합 부품은 전용 프리팹이 없을 수 있다

            var go = Instantiate(prefab, socket);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            var sr = go.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.color = part.glowColor;

            attached[part] = go;
        }

        public void DetachPart(RuntimePart part)
        {
            if (attached.TryGetValue(part, out var go))
            {
                if (go != null) Destroy(go);
                attached.Remove(part);
            }
            ReindexOrbits();
        }

        void ReindexOrbits()
        {
            if (orbitRoot == null) return;
            int n = orbitRoot.childCount;
            for (int i = 0; i < n; i++)
            {
                var op = orbitRoot.GetChild(i).GetComponent<OrbitPart>();
                if (op != null) op.SetIndex(i, n);
            }
        }

        Transform ResolveSocket(RuntimePart part)
        {
            SocketId id = part.source != null ? part.source.socket : SocketId.RightArm;
            switch (id)
            {
                case SocketId.RightArm: return socketRightArm;
                case SocketId.LeftArm: return socketLeftArm;
                case SocketId.Back: return socketBack;
                case SocketId.Head: return socketHead;
                default: return null;
            }
        }
    }

    /// <summary>플레이어 주위를 도는 톱날류. 접촉한 적에게 지속 피해.</summary>
    public class OrbitPart : MonoBehaviour
    {
        public float radius = 1.25f;
        public float degreesPerSecond = 200f;
        public float damage = 8f;
        public float tickInterval = 0.35f;
        public SpriteRenderer sprite;

        RuntimePart data;
        int index, total = 1;
        float angle;
        readonly Dictionary<EnemyBase, float> lastHit = new Dictionary<EnemyBase, float>();
        PlayerController player;

        public void Setup(RuntimePart part, int idx)
        {
            data = part;
            index = idx;
            if (sprite != null) sprite.color = part.glowColor;

            // 부품의 damage_mult / radius_mult를 반영
            foreach (var a in part.atoms)
            {
                if (a.id == AtomId.damage_mult) damage *= a.value;
                else if (a.id == AtomId.radius_mult) radius *= a.value;
                else if (a.id == AtomId.attack_speed_mult) degreesPerSecond *= a.value;
            }

            player = GetComponentInParent<PlayerController>();
        }

        public void SetIndex(int idx, int totalCount) { index = idx; total = Mathf.Max(1, totalCount); }

        void Update()
        {
            angle += degreesPerSecond * Time.deltaTime;
            float offset = 360f / total * index;
            float rad = (angle + offset) * Mathf.Deg2Rad;

            float r = radius * (player != null ? player.stats.radiusMult : 1f);
            transform.localPosition = new Vector3(Mathf.Cos(rad) * r, Mathf.Sin(rad) * r, 0f);
            transform.Rotate(0, 0, degreesPerSecond * Time.deltaTime * 1.5f);
        }

        void OnTriggerStay2D(Collider2D other)
        {
            if (!other.CompareTag("Enemy")) return;
            var e = other.GetComponent<EnemyBase>();
            if (e == null) return;

            float now = Time.time;
            if (lastHit.TryGetValue(e, out float t) && now - t < tickInterval) return;
            lastHit[e] = now;

            float dmg = damage * (player != null ? player.stats.damageMult : 1f);
            Vector2 dir = ((Vector2)other.transform.position - (Vector2)transform.position).normalized;
            e.TakeDamage(dmg, dir * 3f);
        }
    }
}
