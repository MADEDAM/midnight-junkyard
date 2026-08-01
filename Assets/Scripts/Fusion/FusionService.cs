using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace MJ
{
    // ================= 전송 모델 =================
    // JsonUtility로 파싱하므로 필드명이 Worker 응답 JSON과 정확히 일치해야 한다.

    [Serializable]
    public class AtomDto
    {
        public string id;
        public float value;
    }

    [Serializable]
    public class PartSummaryDto
    {
        public string id;
        public string name;
        public string behavior;
        public string role;
        public int weight;
    }

    [Serializable]
    public class LastFusionDto
    {
        public string name;
        public string behavior_base;
        public AtomDto[] atoms;
        public int weight;
    }

    [Serializable]
    public class FusionRequestDto
    {
        public string schemaVersion = "1";
        public PartSummaryDto partA;
        public PartSummaryDto partB;
        public string weightTier;           // light | medium | overload
        public string userInput;
        public LastFusionDto lastFusionSummary;   // 없으면 null
    }

    [Serializable]
    public class FusionResultDto
    {
        public string name;
        public string flavor;
        public string behavior_base;
        public AtomDto[] atoms;
        public string[] visual_tags;
        public string reason;

        // Worker가 산출해 내려주는 값. Unity는 재계산하지 않는다.
        public int finalWeight;
        public int positivePower;
        public int netPower;
        public string[] removedAtoms;
        public bool isFallback;
        public string fallbackReason;
        public int attemptCount;
        public bool cacheHit;
        public int latencyMs;
    }

    // ================= 인터페이스 =================

    public interface IFusionService
    {
        /// <summary>실패해도 예외를 던지지 않는다. 항상 결과(또는 폴백)를 콜백한다.</summary>
        IEnumerator Fuse(FusionRequestDto req, Action<FusionResultDto> onDone);
    }

    // ================= Mock =================

    /// <summary>
    /// Worker가 없어도 융합 UI와 장착 흐름을 완성하기 위한 가짜 구현.
    /// 지연과 폴백을 실제와 비슷하게 흉내낸다.
    /// </summary>
    public class MockFusionService : MonoBehaviour, IFusionService
    {
        [Header("시뮬레이션")]
        public float minDelay = 0.9f;
        public float maxDelay = 2.4f;
        [Range(0f, 1f)] public float fallbackChance = 0.15f;

        static readonly string[] names = {
            "경량 절삭 링", "과적 압착 블록", "불안정 방전체",
            "재생 절단부", "폭주 분사구", "규격 외 접합체", "임시 결속 유닛"
        };

        public IEnumerator Fuse(FusionRequestDto req, Action<FusionResultDto> onDone)
        {
            float delay = UnityEngine.Random.Range(minDelay, maxDelay);
            float t0 = Time.realtimeSinceStartup;

            // 반드시 Realtime. 융합 패널에서 timeScale = 0 이기 때문.
            yield return new WaitForSecondsRealtime(delay);

            bool fallback = UnityEngine.Random.value < fallbackChance;
            var r = fallback ? FusionFallback.Build(req, "mock_forced") : MakeRandom(req);
            r.latencyMs = Mathf.RoundToInt((Time.realtimeSinceStartup - t0) * 1000f);
            onDone?.Invoke(r);
        }

        FusionResultDto MakeRandom(FusionRequestDto req)
        {
            var atoms = new List<AtomDto>
            {
                new AtomDto { id = "damage_mult",       value = Round1(UnityEngine.Random.Range(0.8f, 2.0f)) },
                new AtomDto { id = "attack_speed_mult", value = Round1(UnityEngine.Random.Range(0.7f, 1.8f)) },
                new AtomDto { id = "move_speed_mult",   value = Round05(UnityEngine.Random.Range(0.8f, 1.3f)) }
            };

            string behavior = UnityEngine.Random.value < 0.5f
                ? (req.partA != null ? req.partA.behavior : "orbit")
                : (req.partB != null ? req.partB.behavior : "projectile");

            return new FusionResultDto
            {
                name = names[UnityEngine.Random.Range(0, names.Length)],
                flavor = "규격 외 접합 형상",
                behavior_base = string.IsNullOrEmpty(behavior) ? "orbit" : behavior,
                atoms = atoms.ToArray(),
                visual_tags = new[] { "orbit", "spark" },
                reason = "[MOCK] 실제 LLM 응답이 아님",
                finalWeight = UnityEngine.Random.Range(3, 10),
                positivePower = 130,
                netPower = 118,
                isFallback = false,
                attemptCount = 1
            };
        }

        static float Round1(float v) => Mathf.Round(v * 10f) / 10f;
        static float Round05(float v) => Mathf.Round(v * 20f) / 20f;
    }

    // ================= Worker =================

    /// <summary>
    /// Cloudflare Worker 연동. API 키는 Worker 시크릿에만 있고 클라이언트에는 없다.
    /// 전체 예산 4초를 넘기면 폴백한다.
    /// </summary>
    public class WorkerFusionService : MonoBehaviour, IFusionService
    {
        [Header("엔드포인트")]
        [Tooltip("예: https://mj-fusion.<계정>.workers.dev/fuse")]
        public string endpoint = "";

        [Header("타임아웃")]
        public float totalBudgetSeconds = 4f;

        public IEnumerator Fuse(FusionRequestDto req, Action<FusionResultDto> onDone)
        {
            if (string.IsNullOrEmpty(endpoint))
            {
                onDone?.Invoke(FusionFallback.Build(req, "no_endpoint"));
                yield break;
            }

            float t0 = Time.realtimeSinceStartup;
            string json = JsonUtility.ToJson(req);

            using (var www = new UnityWebRequest(endpoint, "POST"))
            {
                var body = System.Text.Encoding.UTF8.GetBytes(json);
                www.uploadHandler = new UploadHandlerRaw(body);
                www.downloadHandler = new DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                www.timeout = Mathf.CeilToInt(totalBudgetSeconds);

                yield return www.SendWebRequest();

                float latency = Time.realtimeSinceStartup - t0;

#if UNITY_2020_1_OR_NEWER
                bool failed = www.result != UnityWebRequest.Result.Success;
#else
                bool failed = www.isNetworkError || www.isHttpError;
#endif
                if (failed)
                {
                    Debug.LogWarning("[Fusion] 요청 실패: " + www.error);
                    var fb = FusionFallback.Build(req, "network:" + www.responseCode);
                    fb.latencyMs = Mathf.RoundToInt(latency * 1000f);
                    onDone?.Invoke(fb);
                    yield break;
                }

                FusionResultDto result = null;
                try
                {
                    result = JsonUtility.FromJson<FusionResultDto>(www.downloadHandler.text);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Fusion] 파싱 실패: " + e.Message);
                }

                if (result == null || string.IsNullOrEmpty(result.name))
                {
                    var fb = FusionFallback.Build(req, "parse_error");
                    fb.latencyMs = Mathf.RoundToInt(latency * 1000f);
                    onDone?.Invoke(fb);
                    yield break;
                }

                result.latencyMs = Mathf.RoundToInt(latency * 1000f);
                onDone?.Invoke(result);
            }
        }
    }

    // ================= 폴백 =================

    /// <summary>
    /// Worker가 죽어도 게임이 멈추지 않게 하는 클라이언트 측 최후 방어선.
    /// 표시 문구: "관리자 시스템 응답 지연 — 임시 규격 적용"
    /// </summary>
    public static class FusionFallback
    {
        public const string DisplayMessage = "관리자 시스템 응답 지연 — 임시 규격 적용";

        public static FusionResultDto Build(FusionRequestDto req, string reason)
        {
            int wa = req?.partA != null ? req.partA.weight : 3;
            int wb = req?.partB != null ? req.partB.weight : 3;
            int total = wa + wb;
            string behavior = req?.partA != null && !string.IsNullOrEmpty(req.partA.behavior)
                ? req.partA.behavior : "orbit";

            string name; AtomDto[] atoms; int weight;

            if (total <= 5)
            {
                name = "임시 결속 유닛";
                atoms = new[] {
                    A("attack_speed_mult", 1.3f), A("damage_mult", 0.9f), A("move_speed_mult", 1.1f)
                };
                weight = 3;
            }
            else if (total <= 8)
            {
                name = "규격 외 접합체";
                atoms = new[] { A("damage_mult", 1.3f), A("radius_mult", 1.2f) };
                weight = 5;
            }
            else
            {
                name = "과적 압착 블록";
                atoms = new[] {
                    A("damage_mult", 1.5f), A("knockback_mult", 1.8f), A("move_speed_mult", 0.9f)
                };
                weight = 8;
            }

            return new FusionResultDto
            {
                name = name,
                flavor = "표준 외 임시 규격",
                behavior_base = behavior,
                atoms = atoms,
                visual_tags = new[] { "plate" },
                reason = "fallback",
                finalWeight = weight,
                isFallback = true,
                fallbackReason = reason,
                attemptCount = 0
            };
        }

        static AtomDto A(string id, float v) => new AtomDto { id = id, value = v };
    }

    // ================= 검증 =================

    /// <summary>
    /// Worker를 신뢰하되 그대로 적용하지는 않는다.
    /// 재계산이 아니라 "비정상 데이터 거부"만 수행한다.
    /// </summary>
    public static class FusionValidator
    {
        public static bool TryBuild(FusionResultDto dto, out RuntimePart part, out string error)
        {
            part = null; error = null;

            if (dto == null) { error = "null_response"; return false; }
            if (string.IsNullOrEmpty(dto.name)) { error = "name_missing"; return false; }
            if (dto.atoms == null || dto.atoms.Length < 2) { error = "atom_count"; return false; }
            if (!AtomUtil.TryParseBehavior(dto.behavior_base, out var behavior)) { error = "unknown_behavior"; return false; }

            var atoms = new List<AtomModifier>();
            for (int i = 0; i < dto.atoms.Length; i++)
            {
                var a = dto.atoms[i];
                if (a == null) continue;
                if (!AtomUtil.TryParse(a.id, out var id)) continue;                 // 미지원 원자 제거
                if (float.IsNaN(a.value) || float.IsInfinity(a.value)) continue;    // NaN/Inf 거부
                atoms.Add(new AtomModifier(id, a.value));
            }
            if (atoms.Count < 2) { error = "atoms_invalid_after_filter"; return false; }

            part = new RuntimePart
            {
                partId = "fused_" + Mathf.Abs(dto.name.GetHashCode()).ToString("x"),
                displayName = Truncate(dto.name, 14),
                flavor = Truncate(dto.flavor, 32),
                behavior = behavior,
                weight = Mathf.Clamp(dto.finalWeight, 1, 12),
                atoms = atoms,
                isFused = true,
                isFallback = dto.isFallback,
                visualTags = dto.visual_tags,
                glowColor = dto.isFallback ? new Color(1f, 0.7f, 0.3f) : new Color(0.4f, 1f, 0.9f)
            };
            return true;
        }

        static string Truncate(string s, int n)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= n ? s : s.Substring(0, n);
        }
    }
}
