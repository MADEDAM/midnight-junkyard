# 실행하는 법

> **5분 안에 게임이 돌아가게** 만드는 게 목표입니다.
> 프리팹·씬·스프라이트를 하나도 안 만들고, `DevBootstrap`이 전부 런타임에 생성합니다.

---

## 1. Unity 설치 (처음이라면)

1. [unity.com/download](https://unity.com/download) 에서 **Unity Hub** 설치
2. Unity Hub → Installs → **Install Editor**
3. **Unity 6000.x LTS** 또는 **2022.3 LTS** 중 아무거나 (둘 다 됩니다)
4. 모듈 선택 화면에서 **WebGL Build Support** 반드시 체크
   - 나중에도 추가할 수 있지만 지금 하는 게 편합니다
5. 설치는 30분~1시간 걸립니다. 그 사이 다음 단계를 읽어두세요

## 2. 프로젝트 생성 (2분)

Unity Hub → Projects → **New project**

- 템플릿: **2D (Built-In Render Pipeline)**
- 이름: `MidnightJunkyard`
- Create

> 템플릿이 `2D (URP)`만 보이면 그것도 괜찮습니다. 일단 실행은 됩니다.
> 다만 D1에 Built-In으로 다시 만드는 게 좋습니다 (WebGL 용량 때문).

## 3. 스크립트 복사 (1분)

압축 푼 폴더의 `Assets/Scripts` 를 통째로
프로젝트의 `Assets/` 아래에 복사합니다.

```
MidnightJunkyard/
└── Assets/
    └── Scripts/          ← 여기에 통째로 붙여넣기
        ├── DevBootstrap.cs
        ├── Core/
        ├── Data/
        ├── ...
```

Unity 창으로 돌아가면 자동으로 컴파일합니다. 우하단에 스피너가 돌다 멈추면 완료입니다.

**Console 창(Ctrl+Shift+C)에 빨간 에러가 없어야 합니다.** 있으면 그 메시지를 저에게 그대로 보내주세요.

## 4. 태그 3개 추가 (1분) — 이걸 빼먹으면 적이 안 죽습니다

**Edit → Project Settings → Tags and Layers → Tags**

`+` 버튼을 눌러 세 개를 추가합니다.

```
Enemy
Boss
Scrap
```

> `Player`는 Unity 기본 태그라 이미 있습니다. 추가하지 마세요.

## 5. 실행 (30초)

1. Hierarchy 창에서 우클릭 → **Create Empty**
2. 만들어진 `GameObject`를 선택
3. Inspector에서 **Add Component** → `DevBootstrap` 검색해서 추가
4. 상단의 **▶ Play** 버튼

"클릭해서 시작"이 뜨면 성공입니다.

---

## 조작

| 키 | 동작 |
|---|---|
| `WASD` | 이동 |
| 마우스 | 조준 (공격은 자동) |
| `Space` | 대시 |
| 우클릭 | 긴급 부품 배출 (가장 무거운 부품) |

---

## 빨리 테스트하고 싶을 때

`DevBootstrap` Inspector에서:

- **Boss Time Seconds**: `420` → **`60`** 으로 바꾸면 1분 만에 보스가 나옵니다
- 융합은 레벨 4에 처음 나옵니다. 적을 20마리쯤 잡으면 도달합니다

---

## 지금 볼 수 있는 것

- ✅ 이동·대시·자동 공격
- ✅ 적 3종 (쥐 / 압축기가 **붉은 경고선** 후 돌진 / 드론이 원거리 사격)
- ✅ 고철 → 레벨업 → 부품 3중 1택
- ✅ **무게 단계 변화** — 부품을 붙일수록 몸통이 커지고 느려집니다
- ✅ 회전 톱날이 실제로 궤도를 돌며 적을 벱니다
- ✅ **융합 전체 흐름** — 부품 2개 선택 → 자연어 입력 → 대기 연출 → 결과 카드 → 장착/폐기
- ✅ 긴급 배출 (주변 폭발 + 무게 감소 + 속도 부스트)
- ✅ 보스 2단계, 결과 화면, 최고 기록

## 아직 못 보는 것

- 스프라이트가 **동그라미·네모**입니다. 시안 이미지는 아직 안 넣었습니다
- 소리가 없습니다 (`AudioManager`에 클립 미할당)
- UI가 Unity 기본 스타일입니다 (정식 uGUI는 나중에)
- `flamethrower` / `chain_lightning` / `frontal_slam` 부품은 **원자 효과만** 적용되고 전용 공격 모션이 없습니다

---

## 융합을 실제 AI로 돌리려면

기본은 **Mock**입니다. 가짜 결과를 랜덤으로 만들고 15% 확률로 폴백을 반환합니다.
흐름 확인에는 충분하지만, 진짜 LLM을 붙이려면:

```bash
cd worker
npm install
npx wrangler login
npx wrangler secret put ANTHROPIC_API_KEY    # 여기에 API 키
npx wrangler deploy
```

배포되면 `https://mj-fusion.xxxxx.workers.dev` 같은 주소가 나옵니다.

Unity로 돌아와 `DevBootstrap` Inspector에서:
- **Use Worker** 체크
- **Worker Endpoint** 에 위 주소 붙여넣기

이제 융합 입력창에 쓴 문장이 실제로 LLM에 전달됩니다.

**반드시 해볼 입력**
```
무게를 최대한 줄이고 대신 사거리를 포기해
느려도 좋으니 한 방을 강하게
빠르면서 무겁게              ← 모순 지시. 절충안이 나와야 정상
무적으로 만들어줘            ← 어뷰징. 상한에 걸려야 정상
```

---

## 자주 나는 문제

| 증상 | 원인 |
|---|---|
| Console에 `Tag: Enemy is not defined` | 4번 단계를 건너뜀 |
| 적이 총알을 맞아도 안 죽음 | 위와 동일 |
| `NullReferenceException` | 어느 줄인지 그대로 보내주세요 |
| 화면이 비어 있음 | Play를 눌렀는지, `DevBootstrap`이 붙었는지 확인 |
| 융합 대기가 안 끝남 | Console 확인. Worker 주소가 틀렸을 수 있음 |
| 너무 어렵다 / 쉽다 | 정상입니다. 밸런스는 아직 추측값입니다 |

에러가 나면 **Console의 빨간 줄을 그대로** 보내주세요. 대부분 인스펙터 연결 누락이라 금방 잡힙니다.

---

## 이 파일은 임시입니다

`DevBootstrap.cs`는 **프리팹과 uGUI가 완성되면 삭제**하세요.
제출 빌드에는 들어가면 안 됩니다. `docs/SETUP_UNITY.md`가 정식 조립 순서입니다.

지금은 "이 게임이 실제로 재밌는가"를 최대한 빨리 확인하기 위한 도구입니다.
**D3에 재미없다고 판단되면 아이디어를 바꿀 시간이 아직 있습니다.** 그 판단을 위한 것입니다.
