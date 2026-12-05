# 그래픽 제작 정책 개편 기록 (2026-12-04~)

사용자의 "Dear Ocean 그래픽 제작 정책 전면 개선 지시서"(2026-12-04)를 단계별로 진행한 기록입니다. 규칙 원문은 [`AGENTS.md`](../../AGENTS.md)에 있습니다.

| 기준 상태 | 위치 |
|---|---|
| 코드 | git 태그 `baseline-graphics-2026-12-04` (커밋 2a6102f) |
| 화면 9장과 성능 | [`baseline_2026-12-04/`](baseline_2026-12-04/) (Windows 개발 빌드 1280×720, PC RTX 3070 Ti) |
| 고른 시안 | `art/mockups/2026-12-04/overview_2.png` |

## 단계

| Phase | 내용 | 상태 | 기록 |
|---|---|---|---|
| 1 | 기존 상태 보존, AI 제작 규칙 정리, `AGENTS.md` | 완료 (2026-12-04) | 이 문서 |
| 2 | 수조 렌더링 (중앙 원통 수조 기준) | 완료 (2026-12-04), 휴대폰 성능 UNVERIFIED | [`phase2_tank.md`](phase2_tank.md) |
| 3 | PBR과 대표 에셋 6종 | 완료 (2026-12-04), 휴대폰 성능 UNVERIFIED | [`phase3_pbr.md`](phase3_pbr.md) |
| 4 | 고정 환경 편집기 장면, 라이트맵, 라이트 프로브 | 완료 (2026-12-05), 휴대폰 성능 UNVERIFIED | [`phase4_lighting.md`](phase4_lighting.md) |
| 5 | 지도 전체 완성 (수조·재질 확장, 배경, 카메라) | 모델·수조 완료 (2026-12-05). 배경·카메라는 **사용자 선택 대기** | [`phase5_map.md`](phase5_map.md) |
| 6 | 최적화 (LOD, 컬링, 휴대폰 프로필, 실측) | PC 측정과 프로필 완료 (2026-12-05). 휴대폰 실측 **UNVERIFIED** | [`phase6_perf.md`](phase6_perf.md) |
| 다듬기 | 시각 다듬기: 노출·조명, 물과 유리, 수조 속, 배경, 소품 모델, 카메라 | 완료 (2026-12-05), 휴대폰 **UNVERIFIED** | [`polish.md`](polish.md) |

## Phase 1: 규칙 정리

### 바꾼 파일

| 파일 | 바뀐 점 |
|---|---|
| `AGENTS.md` (새로 만듦) | Codex와 Claude Code 공통 지침. 다른 문서·기억보다 우선 |
| `CLAUDE.md` (새로 만듦) | Claude Code가 `AGENTS.md`를 읽게 함(`@AGENTS.md`) |
| `docs/ART_BIBLE.md` | 스타일 문구 교체, 피할 방향 추가, 재질 무광 강제 삭제, 3D용 그림 조명 규칙 수정, 220/125k를 참고값으로 |
| `docs/ASSET_PIPELINE.md` | 정책 변경 머리말, 참고 이미지 실제 입력·기록, LOD 3단계와 시험 범위, 텍스처 정책, LOD를 "하지 않기로 한 것"에서 뺌 |
| `docs/ASSET_STATUS.md` | 지금 PASS는 예전 정책 결과이고 다시 확인할 항목을 적음 |
| `.gitignore` | `diagnostics/`(개인 지침 원문이 든 진단 자료)를 커밋하지 않게 함 |
| Claude 기억 5개 (저장소 밖) | 아래 표의 예전 규칙을 새 규칙에 맞춤. `AGENTS.md`가 우선한다고 적음 |

### 예전 규칙과 새 규칙

