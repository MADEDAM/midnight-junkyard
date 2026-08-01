using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MJ
{
    /// <summary>
    /// AI 호출 로그. D1부터 수집해야 D4에 측정치를 뽑을 수 있다.
    /// D4에 기능을 붙이면 그 이전 데이터가 존재하지 않는다.
    ///
    /// 개인정보: 플레이어 지시문 원문은 내부 테스트 빌드에서만 저장한다.
    /// 제출 빌드에서는 storeRawInput = false 로 두고 해시만 남긴다.
    /// </summary>
    public class FusionLogger : MonoBehaviour
    {
        public static FusionLogger Instance { get; private set; }

        [Header("정책")]
        [Tooltip("제출 빌드에서는 반드시 false. 공격적·개인정보성 입력이 들어올 수 있다.")]
        public bool storeRawInput = true;
        public bool printToConsole = true;

        [Serializable]
        public class Record
        {
            public string timestamp;
            public string requestId;
            public int attemptCount;
            public int latencyMs;
            public bool cacheHit;
            public string validationResult;     // ok | error code
            public string removedAtoms;         // 쉼표 구분
            public string fallbackReason;
            public int positivePower;
            public int netPower;
            public int finalWeight;
            public int atomCount;
            public string acceptedOrDiscarded;  // accepted | discarded | pending
            public string inputHash;
            public string inputRaw;             // storeRawInput = true 일 때만
        }

        readonly List<Record> records = new List<Record>();
        public IReadOnlyList<Record> Records => records;

        void Awake() { Instance = this; }

        public Record Begin(string userInput)
        {
            var r = new Record
            {
                timestamp = DateTime.UtcNow.ToString("o"),
                requestId = Guid.NewGuid().ToString("N").Substring(0, 12),
                acceptedOrDiscarded = "pending",
                inputHash = Hash(userInput),
                inputRaw = storeRawInput ? userInput : null
            };
            records.Add(r);
            return r;
        }

        public void Complete(Record r, FusionResultDto dto, string validation)
        {
            if (r == null) return;
            r.attemptCount = dto != null ? dto.attemptCount : 0;
            r.latencyMs = dto != null ? dto.latencyMs : 0;
            r.cacheHit = dto != null && dto.cacheHit;
            r.validationResult = validation;
            r.fallbackReason = dto != null ? dto.fallbackReason : "unknown";
            r.positivePower = dto != null ? dto.positivePower : 0;
            r.netPower = dto != null ? dto.netPower : 0;
            r.finalWeight = dto != null ? dto.finalWeight : 0;
            r.atomCount = dto != null && dto.atoms != null ? dto.atoms.Length : 0;
            r.removedAtoms = dto != null && dto.removedAtoms != null
                ? string.Join(",", dto.removedAtoms) : "";

            if (printToConsole)
                Debug.Log($"[FusionLog] {r.requestId} {r.latencyMs}ms attempt={r.attemptCount} " +
                          $"cache={r.cacheHit} valid={r.validationResult} weight={r.finalWeight}");
        }

        public void MarkDecision(Record r, bool accepted)
        {
            if (r == null) return;
            r.acceptedOrDiscarded = accepted ? "accepted" : "discarded";
        }

        /// <summary>D4 측정용. 콘솔에 붙여넣을 수 있는 CSV를 만든다.</summary>
        [ContextMenu("Export CSV to Console")]
        public void ExportCsv()
        {
            var sb = new StringBuilder();
            sb.AppendLine("timestamp,requestId,attemptCount,latencyMs,cacheHit,validationResult," +
                          "removedAtoms,fallbackReason,positivePower,netPower,finalWeight,atomCount,decision,inputHash");
            foreach (var r in records)
            {
                sb.AppendLine($"{r.timestamp},{r.requestId},{r.attemptCount},{r.latencyMs},{r.cacheHit}," +
                              $"{r.validationResult},\"{r.removedAtoms}\",{r.fallbackReason}," +
                              $"{r.positivePower},{r.netPower},{r.finalWeight},{r.atomCount}," +
                              $"{r.acceptedOrDiscarded},{r.inputHash}");
            }
            Debug.Log(sb.ToString());
        }

        /// <summary>기술 문서 7장에 그대로 옮길 요약.</summary>
        [ContextMenu("Print Summary")]
        public void PrintSummary()
        {
            if (records.Count == 0) { Debug.Log("[FusionLog] 기록 없음"); return; }

            int n = records.Count, cache = 0, fallback = 0, retried = 0;
            float sumLatency = 0f, maxLatency = 0f, sumAtoms = 0f;

            foreach (var r in records)
            {
                if (r.cacheHit) cache++;
                if (!string.IsNullOrEmpty(r.fallbackReason)) fallback++;
                if (r.attemptCount > 1) retried++;
                sumLatency += r.latencyMs;
                maxLatency = Mathf.Max(maxLatency, r.latencyMs);
                sumAtoms += r.atomCount;
            }

            Debug.Log($"[FusionLog 요약]\n" +
                      $"총 호출 {n}\n" +
                      $"평균 응답 {sumLatency / n:F0}ms / 최대 {maxLatency:F0}ms\n" +
                      $"재시도 발생 {retried} ({100f * retried / n:F1}%)\n" +
                      $"폴백 {fallback} ({100f * fallback / n:F1}%)\n" +
                      $"캐시 히트 {cache} ({100f * cache / n:F1}%)\n" +
                      $"평균 원자 수 {sumAtoms / n:F2}");
        }

        static string Hash(string s)
        {
            if (string.IsNullOrEmpty(s)) return "empty";
            unchecked
            {
                int h = 23;
                foreach (char c in s) h = h * 31 + c;
                return Mathf.Abs(h).ToString("x");
            }
        }
    }
}
