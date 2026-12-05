# 에셋 현황

게임에 들어간 파이프라인 에셋과 단계별 통과 결과입니다. 기준과 표기는 [파이프라인](ASSET_PIPELINE.md#통과-기준)을 따릅니다.

- 결과: PASS 통과 · WARN 고칠 점 있음 · FAIL 막힘 · N/A 해당 없음 · 미확인
- 라이선스는 [라이선스 확인](LICENSE_REPORT.md)을 따릅니다. 표의 FAIL은 상업 출시 기준이고, 시제품에서는 그대로 씁니다.

에셋을 새로 넣거나 고치면 이 표를 함께 고칩니다(2026-12-04 기준).

> **2026-12-04 그래픽 정책 변경 (`AGENTS.md`)**
> - 아래 PASS는 예전 정책으로 받은 결과입니다.
> - 예전 정책: 무광 점토 스타일 문구, TRELLIS 512, 중앙값 19배 면 줄이기, 거칠기·금속 맵 버림, 텍스처 256/512, LOD 없음.
> - 새 정책으로 다시 확인할 항목: PBR 보존, LOD0~2, 텍스처 크기, 재질 프로필, 원본 대비 실루엣. 확인하면 결과를 이 표에 다시 적습니다.
> - 대표 에셋부터 확인합니다: 흰동가리, 대표 산호, 큰 나무, 꽃 화분, 원목 벤치, 등불(Phase 3).

| 에셋 | 종류 | 삼각형 | 1 이미지 | 2 3D | 2.5 정리 | 3 리깅 | 4 동작 | 5 내보내기·게임 | 라이선스 |
|---|---|---|---|---|---|---|---|---|---|
| `fish_clownfish` **기준 에셋** | A 물고기 | 2000 | PASS | PASS | PASS (리토폴로지는 지느러미를 지워서 면 줄이기만) | PASS (척추 사슬 7개, 지느러미 뼈 4개에 정점 없음) | PASS (절차형 `swim`·`hover`, 이음매 0) | PASS | PASS |
| `player`·`player_male` (2026-12-04 사용자 선택 ③: Codex가 매끈한 덩어리로 다시 그린 여자 `char5_girl_v2`, 남자 `char5_boy_v2`) | A 캐릭터 | 7999·7998 | PASS | PASS (1024, 여자 시드 1·남자 시드 3). 색은 `blender_recolor.py`로 그림 색 복원 | PASS (`blender_lowpoly.py`: 원본 면 그대로 줄이기, 노멀맵 없음) | PASS (UniRig 새로, 뼈 28·19개, 머리카락은 머리·목만) | PASS (Blender 스크립트 `walk`·`run`·`idle`) | PASS (게임에서 양면으로 그림) | PASS |
| `tank_round_*`, `tank_stone_*` (6종, 2026-12-03 게임에서 뺌: 수조는 `TankShell`이 벽 속 둥근 창으로 만듦. 원본은 `art/models`) | D 수조 | 2634~2998 | PASS | PASS | PASS (리토폴로지 + 노멀맵) | N/A | N/A | 안 씀 | PASS |
| `prop_bench` (2026-12-03까지 `prop_plant`, `prop_sconce`, `prop_frame`, `prop_stairs`, `prop_table`도 있었으나 안 써서 게임 폴더에서 뺌. 원본은 `art/models`) | D 홀 소품 | 2766 | PASS | PASS | PASS (리토폴로지 + 노멀맵) | N/A | N/A | 2026-12-05 안 씀: 어두운 조각 벤치에 주황 방석이라 고른 지도의 밝은 원목 벤치와 달라 `prop_bench_slat`로 바꿈. 게임 폴더에서 빼서 `art/models/retired_2026-12-05/` | PASS |
| `prop_bench_slat`, `light_lantern`, `sign_banner_fish` (2026-12-05 시각 다듬기, 고른 지도 `overview_2`의 원목 벤치·등불·물고기 현수막) | D 홀 소품·조명·안내판 | LOD0·1·2: 3424·1408·960, 2552·1272·792, 2112 (세 단계 같음) | N/A (그림 없이 지도를 보고 모양을 정함) | N/A: 규칙적인 구조라 이미지→3D 대신 `tools/blender_props.py`가 Blender Python으로 만듦(모서리 둥글리기, 나뭇결·천 짜임·청동 노멀맵, 금속·매끄러움 맵, 등불 유리 발광) | PASS | N/A | N/A | PASS (게임 화면 `docs/graphics_overhaul/polish.md`) | PASS (직접 만듦) |
| `plant_tree_large`, `plant_flower_round`, `plant_leafy_pot`, `plant_box_long`, `plant_topiary_small` (2026-12-03 시안 `plants_1`). 2026-12-05: 꽃 화분의 화분 부분이 어두운 황갈색이라 게임 조명에서 갈색 바구니처럼 보여, 시안의 크림색으로 옮긴 텍스처(`plant_flower_round_cream.png`, `tools/recolor_pot.py`)를 게임이 씀. 원래 텍스처는 그대로 | D 홀 식물 | 2554, 1888, 3500, 3500, 3500 | PASS | PASS (`--faces 30` 시드 1·2·3에서 고름: 2, 2, 1, 2, 2). 화분 식물·긴 화단은 `blender_recolor.py`로 색 복원. 큰 나무는 앞면이 4%뿐이라 복원 도구가 거부 | WARN: 큰 나무·꽃 화분은 리토폴로지 + 노멀맵. 화분 식물·긴 화단·토피어리는 면 줄이기(리토폴로지가 잎을 뭉개고 검은 점을 냄). 분홍으로 바뀐 꽃과 살구색 화분은 텍스처 색을 옮겨 고침 | N/A | N/A | PASS (복도 그리기 218 → 199) | PASS |
| 물고기·심해어 25종 `fish_*`(흰동가리 빼고 18), `deep_*` 6, `crust_shrimp`, `crust_krill` (2026-12-03 시안 `creatures_fish_1`·`creatures_big_1`) | A 물고기 | 900 (작은 물고기·새우), 1500, 2400 (고래상어·귀상어) | PASS | PASS (`--faces 30` 시드 1). 방향 맞추기 0.75~0.95. 블롭피시·도마뱀물고기·새우·크릴은 앞면이 적어 색 복원 거부, TRELLIS 색 그대로 | PASS (면 줄이기) | PASS (`blender_fish_rig.py` 곧은 뼈 7개) | PASS (절차형 `swim`·`hover`) | PASS (2026-12-03 시험 배치로 모든 수조에) | PASS |
| `fish_manta`, `other_turtle`, 게 3종, `crust_lobster`, `crust_crayfish`, `other_nudibranch`, `other_seacucumber` | A 헤엄·기는 생물 (뼈 없음) | 1500 | PASS | PASS. 가재·해삼(-90°)·거북(90°)은 옆으로 누워 나와 정리 도구 회전으로 앞을 보게 고침 | PASS | N/A (게임 코드가 몸을 움직임) | N/A | PASS | PASS |
| `other_moonjelly`, `other_octopus`, `other_seahorse`, `other_starfish`, `other_urchin`, `other_clam` | B·C 기타 생물 | 1500 | PASS | PASS | PASS | N/A | N/A | PASS | PASS |
| 산호 6, 해초 5, `moss_java`, `plant_anubias`·`vallisneria`·`ludwigia` (시안 `flora_1`) | C 수초·산호 | 1500 | PASS | PASS | PASS | N/A | N/A (`sway`는 게임 코드) | PASS. 중앙 수조에도 10개를 키워 배치 | PASS |
| `light_sconce`, `light_post`, `light_pendant`, `light_downlight`, `sign_banner` (시안 `hall_lights_2`·`hall_signs_1`). 2026-12-05: `light_post`(가늘고 어두움)와 `sign_banner`(남색에 얼룩)는 `light_lantern`·`sign_banner_fish`로 바꾸고 게임 폴더에서 빼서 `art/models/retired_2026-12-05/` | D 홀 조명·안내판 | 450, 500, 500, 281, 600 | PASS | PASS. 벽등은 옆으로 나와 -90° 회전. 유리 부분 발광(`emission_mask.py`). 수조 옆 등은 3D가 깨져(앞면 2%) 빼고 벽등을 같이 씀 | PASS (면 줄이기) | N/A | N/A | PASS (복도 그리기 209, 삼각형 125.7천) | PASS |
| `stone_basalt`·`stone_limestone`·`stone_crystal`, `wood_log`, `decor_cave`·`decor_lighthouse` (2026-12-04, 512) | C 수조 장식 | 700·700·900, 900, 900·900 | PASS | PASS | PASS (방향 맞추기 → 색 복원 → 면 줄이기). 현무암·석회암은 중앙 수조 바위 7개라 700, 나머지는 복도 예산에 맞춰 900 | N/A | N/A | PASS (모든 수조 시험 배치) | PASS |
| `moss_marimo`, `stone_pebble`, `wood_branch`·`wood_root`, `decor_chest`·`decor_shipwreck` (2026-12-04, 512에서 깨져 1024로 다시) | C 수조 장식 | 899, 900, 900·900, 900·900 | PASS | PASS (1024) | PASS (안쪽 겹 85~89%라 `blender_lowpoly.py`로 먼저 지움). 돌 무더기는 색 복원 없이 원래 색, 보물상자는 TRELLIS 방향 그대로 | N/A | N/A | PASS | PASS |
| `sign_kiosk`, `sign_stand`, `sign_nameplate`, `door_grand` (2026-12-04, 512) | D 홀 안내판·문 | 1200, 800, 264, 3000 | PASS | PASS | PASS. 이름판은 수조마다 하나라 264로 줄임 | N/A | N/A | PASS (키오스크·계단 안내판·정문은 코드가 모델이 있으면 씀, 이름판은 `TankShell` 이름 카드 자리) | PASS |
| `hall_floor`, `hall_wall`, `hall_column`, `hall_ceiling` (Codex 그림 `tex_*`, `tools/texture_tile.py`) | 텍스처 | | PASS | N/A | N/A | N/A | N/A | PASS (바닥은 타일 색을 기존 연보라·흰색으로 옮김, 벽 결은 0.02로 약하게) | PASS |
| `floor_walnut`, `wall_teal`, `wainscot_walnut` | 텍스처 | | PASS | N/A | N/A | N/A | N/A | PASS | PASS |

## 남은 일

- **여자 캐릭터 동작 교체** (상업 출시 전 필수): `tools/blender_character_motion.py`로 `walk`·`idle`을 다시 만듭니다. 남자 캐릭터는 끝났습니다(2026-12-03).
- **여자 캐릭터 가중치**: 멜빵 앞판에 번진 어깨 가중치를 정리합니다.
- **시험 배치 지우기**: `Assets/_Game/Scripts/Dev/PreviewStock.cs`는 2026-12-03 확인용입니다. 플레이어가 직접 수조를 채우게 되면 지웁니다.
