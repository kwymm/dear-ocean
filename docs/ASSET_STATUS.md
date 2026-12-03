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
| `floor_walnut`, `wall_teal`, `wainscot_walnut` | 텍스처 | | PASS | N/A | N/A | N/A | N/A | PASS | PASS |

## 남은 일

- **여자 캐릭터 동작 교체** (상업 출시 전 필수): `tools/blender_character_motion.py`로 `walk`·`idle`을 다시 만듭니다. 남자 캐릭터는 끝났습니다(2026-12-03).
- **여자 캐릭터 가중치**: 멜빵 앞판에 번진 어깨 가중치를 정리합니다.
- **다음 기준 에셋**: 게(`crawl`), 해파리(`float`), 미역(`sway`), 산호, 수조 장식 건물 순서로 하나씩 만듭니다. 각각 게임에서 확인한 뒤에 같은 종류를 늘립니다.
