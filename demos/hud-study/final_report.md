# 메카 익스트랙션 게임 UI 목업 · 윙 링크

[조작 가능한 목업](index.html) · [대표 4화면](previews/game-ui.png) · [전체 화면 모음](previews/all-screens.png) · [3D 아이템 16종](previews/items.png) · [초기 HUD 4안](previews/overview.png)

`index.html`을 브라우저에서 열면 별도 서버 없이 동작한다. 파일을 옮길 때는 `assets` 폴더와 `hud.js`, `screens.js`, `screens.css`를 함께 옮긴다. Godot의 자동 임포트에서 제외한 디자인 검토용 목업이다. 실제 세이브 및 네트워크와 독립적이며 새로고침이나 **목업 초기화**로 처음 상태로 돌아간다.

## 화면 설계

**05 윙 링크가 기본 시안이다.** 기체 등 뒤의 두 추진날개에서 V자 문양과 사선 방향을 따왔다. 조준점의 양쪽 날개, 탈출 지점의 이중 화살표, 상태창의 두 줄과 메뉴 로고가 같은 형태를 공유한다. 민트색은 현재 선택과 사용 가능한 상태, 황색은 시간과 비용, 붉은색은 위험을 나타낸다. 장비 종류는 색과 관계없이 윤곽만으로 구분할 수 있게 그렸다.

- [탐색](previews/05-field.png) 중에는 AP·보호막·EN을 왼쪽에 쌓고 오른쪽에 탄창과 블레이드·방패·4연장 아이콘을 놓았다. 기체 발밑과 중앙 하단은 이동 경로를 볼 수 있도록 열어 뒀다.
- [위기](previews/05-warning.png)에는 수리 가능 여부를 조준점 아래에 띄운다. [탈출 유도](previews/05-extract.png)에서는 남은 방어 시간이 상단으로 올라간다.
- [가방](previews/bag.png)과 [수색](previews/loot.png)은 중앙의 칸을 공유한다. 왼쪽에는 장착 장비 또는 보급 상자를, 오른쪽에는 선택한 물품의 모델 렌더와 크기·중량·판매 가치를 표시한다. 기본 가방은 5×4칸이다. 2×2칸의 안전 주머니에는 희귀 등급까지만 넣을 수 있다.
- [정비대](previews/hangar.png)에서 코어별 성능 변화와 중량 제한을 확인한다. [창고](previews/stash.png)에서 물품을 골라 판매하거나 [상점](previews/shop.png)에서 구매하면 잔액과 창고가 같이 바뀐다.
- [협동](previews/team.png)에서 분대 구성 예시를 보고 [출격](previews/deploy.png)에서 지역과 수리 키트 수량을 선택한다. [작전 지도](previews/map.png)에서 탈출 지점을 고르면 윙 링크의 목적지가 바뀐다. [작전 메뉴](previews/menu.png)를 거쳐 [정산](previews/result.png)에서 성공과 실패 시 회수할 물품을 비교할 수 있다.
- 전투는 폐허 빌딩숲의 정지 화면 세 장을 사용한다. 4개 지역의 지도는 경로 선택용 개념도다. 협동, 보험, 출격, 정산은 화면 흐름 확인용이며 실제 서버나 게임 규칙 전체를 재현하지 않는다. 정비대의 파일럿은 콘셉트 일러스트로, 코어를 교체할 때 성능과 소지품이 변한다.

| 조작 | 동작 |
| --- | --- |
| 상단 탭 | 원하는 화면으로 바로 이동 |
| 1–5 또는 ← → | 레이드 HUD 비교 |
| ↑ ↓ | 탐색, 위기, 탈출 유도 전환 |
| Tab · C · M | 가방, 현장 수색, 지도 |
| P 또는 Esc | 작전 메뉴 열기 및 닫기. 브라우저 전체 화면에서는 P 권장 |
| 마우스 드래그 · R | 아이템 이동 및 회전. 놓을 수 없는 칸은 붉은색 |
| 마우스 우클릭 | 수색품 담기, 키트 사용, 소지품 내려놓기 |
| T · C | 레이드에서 수리, 수색 화면에서 모두 담기 |
| I | 장착 장비와 대표 전리품 8종 확대 |
| 확대 중 1–8 또는 ← → | 항목 선택. Esc 또는 I로 닫기 |
| H · F | HUD 표시 전환 및 뷰어 전체 화면 전환 |

## 초기 HUD 네 시안

