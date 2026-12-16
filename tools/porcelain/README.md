# PORCELAIN 사용 안내

프로젝트 루트에서 Node.js 24, Git, .NET 8, 잠금 파일에 지정된 딥블루 에디터를 사용한다. npm 패키지 설치는 필요 없다. Git 인증은 이 PC의 자격 증명 관리자를 이용한다. 다음 명령이 커밋 ID를 출력하는지 확인한다.

```powershell
git ls-remote --heads https://github.com/kyu9996/porcelain-face.git character-library
./tools/Update-Engine.ps1 -Pinned
dotnet build MechaExtraction.csproj
./tools/Update-Engine.ps1 -Editor
```

## 에디터에서 설치하기

1. 에디터 상단의 **PORCELAIN**을 누른다. 탭이 보이지 않으면 프로젝트 설정의 플러그인에서 PORCELAIN을 켠다. Git 인증 오류가 나면 위 명령으로 로그인한 후 에디터를 다시 연다.
2. 초상화 아래의 **신규** 또는 **업데이트 가능**을 한 명 이상 체크한다. **업데이트만 선택**은 설치된 인물 중 새 버전이 있는 사람만 체크한다. 하단 버튼에서 인원과 용량을 확인하고 적용한다.
3. 임포트가 끝나면 **내 모델 → 3D로 열기**를 누른다. GLB는 새 상속 씬으로 열린다. 원본에서 연 상속 씬은 다음 업데이트의 영향을 받으므로 독립 편집은 아래 사본에서 시작한다.
4. 이후 **목록 새로고침**을 누르면 배포 브랜치의 최신 카탈로그와 WebP 초상화를 가져온다. 목록에 새 인물이 생겨도 프로젝트 코드를 고칠 필요가 없다. 적용 직전에 배포 커밋이 바뀌었으면 새로고침하고 다시 선택한다.

| 표시 | 의미와 작업 |
| --- | --- |
| 신규 | 로컬 원본이 없다. 체크해서 설치한다. |
| 설치 완료 | 파일 해시와 배포 버전이 일치한다. 모델 열기와 복제를 할 수 있다. |
| 업데이트 가능 | 로컬 파일이 설치 기록과 일치하며 배포 버전이 바뀌었다. 체크해서 갱신한다. |
| 로컬 변경 · 보호됨 | 설치 기록을 검증할 수 없거나 원본이 변경됐다. 이유는 상태에 마우스를 올려 확인한다. |

## 독립 편집과 복구

- **수정용 사본 만들기**에서 새 ID를 입력한다. 영문 소문자로 시작하는 2~40자의 소문자, 숫자, 하이픈, 밑줄을 사용한다. 기존 이름과 Windows 예약 이름은 거부된다. **내 모델**에서 로컬 파일을 열거나 오프라인으로 복제할 수도 있다.
- 예를 들어 원본은 `Porcelain/Library/lumi/`, 사본은 `Porcelain/Custom/lumi-custom/`이다. 사본은 해당 버전의 배포 파일 전체(셰이더 포함판은 15개)를 복제하고 `origin.json`에 출처를 기록한다. Godot이 사본 경로에서 새로 임포트한다. 원본 옆에 따로 추가한 파일은 복제 대상에 들지 않는다.
- **내 모델**에서 사본을 3D로 열고 같은 사본 폴더에 `Character.tscn`으로 저장한다. 이후 에디터와 C# 로더가 이 씬을 우선한다. 루트는 Node3D를 사용한다. 전용 재질, 애니메이션, 스크립트와 설정도 사본에 저장하고 원본을 직접 참조하지 않도록 한다.
- 업데이트는 선택한 Library 폴더의 `Character.glb`, `Viewer.html`, `portrait.png`, `face-parts.png`, `fit.json`, `Shaders/`의 배포 파일 10개와 `porcelain.lock.json`만 교체한다. 설치 도구가 다운로드 크기와 SHA-256을 검사한다. 다른 파일과 Custom은 건드리지 않는다. Godot 자체는 임포트 과정에서 파생 텍스처와 캐시를 재생성할 수 있다.
- 보호 상태에서는 해당 폴더 전체를 프로젝트 밖에 백업하고 원래 경로를 비운 뒤 새로고침해서 다시 설치한다. 로컬 변경은 백업에서 새 사본으로 옮긴다. 최신 패키지와 기존 사본을 비교할 때도 다른 이름으로 복제한다. 자동 병합은 없다.
- 비공개 원본 Library는 기본적으로 게임 Git에서 제외했다. 다른 PC에서는 필요한 원본을 다시 설치한다. Custom은 게임 저장소의 버전 관리 대상이므로 비공개 에셋을 포함할 수 있는지 확인한 뒤 사본과 관련 리소스를 함께 관리한다. 현재 Windows 내보내기는 모든 리소스를 포함하므로 빌드 전에 포함할 모델을 확인한다.

