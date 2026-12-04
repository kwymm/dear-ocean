# Dear Ocean (가칭) — 프로토타입

기획서: [docs/PRD.md](docs/PRD.md) · 엔진: Unity 2022.3.11f1 + URP 14 · 가로형 모바일

일기를 쓰면 2~12개의 아이템이 무작위로 태어나 가방에 들어가고, 아쿠아리움 지도를 내려다보며 수조를 눌러 꾸미는 게임입니다.
현재 **Phase 0 + Phase 1(MVP 핵심 루프)** 까지 구현했습니다.

## 실행

- **브라우저에서 바로 플레이**: https://kwymm.github.io/dear-ocean/ (PC·모바일 브라우저, 저장은 그 브라우저에만 남습니다)
  - 웹 빌드는 메뉴 `Dear Ocean > Build WebGL`로 `Builds/WebGL`에 만들고, 그 내용을 `gh-pages` 브랜치에 올리면 갱신됩니다.
  - 웹에서는 입력창을 누르면 그 위에 브라우저 입력창이 겹쳐 열려 한글 입력(IME)이 됩니다. 모바일에서 키보드가 바로 안 뜨면 입력창을 한 번 더 누르세요.
- **에디터**: Unity Hub에서 이 폴더를 열고 `Assets/_Game/Scenes/Bootstrap.unity`를 연 뒤 ▶. Game 뷰는 가로 해상도(예: 1920×1080)로 맞추세요.
  - 이동: 화면 왼쪽 아래 조이스틱 또는 WASD/방향키. 이동 방향은 카메라가 보는 방향 기준입니다.
  - 시점: 3D 화면을 끌면 캐릭터 뒤의 카메라가 돕니다(좌우 회전, 위아래 기울기). 조이스틱을 쥔 채 다른 손가락으로 끌어도 됩니다.
  - 수조 앞에서 `수조 보기` 버튼을 누르거나 수조를 짧게 탭하세요.
  - 휴대폰을 세로로 들면 가로로 돌려 달라는 안내가 나옵니다(웹은 화면 방향을 고정할 수 없음).
- **PC에서 바로 해 보기**: `Builds/Windows/DearOcean.exe` (메뉴 `Dear Ocean > Build Windows (dev)`로 다시 만들 수 있음)
- **처음 받았거나 설정이 깨졌을 때**: 메뉴 `Dear Ocean > Project Setup` (URP 에셋, 기본 머티리얼, 씬, 가로 화면 설정을 다시 만듭니다. 이미 있는 것은 건드리지 않음)
- 저장 파일: `Application.persistentDataPath/save.json` (Windows: `%USERPROFILE%\AppData\LocalLow\DearOcean\Dear Ocean\save.json`). 지우면 처음부터 시작합니다.

## 3D 에셋 도구

