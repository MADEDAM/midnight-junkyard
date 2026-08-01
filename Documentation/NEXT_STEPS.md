# 커밋 계획과 남은 작업

> 자리를 비우신 동안 만든 것을 정리했습니다.
> **한 커밋 = 컴파일되고 실행되는 상태**를 유지하세요. 커밋 메시지에 "왜"를 한 줄 남기면 그게 나중에 AI 기술 문서 5장의 재료가 됩니다.

---

## 지금 바로 커밋할 수 있는 것

```bash
git init
git add .gitignore .gitattributes README.md docs/
git commit -m "docs: 프로젝트 문서, 배포/조립 가이드, 로그 스키마"

git add worker/
git commit -m "feat(worker): 융합 프록시 - 검증, 파워 예산, 캐시, 폴백

- API 키는 Worker 시크릿에만 보관
- 원자-행동 비호환 시 해당 원자만 제거 (응답 전체를 버리지 않음)
- 최대 2회 호출, 전체 예산 4초"

git add Assets/Scripts/Core Assets/Scripts/Data
git commit -m "feat: 열거형, 게임 상태 기계, SO 데이터 정의, 공용 유틸"

git add Assets/Scripts/Parts
git commit -m "feat: 원자 누적/전역 상한, 무게 시스템, 부품 관리자, 소켓 비주얼

전역 스택 상한이 없으면 융합 3회 누적 시 배율이 곱연산으로 폭주함"

git add Assets/Scripts/Player Assets/Scripts/Enemies Assets/Scripts/Progression
git commit -m "feat: 플레이어, 무기, 적 3종, 보스 2단계, 레벨/고철"

git add Assets/Scripts/Fusion Assets/Scripts/UI
git commit -m "feat: 융합 서비스(Mock/Worker/검증/폴백), 로거, 전체 UI

Mock은 지연과 폴백을 흉내내므로 Worker 없이도 흐름 완성 가능"
```

`Assets/Scripts/` 전체를 한 번에 커밋하지 말고 위처럼 나누세요. **커밋 3개짜리 저장소는 심사에서 인상이 나쁩니다.**

---

## Unity에서 해야 할 일 (코드로 못 만든 것)

`docs/SETUP_UNITY.md`를 순서대로 따라가면 됩니다.

- [ ] 프로젝트 생성 + Player Settings (Gamma / Old Input / Decompression Fallback)
- [ ] **빈 씬 WebGL → GitHub Pages 배포 확인** ← 최우선
- [ ] 태그·레이어·Layer Collision Matrix (**Enemy↔Enemy 반드시 해제**)
- [ ] ScriptableObject 13개 생성 (`docs/PART_PRESETS.md` 수치표)
- [ ] 프리팹 8개 (Player / Projectile / Enemy×3 / Scrap / OrbitPart / Boss / HazardZone)
- [ ] 씬 조립 + 인스펙터 연결
- [ ] FusionPanel UI 4단계 구성
- [ ] 스프라이트 반입 (시안 배경 제거 + 아웃라인)

---

## 코드로 아직 안 만든 것

| 항목 | 상태 | 비고 |
|---|---|---|
| `flamethrower` 행동 로직 | 미구현 | `projectile`(관통+화상)로 대체 가능 |
| `chain_lightning` 행동 로직 | 미구현 | `projectile`(다중 발사)로 대체 가능 |
| `frontal_slam` 행동 로직 | 미구현 | `orbit`(큰 반경·느린 회전)으로 대체 가능 |
| `shield` / `passive_armor` | 원자만 동작 | 패시브라 별도 로직 불필요 |
| `dash_trigger` 행동 로직 | 미구현 | 대시 종료 지점 충격파. 여유 있으면 |
| 폐기 사유서 | **후보 기능** | D3에 코어가 안정되면 |
| 부품 배출 이펙트 | 미구현 | 파티클 프리팹만 붙이면 됨 |

> **행동 5종이 미구현이어도 게임은 성립합니다.** `orbit`과 `projectile`만으로 부품 8개 중 5개가 커버되고, 나머지는 원자 효과(화상·연쇄·넉백)로 차별화됩니다. D3에 시간이 남으면 그때 붙이세요.

---

## 우선순위 (시간이 부족할 때 자르는 순서)

1. `dash_trigger` 충격파
2. 폐기 사유서
3. 정예 개체
4. 보스 2단계 위험 구역
5. 음악 레이어 전환
6. 부품 소켓 비주얼 (스탯만 변해도 플레이는 됨)

**절대 자르면 안 되는 것**: WebGL 배포, 융합 시스템, 폴백, AI 호출 로그, 결과 화면

---

## D1 체크리스트

**오전**
- [ ] Unity 프로젝트 생성 + 설정
- [ ] Git 초기화, 위 커밋 순서대로 push
- [ ] **빈 씬 WebGL → GitHub Pages → 시크릿 모드로 확인**

**오후**
- [ ] 태그·레이어·SO·프리팹
- [ ] 씬 조립, 플레이어 이동/공격 확인
- [ ] 적 스폰 → 추적 → 처치 → 고철 드롭
- [ ] 레벨업 → 부품 선택 → 스탯 변화 확인

**저녁**
- [ ] `docs/assets_license.md`에 오늘 쓴 폰트/이미지 기록
- [ ] 실제 게임으로 WebGL 재배포 + 프레임 확인
- [ ] Worker 배포 (`wrangler secret put` → `wrangler deploy`)

---

## 팀원이 합류하면

씬 파일 충돌을 피하기 위해 **작업을 프리팹 단위로 나누세요.**

| 담당 | 건드리는 프리팹 |
|---|---|
| A | Player, Projectile |
| B | Enemy×3, Boss, Systems |
| C | UI_Canvas, Environment |

씬(`Game.unity`) 자체를 동시에 수정하는 것만 피하면 머지 사고가 거의 없습니다.