| 주제 | 예전 규칙 (출처) | 새 규칙 (`AGENTS.md`) |
|---|---|---|
| 공통 스타일 문구 | `soft stylized 3D, smooth matte clay / soft-vinyl toy surfaces, very rounded chunky simplified forms, warm pastel colours, gentle low-contrast shading` (ART_BIBLE) | `High-quality polished stylized 3D game asset, … crisp and readable details.` + 피할 방향 `Avoid matte clay appearance, …` (4장) |
| 3D용 그림 조명 | `flat even lighting, no cast shadows, no specular highlights`: 재질까지 무광 (ART_BIBLE) | 고른 스튜디오 조명, 단색 배경, 드리운 그림자·강한 반사점 없음. 재질은 무광으로 강제하지 않음 (4.1) |
| 모델 재질 | "금속 광택과 거울 반사는 쓰지 않음. 모든 모델 매끄러움 0.1, 금속 0" (ART_BIBLE, `ModelImportSettings.cs`) | 재질 프로필 13종. AI PBR 맵은 종류별로 검수 (7장) |
| 참고 이미지 | 스타일만 글로 참고. "matte clay or plush materials" (Claude 기억). 실제 입력으로 넘긴 것은 255건 중 20건 | 폴더 그림을 실제 생성 입력으로 넘기고 파일 이름을 `art/concepts/<id>.refs.txt`에 기록 (4.2) |
| 면 수 | 종류별 예산(작은 물고기 1.5~2천, 해초·산호 0.3~1.5천, 홀 소품 0.8~3천)을 "휴대폰 발열 기준"으로 적용. 중앙값 19배 감소 (ASSET_PIPELINE) | 원본 GLB 보존, LOD0·1·2. LOD0 시험 범위(물고기 2~5천, 나무·꽃 화분 4~8천 등), 종류마다 다른 비율, 눈에 띄는 구조 보존 (5장) |
| LOD | "하지 않기로 한 것" (ASSET_PIPELINE) | 합니다. 화면 단위로 전환과 성능 확인 (5장) |
| 텍스처 | 1024로 만들어 게임에서 256(수조 아이템)·512(홀 소품)로 줄임. 근거는 웹 다운로드 크기 | 원본 1024 보존, 수조 아이템 512~1024·홀 소품 1024 시험, WebGL과 Android/iOS 정책 분리, 메모리·다운로드 따로 측정, 필요한 알파 보존 (6장) |
| PBR 맵 | 기본색과 노멀만 내보내고 거칠기·금속 맵은 버림 (`blender_static.py`, `blender_finalize.py`) | 기본색, 금속, 거칠기(→ 매끄러움 1 − 거칠기), 노멀, AO, 발광 보존. 데이터 텍스처는 Linear (7장) |
| 화면 예산 | "각 화면을 그리기 220번 근처로" (Claude 기억, ART_BIBLE, ASSET_PIPELINE) | 초기 참고값. 제작 제한이 아님. 30 fps를 실기기에서 측정 (10장) |
| 휴대폰 렌더 설정 | 휴대폰은 30 fps, 렌더 스케일 0.8, HDR 끔을 고정 (Claude 기억, `GameBootstrap.cs`) | 그래픽 프로필 5종. 30 fps는 유지 가능, 렌더 스케일과 HDR은 측정으로 결정. 적용 프로필 로그 (11장) |
| 간접광·그림자 | 층을 실행 중에 지어서 굽지 못함 → 흉내만. 그림자 거리 12 m (예전 걷기 카메라 기준) | 고정 환경은 편집기에서 만들어 굽고, 동적인 것만 실행 중 생성. 그림자 거리를 무작정 늘리지 않음 (8장) |
| 지도에서 생물 | 지도 카메라가 멀면 물고기를 그리지 않음 | 사용자가 놓은 생물은 지도에서도 보이게. LOD, 갱신 빈도로 비용을 줄임 (9장) |
| 성능 보고 | PC `perf.txt` 값을 예산과 비교 | PC 값을 휴대폰 성능으로 보고하지 않음. 실기기 미측정은 UNVERIFIED. 네이티브와 휴대폰 WebGL 따로 기록 (2·10장) |
| 작업 방식 | 최소 변경 우선 (ponytail 플러그인) | 그래픽 개편에 필요한 구조 변경은 허용. 필요한 조명·재질·셰이더·최적화는 빼지 않음 (15장) |
| 그대로 둔 규칙 | 시안 4개 → 사용자 선택, 골든 씬과 같은 카메라 전후 비교, 12항목 게이트, 공개 저장소 보안, 한국어 | 그대로 (3·12·16장) |

### 시험

문서와 규칙만 바꿨습니다. 게임 코드와 에셋은 바꾸지 않았으므로 빌드와 화면은 기준 상태와 같습니다.