## 정비대와 출격 모델

게임은 저장된 파일럿 번호 0, 1, 2를 각각 루미, 베가, 아카네에 연결한다. 정비대 하단의 파일럿 버튼을 누르면 다음 인물로 바뀐다. 세 모델을 한 번에 설치할 때는 새 프로젝트에서 `node tools/porcelain/porcelain.cjs install lumi vega akane`를 사용한다. 다른 인물도 에디터에서 설치할 수 있으며 새 플레이어 슬롯으로 자동 등록되지는 않는다.

게임용 사본 ID는 `lumi-mecha`, `vega-mecha`, `akane-mecha`다. 예를 들어 루미 사본을 만들면 다음 실행부터 `Porcelain/Custom/lumi-mecha/Character.glb`를 사용한다. 게임은 이 GLB의 메시를 기존 관절에 다시 배치하므로 원본의 파츠 이름, 순서, 기준 자세와 좌표계를 유지한다. 개별 상속 씬의 스크립트나 애니메이션을 자동 실행하지 않는다. 원본만 업데이트하면 독립 사본은 이전 모습 그대로 유지된다.

게임용 로더는 얼굴과 헤어 FK를 머리에 유지하고 좌우 팔꿈치·무릎과 정비대 발목에 각 파츠를 연결한다. 역관절·중장·롤러·궤도형은 무릎 아래를 장비 전용 메시로 바꾼다. 기존 등 추진기와 손·어깨 장비도 유지한다. 표정은 배포 GLB의 기본 표정이다. 기존 캐릭터의 표정 셰이더와 웹 뷰어의 표정 투영은 적용하지 않는다.

## 카툰 재질과 업데이트

**목록 새로고침**에서 **셰이더 포함**을 확인한다. 구버전에서 셰이더가 추가되거나 기본 파일 5개가 같고 셰이더 파일만 바뀌면 **셰이더 변경**이 표시된다. 설치 도구는 15개 파일의 경로·크기·SHA-256을 합친 `packageRevision`을 비교하며 한 인물의 전체 패키지를 함께 갱신한다. 기존 5개짜리 원본에 따로 만든 `Shaders/`가 있으면 보호를 위해 갱신을 거부한다.

1. 에디터에서 업데이트 대상을 선택해 적용하거나 `node tools/porcelain/porcelain.cjs update lumi vega akane`를 실행한다. 일부만 설치되어 있으면 해당 ID만 지정한다.
2. PNG와 GLB 임포트가 끝난 뒤 게임을 다시 시작한다. **3D로 열기**는 원본 GLB의 상속 씬을 연다. 이식한 재질은 런타임의 `PorcelainCharacter`와 정비대, 부품 아이콘, 출격 모델에서 확인한다.
3. 독립적으로 수정하려면 사본의 `Shaders/material.json`에서 `hairInk`, `darkInk`, `gloss`, `rim`을 조절하거나 `Shaders/hair-ink.png`를 수정한다. 게임은 선택한 GLB와 같은 폴더의 데이터만 읽는다. 구버전 사본은 기존 재질을 유지한다. 새 셰이더를 쓰려면 새 ID로 복제한 뒤 사본끼리 변경점을 검토해 옮긴다. 수정한 `Character.tscn`의 재질은 단독 로더가 보존한다.

