# 심야폐기장 (Midnight Junkyard)

> 폐기 예정인 로봇이 적의 부품을 몸에 붙여 강해지는 동시에 점점 무거워지는, 7분짜리 탈출 액션 게임.

**NHN GAME × AI HACKATHON 2026 예선 출품작**

🎮 **[플레이하기](https://<계정>.github.io/<저장소>/)** ← 배포 후 링크를 여기에 넣으세요

---

## 조작

| 키 | 동작 |
|---|---|
| `WASD` | 이동 |
| `마우스` | 조준 (공격은 자동) |
| `Space` | 대시 (중 무적) |
| `우클릭` | 긴급 부품 배출 — 가장 무거운 부품을 폭발시켜 무게를 줄인다 |
| `Esc` | 일시정지 |

## 목표

7분간 생존하며 적의 부품을 회수해 기체를 조립하고, 등장하는 폐기장 관리자를 파괴해 탈출합니다.
부품을 붙일수록 강해지지만 무거워집니다. **경량 / 중량 / 과적** 세 단계에서 각각 다른 플레이가 나옵니다.

## AI 핵심 시스템 — 부품 융합

레벨 4·8·12에 **융합**이 발생합니다. 장착한 기본 부품 2개를 고르고 **자연어로 한 줄 지시**하면, LLM이 새 부품 사양을 생성합니다.

```
회전 톱날 + 불량 추진기
지시: "무게를 최대한 줄이고 대신 사거리를 포기해"
  ↓
경량 절삭 링 — 반경 -30% / 공속 +60% / 이동속도 +10%, 무게 4
```

**설계 원칙**

> LLM은 창의적인 조합을 제안하고, 게임 엔진은 그 결과가 안전한지 결정한다.

| LLM 담당 | 코드 담당 |
|---|---|
| 자연어 의도 해석, 부품 성격 결합, 효과 원자 선택, 행동 계승 선택, 이름 생성 | 수치 검증·클램프, **비용·무게 산출**, 원자–행동 호환성 검사, 전역 스택 상한, 폴백 |

무게는 LLM이 정하지 않습니다. 강한 효과를 만들수록 **파워 예산제**에 의해 무거워집니다.

---

## 구조

```
Assets/Scripts/
├── Core/         GameEnums · GameManager · Utils(풀·카메라·흔들림·타격정지)
├── Data/         PartDefinition · PartDatabase · EnemyDefinition · WaveTable · PlayerBaseStats
├── Player/       PlayerController · PlayerHealth · WeaponController · Projectile
├── Parts/        StatBlock · AtomApplier · WeightSystem · PartManager · PlayerVisual · OrbitPart
├── Enemies/      EnemyBase · EnemyChaser/Rammer/Drone · EnemySpawner · BossController
├── Progression/  LevelSystem · ScrapPickup · AudioManager
├── Fusion/       FusionService(DTO·Mock·Worker·Validator·Fallback) · FusionLogger
└── UI/           UIManager · HUDView · LevelUpPanel · FusionPanel · ResultPanel

worker/           Cloudflare Worker (LLM 프록시 + 검증 + 파워 예산 + 캐시 + 폴백)
docs/             문서 + WebGL 빌드 산출물 (GitHub Pages)
```

### 데이터 흐름

```
PartManager (장착 목록)
   ↓ AtomApplier.Apply()   ← 전역 스택 상한 적용
StatBlock (최종 수치)
   ↑ 읽기 전용
PlayerController · WeaponController · PlayerHealth
```

`PlayerController`는 능력치를 **소유하지 않습니다.** 그래서 융합이 붙어도 플레이어 코드를 고칠 일이 없습니다.

### 융합 호출 경로

```
FusionPanel
  → IFusionService (Mock 또는 Worker)
    → Cloudflare Worker   [키 보관 · 캐시 · 검증 · 파워 예산 · 폴백]
      → LLM (최대 2회 호출, 전체 예산 4초)
  → FusionValidator       [Unity 방어 검증: 필드·미지원 원자·NaN·behavior]
  → PartManager.ApplyFusion()
```

---

## 문서

| 문서 | 내용 |
|---|---|
| [`docs/SETUP_UNITY.md`](docs/SETUP_UNITY.md) | 에디터 조립 순서 (프리팹·씬·SO) |
| [`docs/DEPLOY_WEBGL.md`](docs/DEPLOY_WEBGL.md) | WebGL → GitHub Pages 배포 |
| [`docs/PART_PRESETS.md`](docs/PART_PRESETS.md) | 부품 8종·적 3종·보스 수치표 |
| [`docs/DECISIONS.md`](docs/DECISIONS.md) | 설계 결정과 되돌리는 법 |
| [`docs/log_schema.md`](docs/log_schema.md) | AI 호출 로그 스키마 |
| [`docs/assets_license.md`](docs/assets_license.md) | **외부 에셋 출처 (규정 필수)** |
| [`worker/README.md`](worker/README.md) | Worker 배포와 테스트 |

---

## 실행 방법

### 웹 (심사자용)
위 플레이 링크 클릭 → "클릭해서 시작"

### 로컬 개발
```bash
git clone <저장소>
# Unity 20XX.X.X 로 열기
# docs/SETUP_UNITY.md 따라 프리팹·씬 조립
```

### Worker
```bash
cd worker
npm install
npx wrangler secret put ANTHROPIC_API_KEY
npx wrangler deploy
```

---

## 개발

3인 · 5일 · Unity WebGL

개발 과정에서 Claude와 Codex를 기능 단위로 활용했습니다. 상세 내역은 AI 활용 기술 문서를 참고하세요.
