# 에셋 도구 라이선스 확인 (2026-12-02)

에셋 제작 도구와 모델 가중치를 상업 출시 기준으로 확인한 결과입니다. 코드와 가중치는 라이선스가 따로라서 각각 봤습니다. 원문은 설치된 파일의 LICENSE와 Hugging Face 모델 카드에서 읽었습니다.

법률 자문은 아닙니다. 출시 전에 한 번 더 확인하세요.

## 결과

| 도구 | 확인한 버전 | 코드 | 가중치 | 쓰는 곳 | 상업 출시 |
|---|---|---|---|---|---|
| TRELLIS.2 (andrakis/TRELLIS.2-stableprojectorz 포크) | 커밋 269b74c (2026-11-27) | MIT (Microsoft) | `microsoft/TRELLIS.2-4B`, `TRELLIS-image-large`: MIT | 이미지 → 3D | **가능** |
| DINOv3 ViT-L/16 (`facebook/dinov3-vitl16-pretrain-lvd1689m`) | | | Meta DINOv3 License: 사용·수정·배포 허용, 비상업 조항 없음 | TRELLIS.2의 이미지 인코더 | **가능** (조건: 가중치를 재배포하면 라이선스 사본을 같이 주기, 무역 규제·군사 용도 금지) |
| BRIA RMBG-2.0 | | | CC BY-NC 4.0 (비상업) | 설치만 되어 있고 꺼 둠 (`TRELLIS_NO_REMBG=1`) | 쓰지 않음 |
| nvdiffrast 0.4.0 | | NVIDIA Source Code License (비상업) | | 설치만 되어 있음. `TRELLIS_UV_RASTERIZER=torch`이면 코드가 불러오지 않음 (`o_voxel/postprocess.py`) | 쓰지 않음 |
| cumesh, flex_gemm, utils3d, o-voxel(eigen 포함) | | MIT (eigen은 MPL-2.0) | | TRELLIS.2 메시 처리 | **가능** |
| UniRig | `/root/ai/UniRig` | MIT | `VAST-AI/UniRig`: MIT (`facebook/opt-350m`은 구조 설정 파일만 받고 가중치는 안 받음) | 자동 리깅 | **가능** |
| UniMate 준비 단계 (`wsl_unimate.sh prep/build`) | `/root/ai/UniMate` | MIT | 쓰지 않음 (`--annotate rule`: 규칙으로 관절 이름표를 붙이고 LLM·모델을 부르지 않음) | 관절 이름표, 정리된 리그 | **가능** |
| UniMate 동작 생성 (`wsl_unimate.sh motion`) | | MIT | `Linzhan/UniMate`: **CC BY-NC 4.0 (비상업)**, 텍스트 인코더 `google/flan-t5-base`: Apache-2.0 | 걷기·대기·인사·헤엄 동작 | **불가**: 출력물이 가중치 조건을 따르는지 불분명해서 상업 최종본에는 쓰지 않습니다 |
| Blender 5.3 | | GPL (프로그램 자체) | | 정리·검수·절차형 동작(`blender_fish_swim.py`, `blender_character_motion.py`) | **가능** (만든 결과물에는 GPL이 적용되지 않음) |
| Codex 이미지 생성 (OpenAI) | | | | 콘셉트 이미지, 바닥·벽 텍스처 | **가능**: OpenAI 이용약관상 출력물은 사용자 소유. 이번에 약관 원문을 다시 읽지는 않았으므로 출시 전 재확인 필요 |

## 지킬 것

- TRELLIS 서버는 `tools/trellis_server.ps1`로만 켭니다. 이 스크립트가 비상업 부품(RMBG-2.0, nvdiffrast)을 끄는 환경변수를 넣습니다.
- **UniMate 동작은 시제품과 참고용**입니다. 상업 최종 에셋의 동작은 Blender 스크립트(절차형)나 손으로 잡은 키프레임으로 만듭니다.
  - 물고기: `tools/blender_fish_swim.py`
  - 캐릭터: `tools/blender_character_motion.py`. 2026-12-03부터 UniMate 동작 생성은 쓰지 않습니다. 남자·여자 캐릭터 모두 공용 기본 몸으로 바꿔서 UniMate 동작이 남은 캐릭터는 없습니다([에셋 현황](ASSET_STATUS.md)).
- 설치를 지우거나 바꾸지는 않았습니다. 비상업 부품은 설정으로 꺼 둔 상태입니다.
- 참고 이미지 폴더(`참고이미지`)는 스타일 참고용입니다. 기존 게임의 캐릭터, 건물, 아이콘, 텍스처는 따라 그리지 않습니다([아트 바이블](ART_BIBLE.md)).
