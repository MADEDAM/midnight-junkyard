using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MJ
{
    /// <summary>
    /// 아주 단순한 컴포넌트 풀. WebGL에서 Instantiate/Destroy 반복은 GC 스파이크를 만든다.
    /// 활성 여부만으로 대여를 판정하므로 Release 호출을 잊어도 큰 사고가 나지 않는다.
    /// </summary>
    public class SimplePool<T> where T : Component
    {
        readonly List<T> items = new List<T>();
        readonly T prefab;
        readonly Transform parent;
        readonly int hardCap;

        public SimplePool(T prefab, Transform parent, int prewarm, int hardCap = 512)
        {
            this.prefab = prefab;
            this.parent = parent;
            this.hardCap = hardCap;
            for (int i = 0; i < prewarm; i++) Create();
        }

        T Create()
        {
            var t = Object.Instantiate(prefab, parent);
            t.gameObject.SetActive(false);
            items.Add(t);
            return t;
        }

        /// <summary>여유가 없으면 null. 호출부는 null을 정상 상황으로 처리해야 한다.</summary>
        public T Get()
        {
            for (int i = 0; i < items.Count; i++)
                if (!items[i].gameObject.activeSelf) return items[i];

            if (items.Count >= hardCap) return null;
            return Create();
        }

        public int ActiveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < items.Count; i++) if (items[i].gameObject.activeSelf) n++;
                return n;
            }
        }

        public void DeactivateAll()
        {
            for (int i = 0; i < items.Count; i++) items[i].gameObject.SetActive(false);
        }
    }

    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public float smooth = 8f;
        public Vector2 offset = Vector2.zero;
        [Tooltip("조준 방향으로 살짝 앞서 보여준다")]
        public float lookAhead = 1.2f;

        PlayerController pc;

        void Start()
        {
            if (target == null)
            {
                var go = GameObject.FindGameObjectWithTag("Player");
                if (go != null) target = go.transform;
            }
            if (target != null) pc = target.GetComponent<PlayerController>();
        }

        void LateUpdate()
        {
            if (target == null) return;
            Vector2 ahead = pc != null ? pc.AimDirection * lookAhead : Vector2.zero;
            Vector3 want = (Vector2)target.position + offset + ahead;
            want.z = transform.position.z;
            transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-smooth * Time.deltaTime));
        }
    }

    /// <summary>화면 흔들림. 강/약 2단계만 쓴다.</summary>
    public class ScreenShake : MonoBehaviour
    {
        public static ScreenShake Instance { get; private set; }

        float amount, decay;
        Vector3 basePos;

        void Awake() { Instance = this; }

        public static void Light() => Instance?.Play(0.08f, 12f);
        public static void Heavy() => Instance?.Play(0.28f, 9f);

        public void Play(float amt, float dec)
        {
            amount = Mathf.Max(amount, amt);
            decay = dec;
        }

        void LateUpdate()
        {
            if (amount <= 0.0001f) return;
            var c = transform;
            c.position += (Vector3)(Random.insideUnitCircle * amount);
            amount = Mathf.Lerp(amount, 0f, decay * Time.unscaledDeltaTime);
            if (amount < 0.0005f) amount = 0f;
        }
    }

    /// <summary>강한 타격 시 0.03~0.08초 정지. timeScale을 건드리므로 UI는 unscaled를 써야 한다.</summary>
    public class HitStop : MonoBehaviour
    {
        public static HitStop Instance { get; private set; }
        bool running;

        void Awake() { Instance = this; }

        public static void Play(float seconds)
        {
            if (Instance == null) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing
                && GameManager.Instance.State != GameState.Boss) return;
            Instance.Run(seconds);
        }

        void Run(float seconds)
        {
            if (running) return;
            StartCoroutine(Co(seconds));
        }

        IEnumerator Co(float seconds)
        {
            running = true;
            float prev = Time.timeScale;
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(seconds);
            // 그 사이 일시정지/패널이 열렸다면 복구하지 않는다
            if (Time.timeScale == 0f) Time.timeScale = prev;
            running = false;
        }
    }

    public static class Fx
    {
        /// <summary>스프라이트를 잠깐 흰색으로 번쩍이게 한다.</summary>
        public static IEnumerator Flash(SpriteRenderer sr, Color flash, float dur)
        {
            if (sr == null) yield break;
            Color original = sr.color;
            sr.color = flash;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                yield return null;
            }
            sr.color = original;
        }
    }
}