`scripts/PorcelainMaterials.cs`가 재질과 `fit.json`의 눈 위치를 읽고 `scripts/porcelain/`의 Forward+ 셰이더를 인스턴스에 연결한다. 배포 GLB의 정점 색과 장비의 발광 표시를 유지한다. 머리, 코어, 팔, 다리, 등, 손과 어깨 장비 및 확장 모듈은 같은 캐릭터 좌표계에서 단계별 명암과 보조광을 계산한다. 불꽃과 투명 효과는 기존 재질을 유지한다. 헤어 잉크에는 런타임에서 축소용 밉맵을 만든다.

뷰어 전용 정점 속성과 파츠 라벨은 GLB에 모두 들어 있지 않다. 헤어 광택은 두상과 인물별 기준값에서 계산하며, 외곽선은 화면의 깊이·법선·색 차이로 그린다. 가는 장식선과 맞닿은 면에서 선 굵기가 다를 수 있다. 기본 표정은 GLB의 얼굴 그림을 사용한다. 정비대와 출격 화면에는 게임의 톤 매핑과 날씨도 적용된다.

새 인물은 목록 새로고침으로 설치할 수 있다. 별도 팔레트가 없는 인물은 GLB 정점 색을 사용한다. 배포 GLSL 자체도 변경 감지 및 다운로드 대상이다. 새 계산식이나 패스 구조가 생기면 게임용 셰이더와 `Profile`을 별도로 검토하고 이식해야 한다. 게임은 받은 WebGL 코드를 실행하지 않는다.

## C#에서 단독 모델 사용하기

씬에 `PorcelainCharacter` 노드를 추가하고 인스펙터에서 Character Id를 설정한다. 사본은 Use Custom도 켠다. 코드로는 다음과 같이 트리에 추가한다.

```csharp
var pilot = new PorcelainCharacter { CharacterId = "lumi-custom", UseCustom = true };
AddChild(pilot);
// _Ready 이후 pilot.Model과 pilot.Portrait를 사용할 수 있다.
```

원본은 `CharacterId = "lumi", UseCustom = false`로 지정한다. 설치·임포트가 완료된 리소스를 읽으며 게임 실행 중에는 Git과 Node.js가 필요 없다. 사본이 누락되어도 원본으로 바뀌지 않는다. 배포 GLB는 기본 표정과 고정 자세, 헤어 FK 리그를 담고 있다. 전신 동작에는 별도 리깅이 필요하다. 현재 게임의 플레이어와 정비대 동작은 유지한다.

## 공급 도구와 명령줄