[아머드 코어 VI 전투 화면](https://www.pushsquare.com/guides/armored-core-6-attack-the-watchpoint)은 숫자와 상태 막대의 가독성을 검토하는 데 활용했다. 초기 비교 시안은 각각 정보 밀도와 표시 위치가 다르다.

| 시안 | 살펴볼 점 |
| --- | --- |
| [01 전술 지휘](previews/01-field.png) | 오른쪽 위에서 세 지점의 거리와 마감을 한눈에 비교한다. 고른 경로, 남은 탄수, 현재 장비에 주황색을 쓴다. |
| [02 기체 계기](previews/02-cockpit.png) | 조준점 주변에서 속도와 에너지를 읽는다. 오른쪽 위 원형 표시는 세 탈출구를 비교하기 위한 가상 계기다. |
| [03 파일럿 링크](previews/03-link.png) | 초상화와 기체 상태를 한 덩어리로 묶고, 기술은 주 동작 주위에 배치했다. |
| [04 경량 정찰](previews/04-recon.png) | 가장 가까운 탈출 지점만 남겼다. HUD가 가리는 면적이 작지만 다른 두 곳의 마감은 확인하기 어렵다. |

초기 01 전술 지휘의 [위기](previews/01-warning.png)와 [탈출 유도](previews/01-extract.png) 화면도 비교용으로 남겼다.

## 화면과 레퍼런스

- 배경은 프로젝트의 Godot 4.7.2 AfterRain 복사본에서 시드 1215로 캡처한 0번 맵이다. HUD는 [Hud.cs](../../scripts/Hud.cs), [Raid.cs](../../scripts/Raid.cs), [Data.cs](../../scripts/Data.cs)의 정보 구조와 조작을 기준으로 구성했다. 20분 레이드, 8·14·19분의 호출 마감과 추적대 주기를 반영했다.
- 비교용 시간, 거리, 방위, 기체 상태와 획득품은 화면 설계용 예시다. 기본 빈 슬롯인 Q에는 펄스 방패를 장착했다고 가정했다. LYNX는 임시 호출명이다. 초상화와 3D 아이콘은 이 목업을 위해 새로 만들었다.
- [소녀전선2 전투 화면](https://lutris.net/games/girls-frontline-2-exilium/)과 [장비 화면](https://www.sportskeeda.com/mobile-games/girls-frontline-2-exilium-weapon-attachments-guide)을 참고해 작은 장비를 나란히 비교하고 키와 수치를 구분하는 방식을 검토했다. [건담 배틀 오퍼레이션 2의 거리 눈금](https://bo2.ggame.jp/en/info/?p=144652)과 [퍼니싱 그레이 레이븐의 전투 화면](https://www.bluestacks.com/es/blog/game-guides/punishing-gray-raven/pgr-combat-guide-es.html)은 각각 계기판과 원형 액션 배치의 참고 자료다.
- 1600 × 900 좌표를 바탕으로 16:9 화면에 맞췄다. Edge에서 5개 HUD와 3가지 상태를 교차 전환했고 1920 × 1080 전체 화면에서 새 시안의 각 화면을 캡처했다. 1280 × 720에서 가방 배치를 확인했다. 마우스 드래그와 회전, 안전 주머니 등급 제한, 과적 경고, 키트 사용, 경로 선택, 코어 장착, 구매·판매, 모의 협동과 출격, 양쪽 정산을 조작해 확인했다. 실제 전투 중 동적 가림, 실시간 수치 갱신, 게임패드와 초광폭 화면은 이 목업의 검증 범위 밖이다.

## 모델 제작 및 검수

[장비 Blender 원본](models/modules.blend) · [GLB](models/modules.glb) · [제작 스크립트](models/build.py) · [투명 PNG](assets/items/) · [다각도 검수](models/checks/contact_sheet.png)

1. 기체의 상아색 패널, 짙은 프레임, 금속 트림, 청록 발광을 기준으로 삼았다. 앞면을 50픽셀 안팎으로 축소해도 형태가 다르게 보이는 것이 목표다.
2. 여섯 액션의 상징과 두 획득품을 별도 컬렉션으로 구성했다. 첫 렌더를 검토하고 원색 면적과 광택을 줄였다. 모서리, 금속 테두리, 이음새와 식별선을 정리했다.
3. Blender 5.2.1 LTS에서 Cycles CPU 22샘플, 노이즈 제거, Khronos PBR Neutral, 노출 −0.35로 렌더했다. 조명 네 개와 직교 카메라를 사용했다. 512 × 512 투명 RGBA PNG 8장과 내보내기에 약 34초가 걸렸다.
4. [원본 검사](models/checks/blend.json)와 [재임포트 검사](models/checks/glb.json) 모두 메시 오브젝트 333개, 삼각형 108,512개, 재질 13개다. 여덟 모델을 합친 수치다. 두 검사 모두 경고 0건이다. 정면·후면·양측면·윗면·원근 뷰를 확인했다.
5. 원본은 아이콘 렌더링용으로 제작했다. 뒷면은 단순하고 재질은 색과 반사, 발광으로 표현했다. 별도의 UV 텍스처, 리깅, 실제 크기 보정이나 게임 내 성능 최적화는 포함하지 않았다. 뷰어는 렌더한 PNG를 쓴다.

### 추가 아이템 8종

[추가 Blender 원본](models/cargo.blend) · [GLB](models/cargo.glb) · [추가 모델 생성 코드](models/cargo.py) · [다각도 검수](models/checks/cargo/contact_sheet.png)

센서 렌즈, 회로 기판, 구동 모터, 구시대 금괴, 센티넬 코어 및 기체 코어 3종을 같은 조명과 재질 기준으로 렌더했다. 두 번째 묶음은 512 × 512 PNG 8장과 내보내기에 약 61초가 걸렸다. [원본 검사](models/checks/cargo-blend.json) 및 [GLB 재임포트 검사](models/checks/cargo-glb.json)에서 메시 오브젝트 336개, 삼각형 104,836개, 경고 0건을 확인했다.

다시 만들 때는 이 폴더에서 아래 명령을 실행한다. 첫 줄은 기존 장비 묶음, 두 번째는 추가 아이템 묶음이다. 같은 이름의 모델과 PNG가 갱신된다.

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe' --background --factory-startup --python-exit-code 1 --python ./models/build.py
& 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe' --background --factory-startup --python-exit-code 1 --python ./models/build.py -- --cargo
```

## 파일럿 일러스트

[파일럿 초상화](assets/pilot.png)는 내장 ImageGen으로 제작했다. 사용한 프롬프트는 아래와 같다.

> Use case: illustration-story. One original AAA Korean anime SF action RPG pilot portrait asset for a small in-game HUD. Square image, extreme close-up of ONE adult female mecha pilot age 24. Pale silver-lilac hair, razor sharp straight bangs broken into strands, two high side ponytails swept backward, intense, luminous cyan-teal eyes with foreshortened far eye, calm determined gaze to screen RIGHT, head turned slightly to the right, seen at three-quarter angle. White ceramic and graphite ear-mounted communications headset on her visible left ear with an angular swept fin, small vivid safety-orange technical markings and a teal indicator. A little of her high armored dark navy and white pilot collar at the bottom. Portrait fills the entire canvas edge to edge, tight framing from hair to chin, eyes near the center and both eyes clearly visible. Delicate confident dark ink contours, angular precise cel shading, graphic violet shadow shapes, brilliant ivory rim light, a few fine flyaway hairs, readable value contrast even as a tiny thumbnail. Flat burnt orange background with no detail peeking past the hair. Cool, mature, striking. Pure 2D anime game key art, no lettering, no text, no interface, no symbols, no watermark, no frame, no gradient wash over the face, no eyewear, no other characters, no hands.

[격납고 일러스트](assets/hangar.png)는 위 초상화를 참조해 내장 ImageGen으로 새로 제작했다. 사용한 프롬프트는 아래와 같다.

> Using this portrait only as the character identity reference, draw a new full-body wide 16:9 key visual, NO text, NO UI. Centered full-body shot in a dark maintenance hangar for a high-end Korean anime SF extraction game. A single adult female pilot age 24, recognizably the same silver-lilac straight bangs with high twin tails, cyan eyes and white angular ear equipment, standing on a small circular service pad, alert and composed in a relaxed asymmetric rest pose, one foot forward, facing mostly forward and her head tilted slightly to camera right. Her whole body including both feet and both mechanical wing tips must be visible, entirely in the middle 36 percent of the scene width. Her topmost antenna starts at 12% down the image and her soles are at 88% down the image. Tall elegant anatomically correct build. Full coverage fitted high-neck graphite technical flight suit, armored large articulated ivory and gunmetal mecha pauldrons, gauntlets, thick greaves, gold micro fasteners, thin mint emissions, small muted orange warning paint stripes. A pair of striking symmetric oversized vectored mechanical thruster wings attached to her back rise in a V flanking her head like tall tapered fins, with vertical mint luminous strips. Both hands empty. High-end 3D cel-shaded anime game render, clean precision linework, exquisite detailed bevel highlights and controlled two-tone graphic shadows, cinematic soft warm white key and cyan rim lights. Dramatic dark cool steel aircraft repair bay background visible through moody industrial haze with silhouetted maintenance gantries, faint mint-white light bars, recessed pad lights, subtle reflections in dark metal floor. Leave the entire left and right thirds very dark, low detail, no other figures or busy light fixtures there, for separate menu overlays later. Luxurious restrained cinematic atmosphere. Edge-to-edge landscape image. No graphics, no lettering, no logos, no interface, no panels, no border, no vignettes of faces.
