# 에셋 현황

게임에 들어간 파이프라인 에셋과 단계별 통과 결과입니다. 기준과 표기는 [파이프라인](ASSET_PIPELINE.md#통과-기준)을 따릅니다.

- 결과: PASS 통과 · WARN 고칠 점 있음 · FAIL 막힘 · N/A 해당 없음 · 미확인
- 라이선스는 [라이선스 확인](LICENSE_REPORT.md)을 따릅니다. 표의 FAIL은 상업 출시 기준이고, 시제품에서는 그대로 씁니다.

에셋을 새로 넣거나 고치면 이 표를 함께 고칩니다(2026-12-03 기준).

| 에셋 | 종류 | 삼각형 | 1 이미지 | 2 3D | 2.5 정리 | 3 리깅 | 4 동작 | 5 내보내기·게임 | 라이선스 |
|---|---|---|---|---|---|---|---|---|---|
| `fish_clownfish` **기준 에셋** | A 물고기 | 2000 | PASS | PASS | PASS (리토폴로지는 지느러미를 지워서 면 줄이기만) | PASS (척추 사슬 7개, 지느러미 뼈 4개에 정점 없음) | PASS (절차형 `swim`·`hover`, 이음매 0) | PASS | PASS |
| `player` (여름 포니테일) | A 캐릭터 | 5738 | PASS | PASS | PASS (리토폴로지 + 노멀맵) | WARN: 팔을 들면 멜빵 앞판이 딸려 올라감 | WARN: `walk` 발끝 끌림·바닥 3% 파고듦, `idle`·`wave` 깨끗 | PASS | **FAIL**: 동작 3개가 UniMate(비상업) |
| `player_male` (2026-12-03 사용자 그림 `player_male_v4`) | A 캐릭터 | 5426 | PASS | PASS (시드 3) | PASS (`floor=1`, 리토폴로지 + 노멀맵) | PASS (UniRig 기본 시드, 뼈 22개, 이름표 자동. 포즈 테스트 4종 깨끗) | PASS (Blender 스크립트 `walk`·`run`·`idle`, 팔 내린 기본 자세, 이음매 0, 파고듦 0%, 손 겹침 0) | PASS | PASS |
| `tank_round_*`, `tank_stone_*` (6종) | D 수조 | 2634~2998 | PASS | PASS | PASS (리토폴로지 + 노멀맵) | N/A | N/A | PASS | PASS |
| `prop_plant`, `prop_bench`, `prop_sconce`, `prop_frame`, `prop_stairs`, `prop_table` | D 홀 소품 | 1664, 2766, 822, 1026, 2792, 1500 | PASS | PASS | PASS (리토폴로지 + 노멀맵, 협탁만 면 줄이기: 리토폴로지가 다리를 깨뜨림) | N/A | N/A | PASS | PASS |
| `floor_walnut`, `wall_teal`, `wainscot_walnut` | 텍스처 | | PASS | N/A | N/A | N/A | N/A | PASS | PASS |

## 남은 일

- **여자 캐릭터 동작 교체** (상업 출시 전 필수): `tools/blender_character_motion.py`로 `walk`·`idle`을 다시 만듭니다. 남자 캐릭터는 끝났습니다(2026-12-03).
- **여자 캐릭터 가중치**: 멜빵 앞판에 번진 어깨 가중치를 정리합니다.
- **다음 기준 에셋**: 게(`crawl`), 해파리(`float`), 미역(`sway`), 산호, 수조 장식 건물 순서로 하나씩 만듭니다. 각각 게임에서 확인한 뒤에 같은 종류를 늘립니다.