- **Blender MCP** ([mcp-for-blender](https://github.com/ahujasid/mcp-for-blender)): Claude Code가 열려 있는 Blender를 조작합니다. Blender를 켜 두면 애드온이 `localhost:9876`에서 기다립니다. 이 PC에서는 safe mode를 켜고 통계 전송을 끈 채 이 프로젝트의 로컬 MCP 설정에 등록돼 있습니다.
- **TRELLIS.2** (이미지 → 3D): 8GB GPU용으로 고친 [andrakis/TRELLIS.2-stableprojectorz](https://github.com/andrakis/TRELLIS.2-stableprojectorz)를 `%USERPROFILE%\ai\TRELLIS.2`에 설치해 이 PC에서 돌립니다. `tools/trellis_server.ps1`로 서버를 켠 뒤 `uv run tools/trellis_generate.py <이미지> <출력.glb>`. 상업용 경로로 설정해 비상업 라이선스 구성요소(nvdiffrast, RMBG-2.0)를 쓰지 않으므로, 이미지는 단색 배경이어야 합니다.
- **UniRig**(리깅)와 **UniMate**(동작 생성): WSL Ubuntu 24.04의 `/root/ai`에 설치합니다. `wsl -d Ubuntu-24.04 -u root -- bash tools/wsl_ai_setup.sh all`. UniMate는 관절 이름표(`prep`)에만 씁니다. 동작 생성 가중치가 비상업(CC BY-NC 4.0)이라 동작은 Blender 스크립트로 만듭니다([라이선스 확인](docs/LICENSE_REPORT.md)).

### 캐릭터·생물·사물 만드는 순서

단계별 명령과 통과 기준은 [docs/ASSET_PIPELINE.md](docs/ASSET_PIPELINE.md)에, 그림 규칙(스타일·팔레트·크기·조명·종류별 구도)은 [docs/ART_BIBLE.md](docs/ART_BIBLE.md)에, 에셋별 통과 기록은 [docs/ASSET_STATUS.md](docs/ASSET_STATUS.md)에 있습니다. 에셋 종류(뼈로 움직이는 생물 / 말랑한 생물 / 흔들리는 것 / 고정된 것)마다 거치는 단계가 다릅니다.

1. **이미지** (Codex, 아트 바이블 규칙)
2. **3D** (TRELLIS.2, 시드 여러 개 → 검수 시트로 고르기, 생성 기록 JSON)
3. **정리·리토폴로지** (`blender_static.py` 사물, `blender_retopo.py` 캐릭터. 물고기는 면 줄이기만)
4. **리깅** (UniRig → 뼈 구조 확인, 포즈 테스트)
5. **동작** (Blender 스크립트: 물고기 `blender_fish_swim.py`, 캐릭터 `blender_character_motion.py` → 동작 자동 검사)
6. **마무리** (`blender_finalize.py`, 부착용 뼈, 게임 카메라 각도·색 범위 검수, `--clip` 동작 띠)

`Resources/Models/<id>.fbx`의 `<id>`가 `player`·`player_male`이면 캐릭터, 아이템 템플릿 id(예: `fish_clownfish`)면 그 생물, `tank_<round|stone>_<small|medium|large>`는 수조 테두리·받침, `prop_*`는 홀 소품에 자동으로 쓰입니다. 없으면 기존 도형 모델이 그대로 나옵니다.

## 테스트

```
Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testResults editmode.xml
Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults playmode.xml
```

| 묶음 | 내용 | 결과 (2026-12-02) |
|---|---|---|
| EditMode 16개 | 구간 경계값 0-34/35-79/80-94/95-99, 고정 시드 100,000회 추첨의 구간·카테고리 빈도(±0.7%p), 2와 12가 모두 나오는지, 잘못된 설정·카탈로그 거부, 일기 내용과 추첨 결과의 독립성, 같은 요청의 중복 지급 방지(재시작 후 포함), 수정 시 재지급 없음, 삭제 시 원문 제거·아이템 유지, 편집 취소, 수조 배치·이동·회수의 원자적 저장, 잘못된 위치·겹침·용량·크기 거부, 가방 필터·정렬·이름 변경, 저장 중단 복구 | 16/16 통과 |
| PlayMode 1개 | 실제 게임을 띄워 HUD 위치 확인 → 일기 작성(연타) → 연출 건너뛰기 → 가방 → 수조 배치·저장 | 1/1 통과 |
| 화면 확인 | Windows 빌드를 `-shots <폴더>`로 실행하면 임시 저장으로 핵심 루프를 자동 진행하며 스크린샷 11장을 남깁니다 (`Assets/_Game/Scripts/Dev/DevShots.cs`) | 확인함 |

**실행하지 못한 검증**: 실제 iOS/Android 기기(터치, Safe Area, 30fps 목표, 메모리), Android/iOS 빌드, 1,000개 이상 보유 시 UI 성능. 성능 목표는 측정 전이므로 달성으로 표시하지 않습니다.

## 구현된 것 (PRD 대응)

| PRD | 구현 |
|---|---|
| §3 메인 화면 | 걸어 다니는 3D 아쿠아리움 1층(로비·아트리움·전시관 12곳, 수조 30개, 그레이박스), 왼쪽 위 일기장·가방(새 아이템 배지), 오른쪽 위 도감·설정, 조이스틱, 카메라 추적, 팝업 중 이동 잠금 |
| §4 일기장 | 제목(선택)·감정 6종(복수 선택)·본문 2,000자, 빈 글 거부·감정만 저장 허용, 닫으면 초안 저장, 지난 기록 목록·상세, 수정(재지급 없음), 삭제(원문 제거, 아이템 유지·연결 해제), 확률 안내 |
| §5 확률 | 35/45/15/5 구간 → 구간 안 균등 수량 → 슬롯마다 카테고리 가중치 → 템플릿 가중치. 설정은 `Resources/RewardConfig.json`, 합이 100이 아니면 적용하지 않음 |
| §6 연출 | 빛 입자 모임 → 물결 → 구간 색 빛무리 → 아이템 하나씩 등장(오버슈트 팝 + 음 높이가 조금씩 다른 효과음) → `N개 획득!`, 건너뛰기, 효과 줄이기·소리 끄기. 지급을 먼저 끝내고 연출만 재생하며, 확인하지 못한 결과는 다음 실행 때 결과 화면으로 복구 |
| §7 카탈로그 | 68종(MVP 목표 60), `Resources/ItemCatalog.json`에 데이터만 추가하면 코드 수정 없이 종 추가. 외형은 아이템별 시드로 팔레트·무늬·크기·발광을 결정 |
| §8 가방 | 상위 그룹 필터, 가방/전시 중/전체, 최신·이름·종류순, NEW 표시, 상세(이름 변경, 획득일, 위치, 연결된 일기 열기), 수조 선택 후 배치 |
| §10 수조 꾸미기 | 관찰 → 꾸미기, 가방에서 넣기, 끌어서 이동(바닥 장식은 바닥면, 헤엄치는 생물은 화면과 평행한 면), 45° 회전, 크기 0.8/1.0/1.2, 가방으로 회수, 겹침·수조 밖 위치는 원래 자리로 되돌림, 저장/취소, 화면만 보기 |
| §11 테마 | 기본 바다 / 겨울 설원(눈 언덕, 얼음, 내리는 눈) |
| §12 도감 | 발견 수/전체, 미발견은 실루엣과 번호, 그룹 필터, 이름 검색, 상세(처음 만난 날, 누적 수, 보유 수, 전시 위치), 새 발견 표시 |
| §16·17 저장 | 한 파일에 원자적으로 저장(임시 파일 → 교체), 실패 시 마지막 저장 상태로 되돌리고 안내, 읽을 수 없는 파일은 `.corrupt`로 보존 |

## 코드 구조

```
Assets/_Game/
  Scripts/Core/      Models.cs(저장 데이터), Rewards.cs(설정·카탈로그·추첨), Game.cs(일기·가방·도감·수조 서비스, 저장소)
  Scripts/Core/FloorLayout.cs  1층 맵(문자 지도: 관·복도·문·수조 자리)
  Scripts/Aquarium/  AquariumWorld(층·캐릭터·카메라), TankView(수조), TankEditor(꾸미기), Visuals(임시 모델·생물 움직임)
  Scripts/UI/        UIKit(코드로 만드는 uGUI), UiRoot(HUD), Diary/Bag/Reveal/CollectionScreen
  Editor/            ProjectSetup(URP·머티리얼·씬·빌드)
  Resources/         RewardConfig.json, ItemCatalog.json
  Tests/             EditMode, PlayMode
```

추첨 서비스(`RewardService.Draw`)는 일기 데이터를 아예 받지 않습니다. 화면은 모두 `Game` 하나를 통해 같은 데이터를 읽고 씁니다.

## 의도적으로 미룬 것 (임시 구현)

- **아트**: 모든 생물·장식·캐릭터는 기본 도형 조합입니다. `ItemVisuals.Build`에서 `prefabKey`로 실제 프리팹을 불러오도록 바꾸면 됩니다. 아이템 아이콘도 색 원판으로 대신합니다.
- **글꼴**: Noto Sans KR Regular(SIL Open Font License 1.1, `Assets/_Game/Resources/Fonts/NotoSansKR-OFL.txt`)를 한글 음절·라틴·UI 기호만 남겨 넣었습니다(2.5MB). 굵은 글씨는 유니티가 합성합니다. 실제 Bold 글꼴은 필요하면 추가하세요.
- **사운드**: 코드로 합성한 짧은 효과음뿐이고 배경음악은 없습니다.
- **일기 암호화**: 지금은 평문 JSON입니다. 실제 일기를 받기 전에 플랫폼 키 저장소 기반 암호화가 필요합니다(PRD §17).
- **가방 목록**: 가상화 대신 40개씩 페이지로 나눕니다.
- 장식 위에 쌓기, 실행 취소, 확대·회전 카메라, 캐릭터 꾸미기, 캘린더, 내보내기, 서버 추첨(PENDING 상태) 등은 Phase 2 이후입니다.

## 다음 단계 (PRD §18)

- Phase 2: 해저 터널, 전시관·수조 종류 확장, 카탈로그 200종과 실제 아트·사운드, 캘린더, 캐릭터 꾸미기, 기기 성능 최적화
- Phase 3: 계정, 공개 스냅샷 방문, 신고·차단

## 알려진 위험

- 프로젝트 경로에 한글(`코딩`)이 있습니다. Android(Gradle) 빌드는 ASCII가 아닌 경로에서 실패할 수 있으니, 실패하면 영문 경로로 옮겨서 빌드하세요.

## 시각 개선 (2026-12-02)

HUD의 일기장·가방·도감·설정에 코드로 그린 아이콘을 넣고 버튼과 종이 패널에 부드러운 그림자를 더했습니다. 가방과 도감은 아이템 prefabKey에 따른 간단한 실루엣을 사용하며, 홀의 벽에 몰딩과 패널을 추가했습니다. 그림과 모델은 프로젝트 내 코드로 생성한 임시 아트이며, 종류별 완성형 일러스트는 추후 작업입니다.

검증: Unity 2022.3.11f1 EditMode 16/16, PlayMode 1/1 통과 및 Windows 개발 빌드 성공. 실제 모바일 기기 성능과 터치·안전 영역은 검증하지 않았습니다.

아이템 아이콘은 프리팹 종류에 따라 산호·식물·돌·나무·조개·갑각류·불가사리·장식 실루엣을 사용합니다. 기본 바다와 겨울 수조에 배경 장식과 유리 가장자리 빛을 더하고 캐릭터 소품 및 수량 구간 색상의 부드러운 보상 입자를 보강했습니다.
