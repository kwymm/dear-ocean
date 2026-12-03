# 에셋 현황

게임에 들어간 파이프라인 에셋과 단계별 통과 결과입니다. 기준과 표기는 [파이프라인](ASSET_PIPELINE.md#통과-기준)을 따릅니다.

- 결과: PASS 통과 · WARN 고칠 점 있음 · FAIL 막힘 · N/A 해당 없음 · 미확인
- 라이선스는 [라이선스 확인](LICENSE_REPORT.md)을 따릅니다. 표의 FAIL은 상업 출시 기준이고, 시제품에서는 그대로 씁니다.

에셋을 새로 넣거나 고치면 이 표를 함께 고칩니다(2026-12-03 기준).

| 에셋 | 종류 | 삼각형 | 1 이미지 | 2 3D | 2.5 정리 | 3 리깅 | 4 동작 | 5 내보내기·게임 | 라이선스 |
|---|---|---|---|---|---|---|---|---|---|
| `fish_clownfish` **기준 에셋** | A 물고기 | 2000 | PASS | PASS | PASS (리토폴로지는 지느러미를 지워서 면 줄이기만) | PASS (척추 사슬 7개, 지느러미 뼈 4개에 정점 없음) | PASS (절차형 `swim`·`hover`, 이음매 0) | PASS | PASS |
| `player`·`player_male` (2026-12-03 시안 `char5_1`: 여자 `char5_girl_v1`, 남자 `char5_boy_v1`) | A 캐릭터 | 7999·7999 | PASS | PASS (`--faces 60` 시드 1). 색은 `blender_recolor.py`로 그림 색 복원(`k=24`, 명암 유지) | PASS (`blender_lowpoly.py`: 원본 면 그대로 줄이기, 노멀맵 없음) | PASS (UniRig, 뼈 28·22개. 새 몸은 `blender_reskin.py`로 가중치 옮김, 머리카락은 머리·목만) | PASS (Blender 스크립트 `walk`·`run`·`idle`) | PASS | PASS |
| `tank_round_*`, `tank_stone_*` (6종, 2026-12-03 게임에서 뺌: 수조는 `TankShell`이 벽 속 둥근 창으로 만듦. 원본은 `art/models`) | D 수조 | 2634~2998 | PASS | PASS | PASS (리토폴로지 + 노멀맵) | N/A | N/A | 안 씀 | PASS |
| `prop_bench` (2026-12-03까지 `prop_plant`, `prop_sconce`, `prop_frame`, `prop_stairs`, `prop_table`도 있었으나 안 써서 게임 폴더에서 뺌. 원본은 `art/models`) | D 홀 소품 | 2766 | PASS | PASS | PASS (리토폴로지 + 노멀맵) | N/A | N/A | PASS | PASS |
| `plant_tree_large`, `plant_flower_round`, `plant_leafy_pot`, `plant_box_long`, `plant_topiary_small` (2026-12-03 시안 `plants_1`) | D 홀 식물 | 2554, 1888, 3500, 3500, 3500 | PASS | PASS (`--faces 30` 시드 1·2·3에서 고름: 2, 2, 1, 2, 2). 화분 식물·긴 화단은 `blender_recolor.py`로 색 복원. 큰 나무는 앞면이 4%뿐이라 복원 도구가 거부 | WARN: 큰 나무·꽃 화분은 리토폴로지 + 노멀맵. 화분 식물·긴 화단·토피어리는 면 줄이기(리토폴로지가 잎을 뭉개고 검은 점을 냄). 분홍으로 바뀐 꽃과 살구색 화분은 텍스처 색을 옮겨 고침 | N/A | N/A | PASS (복도 그리기 218 → 199) | PASS |
| 물고기·심해어 25종 `fish_*`(흰동가리 빼고 18), `deep_*` 6, `crust_shrimp`, `crust_krill` (2026-12-03 시안 `creatures_fish_1`·`creatures_big_1`) | A 물고기 | 900 (작은 물고기·새우), 1500, 2400 (고래상어·귀상어) | PASS | PASS (`--faces 30` 시드 1). 방향 맞추기 0.75~0.95. 블롭피시·도마뱀물고기·새우·크릴은 앞면이 적어 색 복원 거부, TRELLIS 색 그대로 | PASS (면 줄이기) | PASS (`blender_fish_rig.py` 곧은 뼈 7개) | PASS (절차형 `swim`·`hover`) | PASS (2026-12-03 시험 배치로 모든 수조에) | PASS |
| `fish_manta`, `other_turtle`, 게 3종, `crust_lobster`, `crust_crayfish`, `other_nudibranch`, `other_seacucumber` | A 헤엄·기는 생물 (뼈 없음) | 1500 | PASS | PASS. 가재·해삼(-90°)·거북(90°)은 옆으로 누워 나와 정리 도구 회전으로 앞을 보게 고침 | PASS | N/A (게임 코드가 몸을 움직임) | N/A | PASS | PASS |
| `other_moonjelly`, `other_octopus`, `other_seahorse`, `other_starfish`, `other_urchin`, `other_clam` | B·C 기타 생물 | 1500 | PASS | PASS | PASS | N/A | N/A | PASS | PASS |
| 산호 6, 해초 5, `moss_java`, `plant_anubias`·`vallisneria`·`ludwigia` (시안 `flora_1`) | C 수초·산호 | 1500 | PASS | PASS | PASS | N/A | N/A (`sway`는 게임 코드) | PASS. 중앙 수조에도 10개를 키워 배치 | PASS |
| `light_sconce`, `light_post`, `light_pendant`, `light_downlight`, `sign_banner` (시안 `hall_lights_2`·`hall_signs_1`) | D 홀 조명·안내판 | 450, 500, 500, 281, 600 | PASS | PASS. 벽등은 옆으로 나와 -90° 회전. 유리 부분 발광(`emission_mask.py`). 수조 옆 등은 3D가 깨져(앞면 2%) 빼고 벽등을 같이 씀 | PASS (면 줄이기) | N/A | N/A | PASS (복도 그리기 209, 삼각형 125.7천) | PASS |
| **남은 것** `moss_marimo`, 돌 4, 나무 3, 장식 4, `sign_kiosk`, `sign_nameplate`, `sign_stand`, `door_grand` | | | PASS (그림 있음) | 미확인: 2026-12-03 메모리 부족으로 3D 변환 서버가 멈춤. 게임은 예전 코드 모양을 씀 | | | | | |
| `hall_floor`, `hall_wall`, `hall_column`, `hall_ceiling` (Codex 그림 `tex_*`, `tools/texture_tile.py`) | 텍스처 | | PASS | N/A | N/A | N/A | N/A | PASS (바닥은 타일 색을 기존 연보라·흰색으로 옮김, 벽 결은 0.02로 약하게) | PASS |
| `floor_walnut`, `wall_teal`, `wainscot_walnut` | 텍스처 | | PASS | N/A | N/A | N/A | N/A | PASS | PASS |

## 남은 일

- **여자 캐릭터 동작 교체** (상업 출시 전 필수): `tools/blender_character_motion.py`로 `walk`·`idle`을 다시 만듭니다. 남자 캐릭터는 끝났습니다(2026-12-03).
- **여자 캐릭터 가중치**: 멜빵 앞판에 번진 어깨 가중치를 정리합니다.
- **남은 3D 16개**: 위 표의 "남은 것"을 TRELLIS로 만들고 `tools/blender_face_front.py` → 색 복원 → 정리로 넣습니다. 코드는 모델이 생기면 자동으로 씁니다(키오스크·계단 안내판·정문·중앙 수조 바위). 수조 이름판(`sign_nameplate`)은 `TankShell`의 이름 카드 자리에 넣는 코드가 아직 없습니다.
- **시험 배치 지우기**: `Assets/_Game/Scripts/Dev/PreviewStock.cs`는 2026-12-03 확인용입니다. 플레이어가 직접 수조를 채우게 되면 지웁니다.
