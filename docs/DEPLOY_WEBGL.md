# WebGL → GitHub Pages 배포

> **D1 오전에 이걸 끝내세요.** 코드보다 먼저입니다.
> 여기서 막히면 나머지가 전부 무의미하고, D5에 발견하면 손 쓸 방법이 없습니다.

---

## 왜 이게 최우선인가

대회 규정: **PC 실행 파일(.exe) 제출 불가.** 웹 빌드가 안 열리면 심사 대상에서 제외됩니다.

## 1. 빈 씬으로 먼저 (30~60분)

게임을 만들기 전에, **빈 씬 하나만** 빌드해서 배포가 통하는지 확인합니다.

### Player Settings

`Edit → Project Settings → Player → WebGL 탭`

| 항목 | 값 | 이유 |
|---|---|---|
| Color Space | **Gamma** | Linear는 WebGL에서 문제를 만듦 |
| Publishing → **Decompression Fallback** | **✅ 체크** | GitHub Pages는 `Content-Encoding` 헤더를 못 넣음. **미체크 시 로딩에서 영원히 멈춤** |
| Publishing → Compression Format | Gzip | Fallback을 켰으므로 안전 |
| Publishing → Data Caching | ✅ | 재방문 로딩 단축 |
| Other → Strip Engine Code | ✅ | 용량 감소 |
| Other → Managed Stripping Level | Medium | High는 리플렉션 문제를 만들 수 있음 |
| Resolution → Run In Background | ✅ | 탭 전환 시 멈춤 방지 |
| Splash Image → Show Splash Screen | 해제 (가능한 플랜이면) | 로딩 시간 |

`Build Settings → WebGL → Switch Platform` (첫 전환은 10~30분 걸립니다. 빨리 시작하세요.)

### 빌드

```
Build Settings → Build
출력 폴더: <저장소>/docs
```

**`docs/` 폴더에 빌드하는 이유**: GitHub Pages가 `main` 브랜치의 `/docs` 폴더를 그대로 서빙해줍니다. 별도 브랜치나 CI가 필요 없습니다.

빌드 결과:
```
docs/
├── index.html
├── Build/
│   ├── docs.data.gz
│   ├── docs.framework.js.gz
│   ├── docs.loader.js
│   └── docs.wasm.gz
└── TemplateData/
```

### GitHub Pages 켜기

1. 저장소 → **Settings → Pages**
2. Source: **Deploy from a branch**
3. Branch: **main** / Folder: **/docs** → Save
4. 1~2분 후 `https://<계정>.github.io/<저장소>/` 접속

### 반드시 확인할 것

- [ ] **시크릿 모드**에서 열리는가 (캐시 때문에 착각하기 쉬움)
- [ ] 로딩 바가 끝까지 가는가
- [ ] 브라우저 콘솔(F12)에 빨간 에러가 없는가
- [ ] 모바일 브라우저에서도 최소한 로딩은 되는가

---

## 2. 자주 나는 사고

| 증상 | 원인과 해결 |
|---|---|
| 로딩 바가 안 움직임 / 멈춤 | **Decompression Fallback 미체크.** 가장 흔한 원인 |
| `Unable to parse Build/xxx.framework.js.gz` | 위와 동일 |
| 404 (Build 폴더) | Pages 폴더 설정이 `/root`로 되어 있음. `/docs`로 변경 |
| 흰 화면만 나옴 | 콘솔 확인. 대개 씬이 Build Settings에 추가되지 않음 |
| 소리가 안 남 | 정상. 브라우저는 첫 사용자 입력 전 오디오를 막음 → "클릭해서 시작" 화면 필수 |
| 파일이 100MB 초과 | GitHub 제한. 텍스처 압축·오디오 압축 필요 |

---

## 3. 용량 줄이기 (목표 30MB 이하)

심사위원이 로딩 40초를 기다려주지 않습니다.

| 조치 | 효과 |
|---|---|
| 텍스처 Max Size 512 이하, Compression: Normal | 가장 큼 |
| 오디오 Load Type: **Compressed In Memory**, Format: **Vorbis**, Quality 60% | 큼 |
| BGM은 **Streaming** | 큼 |
| Strip Engine Code ✅ | 중간 |
| 안 쓰는 패키지 제거 (Package Manager) | 중간 |
| Splash Screen 해제 | 작음 |

빌드 후 용량 확인:
```bash
du -sh docs/Build/*
```

---

## 4. 성능 (D3에 측정)

WebGL은 에디터보다 **2~4배 느립니다.** 에디터에서 60fps여도 브라우저에서 25fps일 수 있습니다.

**D3 저녁에 반드시**: 실제 게임을 빌드해 브라우저에서 5분간 플레이하며 프레임 확인.

| 문제 | 조치 |
|---|---|
| 적이 많을 때 끊김 | `WaveTable.maxAlive` 하향 (150 → 100) |
| 주기적으로 순간 멈춤 | GC. `Instantiate`/`Destroy` 남은 곳을 풀링으로 교체 (고철이 1순위) |
| 파티클에서 끊김 | Max Particles 하향, 동시 재생 수 제한 |
| 전반적으로 느림 | 카메라 Orthographic Size 축소 → 화면 내 오브젝트 감소 |

브라우저 개발자 도구 → Performance 탭으로 프로파일링할 수 있습니다.

---

## 5. Cloudflare Worker 연동 확인

WebGL에서 외부 API 호출은 **CORS**가 걸립니다. Worker가 `Access-Control-Allow-Origin`을 내려주므로 정상 동작해야 하지만, D2에 반드시 실기기 확인하세요.

```
1. Worker 배포:  cd worker && npx wrangler deploy
2. 엔드포인트 복사: https://mj-fusion.<계정>.workers.dev
3. Unity의 WorkerFusionService.endpoint 에 붙여넣기 (뒤에 /fuse 없이 그대로)
4. WebGL 빌드 → 브라우저 → 융합 시도 → 콘솔에 CORS 에러 없는지 확인
```

**로컬 에디터에서는 되는데 WebGL에서 안 되는 경우가 많습니다.** 반드시 브라우저에서 확인하세요.

---

## 6. 제출 전 최종 체크

- [ ] 시크릿 모드에서 링크가 열림
- [ ] 처음부터 보스 처치까지 완주 가능
- [ ] 콘솔에 빨간 에러 없음
- [ ] 빌드 용량 30MB 이하
- [ ] 저장소가 public이거나 `dl_gameai_reviewer@nhn.com` 초대됨
- [ ] README에 플레이 링크·조작법 명시
- [ ] 커밋이 기능 단위로 여러 개 쌓여 있음
