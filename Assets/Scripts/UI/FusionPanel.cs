using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJ
{
    /// <summary>
    /// 융합 UI. 이 게임에서 AI가 눈에 보이는 유일한 화면이므로 영상의 핵심 구간이다.
    ///
    /// 흐름: 부품 2개 선택 → 지시문 입력(≤40자) → 대기 연출 → 결과 카드 → 장착/폐기
    /// 폐기해도 융합 기회는 소모되고 고철 20%를 회수한다.
    ///
    /// 모든 대기는 WaitForSecondsRealtime. 이 패널이 열려 있는 동안 timeScale = 0 이다.
    /// </summary>
    public class FusionPanel : MonoBehaviour
    {
        public enum Step { Select, Input, Waiting, Result }

        [Serializable]
        public class PartSlot
        {
            public Button button;
            public Image icon;
            public Text nameText;
            public Text weightText;
            public GameObject selectedMark;
        }

        [Header("단계 루트")]
        public GameObject selectRoot;
        public GameObject inputRoot;
        public GameObject waitingRoot;
        public GameObject resultRoot;

        [Header("선택 단계")]
        public Transform slotRoot;
        public PartSlot slotPrefab;
        public Button confirmSelectionButton;
        public Text selectHintText;

        [Header("입력 단계")]
        public InputField instructionField;
        public Text charCountText;
        public Button submitButton;
        public Button skipInputButton;
        public Text[] exampleHints;

        [Header("대기 단계")]
        public Text waitingText;
        public Image scanlineImage;
        [Tooltip("응답이 빨라도 최소 이 시간만큼은 연출을 보여준다. 체감 일관성을 위해.")]
        public float minWaitingSeconds = 1.2f;

        [Header("결과 단계")]
        public Text resultNameText;
        public Text resultFlavorText;
        public Text resultBehaviorText;
        public Text resultEffectText;
        public Text resultWeightText;
        public Text fallbackNoticeText;
        public Image resultIcon;
        public Button equipButton;
        public Button discardButton;

        [Header("참조")]
        public PartManager partManager;
        public LevelSystem levelSystem;
        public WeightSystem weightSystem;
        public MonoBehaviour fusionServiceBehaviour;   // MockFusionService 또는 WorkerFusionService

        IFusionService Service => fusionServiceBehaviour as IFusionService;

        readonly List<PartSlot> slots = new List<PartSlot>();
        readonly List<RuntimePart> candidates = new List<RuntimePart>();
        readonly List<RuntimePart> selected = new List<RuntimePart>();

        static LastFusionDto lastFusion;    // 상대적 지시("아까 건 너무 무거웠어") 해석용

        Action onClosed;
        FusionResultDto pendingDto;
        RuntimePart pendingPart;
        FusionLogger.Record logRecord;

        // ---------- 진입 ----------

        public void Show(List<RuntimePart> baseParts, Action closedCallback)
        {
            onClosed = closedCallback;
            gameObject.SetActive(true);

            candidates.Clear();
            candidates.AddRange(baseParts);
            selected.Clear();
            pendingDto = null;
            pendingPart = null;

            BuildSlots();
            SetStep(Step.Select);
        }

        void SetStep(Step s)
        {
            if (selectRoot != null) selectRoot.SetActive(s == Step.Select);
            if (inputRoot != null) inputRoot.SetActive(s == Step.Input);
            if (waitingRoot != null) waitingRoot.SetActive(s == Step.Waiting);
            if (resultRoot != null) resultRoot.SetActive(s == Step.Result);
        }

        // ---------- 1단계: 부품 선택 ----------

        void BuildSlots()
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i] != null) Destroy(slots[i].gameObject);
            slots.Clear();

            if (slotRoot == null || slotPrefab == null) return;

            for (int i = 0; i < candidates.Count; i++)
            {
                var s = Instantiate(slotPrefab, slotRoot);
                var p = candidates[i];

                if (s.icon != null && p.source != null) s.icon.sprite = p.source.icon;
                if (s.nameText != null) s.nameText.text = p.displayName;
                if (s.weightText != null) s.weightText.text = "무게 " + p.weight;
                if (s.selectedMark != null) s.selectedMark.SetActive(false);

                int idx = i;
                if (s.button != null)
                {
                    s.button.onClick.RemoveAllListeners();
                    s.button.onClick.AddListener(() => ToggleSelect(idx));
                }
                slots.Add(s);
            }

            UpdateSelectionUI();
        }

        void ToggleSelect(int index)
        {
            if (index < 0 || index >= candidates.Count) return;
            var p = candidates[index];

            if (selected.Contains(p)) selected.Remove(p);
            else if (selected.Count < 2) selected.Add(p);

            UpdateSelectionUI();
        }

        void UpdateSelectionUI()
        {
            for (int i = 0; i < slots.Count && i < candidates.Count; i++)
                if (slots[i].selectedMark != null)
                    slots[i].selectedMark.SetActive(selected.Contains(candidates[i]));

            if (confirmSelectionButton != null)
                confirmSelectionButton.interactable = selected.Count == 2;

            if (selectHintText != null)
                selectHintText.text = selected.Count == 2
                    ? "융합할 부품 2개 선택 완료"
                    : $"융합할 기본 부품을 2개 선택하세요 ({selected.Count}/2)";
        }

        public void OnClickConfirmSelection()
        {
            if (selected.Count != 2) return;
            SetStep(Step.Input);
            if (instructionField != null)
            {
                instructionField.text = "";
                instructionField.characterLimit = 40;
                instructionField.Select();
                instructionField.ActivateInputField();
            }
            UpdateCharCount();
        }

        // ---------- 2단계: 지시문 입력 ----------

        public void OnInstructionChanged() => UpdateCharCount();

        void UpdateCharCount()
        {
            if (charCountText == null || instructionField == null) return;
            charCountText.text = $"{instructionField.text.Length} / 40";
        }

        public void OnClickSubmit() => StartCoroutine(RunFusion(instructionField != null ? instructionField.text : ""));

        public void OnClickSkipInput() => StartCoroutine(RunFusion(""));

        // ---------- 3단계: 호출 ----------

        IEnumerator RunFusion(string userInput)
        {
            SetStep(Step.Waiting);
            AudioManager.Play(AudioManager.Sfx.FusionStart);

            var a = selected[0];
            var b = selected[1];

            // 부품 id 오름차순 정렬 — 프롬프트 구성과 캐시 키가 같은 기준을 써야 한다
            if (string.CompareOrdinal(a.partId, b.partId) > 0) { var t = a; a = b; b = t; }

            var req = new FusionRequestDto
            {
                schemaVersion = "1",
                partA = Summarize(a),
                partB = Summarize(b),
                weightTier = weightSystem != null ? weightSystem.TierKey : "light",
                userInput = userInput,
                lastFusionSummary = lastFusion
            };

            logRecord = FusionLogger.Instance != null ? FusionLogger.Instance.Begin(userInput) : null;

            float t0 = Time.realtimeSinceStartup;
            FusionResultDto dto = null;
            bool done = false;

            if (Service != null)
                yield return StartCoroutine(Service.Fuse(req, r => { dto = r; done = true; }));
            else
            {
                dto = FusionFallback.Build(req, "no_service");
                done = true;
            }

            // 체감 일관성을 위해 최소 대기 시간을 보장한다
            float elapsed = Time.realtimeSinceStartup - t0;
            if (elapsed < minWaitingSeconds)
                yield return new WaitForSecondsRealtime(minWaitingSeconds - elapsed);

            if (!done || dto == null) dto = FusionFallback.Build(req, "no_result");

            string validation = "ok";
            if (!FusionValidator.TryBuild(dto, out pendingPart, out string err))
            {
                validation = err;
                dto = FusionFallback.Build(req, "validation:" + err);
                FusionValidator.TryBuild(dto, out pendingPart, out _);
            }
            pendingDto = dto;

            FusionLogger.Instance?.Complete(logRecord, dto, validation);
            ShowResult();
        }

        PartSummaryDto Summarize(RuntimePart p) => new PartSummaryDto
        {
            id = p.partId,
            name = p.displayName,
            behavior = p.behavior.ToString(),
            role = p.flavor,
            weight = p.weight
        };

        // ---------- 4단계: 결과 ----------

        void ShowResult()
        {
            SetStep(Step.Result);
            AudioManager.Play(AudioManager.Sfx.FusionDone);

            if (pendingPart == null) { OnClickDiscard(); return; }

            if (resultNameText != null) resultNameText.text = pendingPart.displayName;
            if (resultFlavorText != null) resultFlavorText.text = pendingPart.flavor;
            if (resultBehaviorText != null) resultBehaviorText.text = BehaviorLabel(pendingPart.behavior);
            if (resultEffectText != null) resultEffectText.text = pendingPart.EffectSummary(3);
            if (resultWeightText != null) resultWeightText.text = "무게 " + pendingPart.weight;
            if (resultIcon != null) resultIcon.color = pendingPart.glowColor;

            if (fallbackNoticeText != null)
            {
                bool fb = pendingDto != null && pendingDto.isFallback;
                fallbackNoticeText.gameObject.SetActive(fb);
                if (fb) fallbackNoticeText.text = FusionFallback.DisplayMessage;
            }
        }

        public void OnClickEquip()
        {
            if (pendingPart == null) { Close(); return; }

            partManager?.ApplyFusion(selected[0], selected[1], pendingPart);
            RememberLastFusion(pendingPart);
            FusionLogger.Instance?.MarkDecision(logRecord, true);
            AudioManager.Play(AudioManager.Sfx.PartEquip);
            Close();
        }

        public void OnClickDiscard()
        {
            // 폐기해도 융합 기회는 소모된다. 원본 2개는 유지되고 고철 20% 회수.
            if (levelSystem != null)
                levelSystem.AddScrap(Mathf.Max(1, Mathf.RoundToInt(levelSystem.Required * 0.2f)));

            if (GameManager.Instance != null) GameManager.Instance.Stats.fusionDiscarded++;
            FusionLogger.Instance?.MarkDecision(logRecord, false);
            Close();
        }

        void RememberLastFusion(RuntimePart p)
        {
            var atoms = new List<AtomDto>();
            foreach (var a in p.atoms)
                atoms.Add(new AtomDto { id = a.id.ToString(), value = a.value });

            lastFusion = new LastFusionDto
            {
                name = p.displayName,
                behavior_base = p.behavior.ToString(),
                atoms = atoms.ToArray(),
                weight = p.weight
            };
        }

        void Close()
        {
            selected.Clear();
            pendingDto = null;
            pendingPart = null;
            onClosed?.Invoke();
        }

        void Update()
        {
            // 대기 연출: 스캔라인이 계속 흘러야 멈춘 것처럼 보이지 않는다
            if (waitingRoot != null && waitingRoot.activeSelf)
            {
                if (scanlineImage != null)
                {
                    var c = scanlineImage.color;
                    c.a = 0.35f + Mathf.PingPong(Time.unscaledTime * 0.8f, 0.45f);
                    scanlineImage.color = c;
                }
                if (waitingText != null)
                {
                    int dots = Mathf.FloorToInt(Time.unscaledTime * 2f) % 4;
                    waitingText.text = "관리자 시스템이 형상을 계산 중" + new string('.', dots);
                }
            }
        }

        /// <summary>씬 재시작 시 이전 판의 융합 기록이 남지 않도록 초기화.</summary>
        public static void ResetStatic() => lastFusion = null;

        static string BehaviorLabel(BehaviorBase b)
        {
            switch (b)
            {
                case BehaviorBase.projectile: return "발사";
                case BehaviorBase.orbit: return "회전";
                case BehaviorBase.flamethrower: return "화염";
                case BehaviorBase.chain_lightning: return "연쇄 방전";
                case BehaviorBase.frontal_slam: return "전방 강타";
                case BehaviorBase.passive_armor: return "장갑";
                case BehaviorBase.shield: return "방벽";
                case BehaviorBase.dash_trigger: return "대시 연동";
                default: return "-";
            }
        }
    }
}
