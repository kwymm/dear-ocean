# 3D 에셋 파이프라인

이미지(Codex) → 3D(TRELLIS.2) → 정리·리토폴로지 → 리깅(UniRig) → 동작(UniMate) → 마무리(Blender) 순서입니다. 단계마다 검수 시트를 보고 통과해야 다음으로 넘어갑니다.

- 도구 설치: [README](../README.md#3d-에셋-도구)
- 그림 규칙: [아트 바이블](ART_BIBLE.md)

표기:
- `B` = `%LOCALAPPDATA%\Programs\Blender\blender-5.3.0-windows-x64\blender.exe`
- `<ART>` = WSL에서 본 `art` 폴더 경로(`/mnt/c/.../app01/art`)
- `<annotation>` = `art/unimate/x/asset/annotation.json`

## 1. 이미지 (Codex)

- 지시문에 [아트 바이블](ART_BIBLE.md)을 함께 넘깁니다. 지켜야 할 것:
  - 스타일 문구와 팔레트
  - 평평하고 고른 조명
  - 얇은 것, 투명한 것, 빛나는 것은 빼기
  - 크기(m)
- 캐릭터는 정면 A포즈 한 장과 턴어라운드(정면·옆·뒤) 시트를 같이 만듭니다.
- 결과는 `art/concepts/<id>.png`에 둡니다.

## 2. 3D (TRELLIS.2): 시드 여러 개로 만들고 고르기

```
tools/trellis_server.ps1                                   # 서버 켜기
uv run tools/trellis_generate.py art/concepts/x.png art/models/x.glb --faces 30 --seed 1,2,3,7
B -b -P tools/blender_review.py -- review_x.png art/models/x_s1.glb art/models/x_s2.glb art/models/x_s3.glb art/models/x_s7.glb
```

- 한 번에 40초 정도 걸리므로 시드는 3~4개로 만듭니다.
- 검수 시트는 앞·옆·뒤·위·게임 카메라 각도·와이어프레임을 한 줄씩 나란히 보여 줍니다.
- 뒷면은 AI가 상상해서 만드는 부분이라 결과마다 차이가 큽니다. 캐릭터는 턴어라운드와 비교해 고릅니다.
- 고른 파일을 `art/models/x.glb`로 이름을 바꾸고, 다 쓰면 서버를 끕니다(RAM 확보).

## 2.5 정리와 리토폴로지 (리깅 전에)

- **사물·수조** (뼈 없음): 부품 합치기, 방향 돌리기, 면 줄이기, FBX와 텍스처 내보내기를 한 번에 합니다.
  ```
  B -b -P tools/blender_static.py -- art/models/x.glb Assets/_Game/Resources/Models/x.fbx <삼각형 수> [회전 각도]
  ```
  - 크기와 테두리 구멍 위치(OPENING)를 출력합니다. 수조 테두리는 이 값으로 물 공간에 맞춥니다(`TankShell.Openings`).
  - 겹친 정점은 합치지 않습니다. 이 모델은 UV 경계마다 정점이 나뉘어 있어서, 합친 뒤 면을 줄이면 조각나 무너집니다.
- **캐릭터**: 깨끗한 사각면으로 다시 만듭니다. 복셀로 한 겹짜리 닫힌 몸을 만든 뒤 QuadriFlow로 사각면을 짜고, 원래 색을 새 UV에 구워 옮깁니다.
  ```
  B -b -P tools/blender_retopo.py -- art/models/x.glb art/models/x_retopo.glb 3000
  ```
  - 안쪽 겹이 사라지므로 리깅 뒤 `blender_fix_weights.py`가 필요 없습니다.
- **실제 크기**: 게임은 아트 바이블 크기표의 m 값으로 모델을 배치합니다(`ModelLibrary.Attach`의 size).

## 3. 리깅 (UniRig): 포즈 테스트와 부착용 뼈

```
bash tools/wsl_rig.sh <ART>/models/x_retopo.glb <ART>/rigged/x_rigged.glb               # WSL 안
bash tools/wsl_unimate.sh prep <ART>/rigged/x_rigged.glb <ART>/unimate/x                 # 관절 이름표
B -b -P tools/blender_review.py -- pose_x.png art/unimate/x/asset/x_rigged.glb --poses <annotation>
```

- **관절 이름표**: `asset/annotation_preview.png`와 `REVIEW.md`를 보고, `annotation.json`의 이름표와 좌우 쌍을 확인합니다.
- **포즈 테스트**: 기본, 팔 들기, 팔 앞으로 + 앉기, 팔 내리고 고개 돌리기 + 숙이기를 앞과 옆에서 봅니다. 찢어짐, 접히며 꺼지는 관절, 같이 딸려 가는 옷을 이 단계에서 잡습니다.
- **부착용 뼈**: 마무리 단계에서 `sockets=<annotation>`으로 넣습니다.
  - `Socket_HeadTop`(모자), `Socket_Face`(안경), `Socket_Back`(가방), `Socket_HandL/R`(손에 드는 물건)
  - 동작을 따라 움직이고, 나중에 꾸미기 아이템을 붙이는 자리가 됩니다.

## 4. 동작 (UniMate): 프롬프트 목록과 자동 검사

```
bash tools/wsl_unimate.sh build <ART>/rigged/x_rigged.glb <ART>/unimate/x
RUN=walk REPS=3 CFG=5 bash tools/wsl_unimate.sh motion <ART>/unimate/x "An object walks forward."
B -b -P tools/blender_motion_check.py -- <annotation> art/unimate/x/motions/walk/animated/*.glb
```

검사기는 키 대비 %로 세 가지를 재고, 기준을 넘으면 CHECK로 표시합니다.
- 바닥 파고듦
- 디딘 발의 미끄러짐
- 손이 몸통 안에 들어간 프레임

CHECK가 붙은 후보는 `blender_preview.py`로 직접 보거나 다른 후보를 고릅니다.

**프롬프트 목록**: 잘 된 것과 안 된 것을 계속 쌓습니다. 모두 "An object …" 꼴로, 동작 하나만 적습니다.

| 용도 | 프롬프트 | 설정 | 결과 |
|---|---|---|---|
| 걷기 | `An object walks forward.` | REPS 2–3, CFG 3–5 | 사용 중. 발끝이 바닥을 끌고(초당 키의 약 30%) 바닥을 3% 정도 파고듦 → 다음 생성 때 개선 필요 |
| 대기 | `An object stands still.` | CFG 5 | 좋음 (미끄러짐 1%/s 이하) |
| 대기 | `An object stands idle and breathes.` | | 나쁨: 플레이어 자세가 이상해짐 |
| 대기 | `An object stands and looks around.` | CFG 5 | 쓸 만함 (미끄러짐 약 2%/s) |
| 인사 | `An object raises its arm and waves.` | CFG 5 | 좋음 |
| 헤엄 | `An object swims forward.` | | 사용 중(흰동가리) |

## 5. 마무리 (Blender): 게임 카메라 각도와 색 맞추기

```
B -b -P tools/blender_finalize.py -- <rigged.glb> Assets/_Game/Resources/Models/<id>.fbx <삼각형 수> walk=<동작.glb>:loop idle=<동작.glb>:loop sockets=<annotation>
B -b -P tools/blender_review.py -- final_x.png Assets/_Game/Resources/Models/<id>.fbx
B -b -P tools/blender_grade.py -- Assets/_Game/Resources/Models/<id>_basecolor.png <채도 배율> <밝기 배율>
```

- **최종 검수 시트**: 홀 카메라와 같은 49° 위에서 본 칸이 있습니다. 앞머리가 눈을 가리는지처럼 게임에서만 보이는 문제를 여기서 잡습니다.
- **카드**: 삼각형 수, 텍스처 크기, 크기, 색 평균을 보여 줍니다.
- **색 맞추기**: 색 평균이 아트 바이블 범위를 벗어나면 CHECK가 뜹니다. 그때만 `blender_grade.py`로 조정합니다.
- **삼각형 예산**(휴대폰 발열 기준):

  | 종류 | 삼각형 |
  |---|---|
  | 캐릭터 | 6천 |
  | 생물 | 2.5천 |
  | 수조 테두리·받침 | 2.5천 |
  | 홀 소품 | 0.7~2천 |

## 지금까지 확인한 것 (2026-12-02)

- 두 캐릭터를 리토폴로지(5.5천·5.1천 삼각형)로 바꾸고 부착용 뼈 5개를 넣었습니다.
- **포즈 테스트**: 여자 캐릭터는 팔을 들면 멜빵바지 앞판이 함께 딸려 올라갑니다(어깨 가중치가 앞판까지 번짐). 손 흔들기 동작에서 보일 수 있어 다음에 가중치를 손볼 곳입니다.
- **동작 검사**: 걷기는 위 표대로 발끝 끌림이 있고, 대기와 인사는 깨끗합니다.