[character-library](https://github.com/kyu9996/porcelain-face/tree/character-library)의 `f8714f6950d145513924ae7d425abdf71265a1d2`에서 검토한 `porcelain.cjs`와 `ui.html`을 포함했다. `editor.cjs`가 이 도구의 모듈 API를 호출한다. 새로고침은 데이터만 읽으며 설치 도구 자체는 검토 후 별도로 교체한다. 공급 저장소에 쓰거나 게임 Git에 원격 저장소를 등록하는 단계는 없다.

아래 명령은 각각 독립적인 사용 예다. 웹 UI는 출력된 로컬 주소에서 열고 Ctrl+C로 종료한다. 한 번에 한 관리 화면에서 작업한다.

```powershell
$tool = 'tools/porcelain/porcelain.cjs'
node $tool ui
node $tool list
node $tool install lumi vega
node $tool update lumi
node $tool sync lumi akane
node $tool fork lumi lumi-custom
```

## 재검증

에디터를 닫고 프로젝트 루트에서 실행한다. 모델 검사에는 미리 설치하고 임포트한 ID를 지정한다. 사본까지 검사하려면 마지막 명령의 `lumi` 뒤에 사본 ID를 더한다.

```powershell
node tools/porcelain/check-download.cjs
./tools/Update-Engine.ps1 -Check
dotnet build MechaExtraction.csproj
$runtime = (Get-Content DeepBlueEngine.lock.json -Raw | ConvertFrom-Json).runtime
$editor = ".deepblue/$runtime/bin/godot.windows.editor.x86_64.mono.console.exe"
& $editor --headless --editor --path . -- --check-porcelain
& $editor --headless --path . --script res://tools/porcelain/check-model.gd -- lumi
foreach ($legs in 3,14,15,16,29,30) {
    & $editor --headless --path . --script res://tools/porcelain/check-playable.gd -- --bot "--equip=3:$legs"
    if ($LASTEXITCODE -ne 0) { throw "다리 $legs 검사 실패" }
}
foreach ($parts in '1:1,2:2,3:3','1:10,2:12,3:15','1:11,2:13,3:16','1:27,2:28,3:29') {
    & $editor --headless --path . --script res://tools/porcelain/check-playable.gd -- --bot "--equip=$parts"
    if ($LASTEXITCODE -ne 0) { throw "파츠 $parts 검사 실패" }
}
```

정비대 검사는 파일럿 3명과 하체 6종, 추가로 코어·팔·다리 4가지 조합을 순환한다. 12개 슬롯, 얼굴, 헤어 잉크 텍스처, 몸통과 좌우 팔다리, 교체 장비의 카툰 재질과 외곽선 패스를 확인한다. 자동 조작 전용 세이브를 사용한다.

첫 검증은 임시 프로젝트에서 실제 두 명을 일괄 설치한다. 첫 모델의 `Shaders/hair.frag`에만 주석을 추가해 시험용 이전 패키지를 만들고, 그 한 명만 GitHub 최신본으로 다시 갱신한다. 파일 해시, 다른 캐릭터, 사본, 추가 설정과 씬·애니메이션·스크립트, 중복 사본과 충돌 차단을 검사한다. 에디터 검증은 실제 탭에서 초상화와 선택을 확인하고 로컬 모델을 열며, 런타임 검증은 C# 노드의 모델 경로, 메시와 초상화를 확인한다.

## Viewer.html과 화면 비교

검증용으로만 Node.js가 `playwright`와 `pngjs`를 찾을 수 있어야 한다. Windows에서 Edge와 Vulkan Forward+를 사용한다. Edge가 기본 경로에 없으면 `EDGE_PATH`에 실행 파일을 지정한다. 세 원본을 설치한 뒤 게임을 빌드하고 프로젝트 루트에서 실행한다.

```powershell
node tools/porcelain/capture-viewer.cjs
./tools/porcelain/Capture-Isolated.ps1 -Mode Models
./tools/porcelain/Capture-Isolated.ps1 -Mode Bay
./tools/porcelain/Capture-Isolated.ps1 -Mode Raid
node tools/porcelain/compare.cjs
```

브라우저는 헤드리스로 실행하며 로컬 파일을 요청에 직접 응답해 `Viewer.html?render&shaders=local`을 연다. 게임은 별도의 비활성 Windows 데스크톱에서 `--bot`, 더미 오디오와 별도 AppData를 사용한다. 분리 실행이 실패하면 현재 데스크톱에서 재시도하지 않는다. 입력 장치를 점유하지 않도록 자동 테스트 때 일반 게임 창을 실행하지 않는다.

`.godot/porcelain-compare.html`을 열면 등 파츠를 켠 정면 720×720 전신과 상반신을 나란히 보거나 겹쳐 볼 수 있다. 정비대·출격 캡처도 문서에 포함된다. 비공개 캐릭터가 들어 있으므로 결과는 로컬에만 보관한다. 기본 배경색의 영향을 줄이기 위해 두 이미지 중 어느 한쪽이라도 같은 행의 왼쪽 배경과 채널 차이가 4를 넘는 픽셀에서 RGB 평균 절대 오차를 계산한다.

| f8714f69 기준, 0~255 | 상반신 | 전신 |
| --- | ---: | ---: |
| 루미 | 6.20 | 11.78 |
| 베가 | 9.19 | 13.82 |
| 아카네 | 7.19 | 11.19 |

이 값은 동일한 정면 구도의 단독 모델 비교 결과다. 장비 교체와 애니메이션이 적용된 실제 게임 화면은 별도 캡처로 확인한다.
