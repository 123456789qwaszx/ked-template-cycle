# L09-R03-4 · ked-template-cycle 2차 검증 결과

2026-12-27 · `dev` · 기준 `7752d94` · 시작 시 추적·미추적 변경 없음. Windows x64, Unity 6000.3.16f1, Python 3.12.14, PowerShell 7.6.9, CycleSmoke net8.0, Tools CLI .NET 10을 사용했다. 입력은 사흘의 책갈피 Starter·견본과 R03 keys.json, L08 cycle 사본이다.

구현 커밋은 `4f445f802e6abf9906beacf2a6187dd0229742ca` · `feat(cycle): resolve R03 landscape keys and verify template and script dependencies`이다. 보고서 커밋은 `docs(cycle): record R03 package checks and Launcher handoff`이며 `git log -1 --format="%H %s" -- docs/L09-R03-4-REPORT.ko.md`로 조회한다. 새 브랜치, 푸시, 릴리스, 버전 변경은 없다.

공통 DLL SHA-256은 `DDDF8B7461A3942EADA58F76D7F54BA0BA4B3AD30D648BF899905B12FFE33D38`이다. Tools 전달본, Runtime Core, 설치 ZIP의 Player Managed 폴더가 일치한다. Unity에는 Runtime 패키지의 DLL만 사용했다. ZIP 안에서도 한 개다. 로컬 com.ked.presentation 0.1.0의 HEAD는 4bbda59d이다. CI 고정 커밋 6b2d16fb와의 차이는 인계 보고서뿐이다.

|항목|명령 및 입력|기대 결과|실제 결과와 근거|판정|
|---|---|---|---|---|
|기존 빌드와 테스트|CycleSmoke Release, L08 cycle 임시 사본과 실제 견본|일정·저장 규칙 유지|각각 8챕터, 일정 9/9, 각 행 누락 거부 9/9, 복구. 36줄, 조건 분기 6개, 37경로 일치(동행 12, 혼자 25). 슬롯, 저장 실패·재시도, 미리보기 전후 저장 바이트 동일|통과|
|공통 검사|Test-R03.ps1에 Runtime과 Tools DLL 각각 지정, Test-L08.ps1|키 규격과 기존 계약 유지|두 번 모두 valid=8 invalid=10 collisions=3 tasks=10, PASS L08-4C|통과|
|패키지|build-windows.py --check, 공통 template_bundle.py, Test-CyclePackage.ps1|소스와 실제 Player 정상|UI 연결 15개, GUID 492개. Unity 종료 0. ZIP 해제 후 310개 파일 지문 대조. Starter·견본 각각 제작 및 배포 홈, 잘못된 배포 요청 거부. CLI 17, 화면 9, 재사용 거부와 손상 4건 복구|통과|
|해당 저장소 작업 조건|Test-R03Cycle.ps1, 실제 st.exe compose·assets|두 재료 재합성 일치, 사용자 프로젝트와 지문 대조|각각 8장면 36줄. 배경 8회, 소리 11회, 초상 4회, 고유 참조 합산 중복 제거 6파일. st-assets/3 fingerprint `b657a517e580ae706a5ecb935220b3c77922cdfc0db591a848994956fcb21193`|통과|
|오류와 복구|지문 0, 합성 변경, 다른 프로젝트 ID, 선언 누락·빈 배열·중복·다른 템플릿, 자료 누락과 충돌|잘못된 검사를 성공 처리하지 않음|각 입력 거부. harbor, 기본 red/heart, 프레임 한글/heart 각각 제거 시 차단. Mina/a/1.png와 01.png 충돌 거부. 구형 audio/summer는 실제 CLI가 cy_open_001에서 거부. 복구 후 정상|통과|
|실제 연동 및 ZIP|공통 8개 경로와 전환 프레임을 추가한 임시 사본. 모든 대본에서 harbor 제거|두 room을 구분하고 화면 전용 harbor 유지|실제 합성 후 `school/room`과 `night/room`, `summer`, `se/bell`, `mina/a/01`, 팝업과 전투/flash 확인. 15개 참조 파일을 원래 철자로 ZIP에 담아 해제·해시 대조. UI 전용 스킨은 선언에서 제외|통과|
|실물 게임|검수용 Windows Player, 배포 모드, 해제한 시험 콘텐츠|1~3일차, 이벤트 복귀, 저장 후 재개|KED_R03_ASSETS로 두 배경, 두 오디오, 팝업, 컷인, 1과 01 동일 초상, 서로 다른 이모지 로드 확인. 5경로 모두 day=1,2,3 free 진입. 슬롯 복원 후 편지 미리보기에서 같은 회차 day=1 slot=free event=meet rapport=0 line=cy_meet_004 복귀. 동행·혼자·혼자·동행·혼자 완주, 화면 8장, 종료 0|통과|
|일반 Player|설치 ZIP을 별도 위치에 해제해 실행|누락·중복 거부와 복구|harbor 누락 및 seoha/a/1.png와 01.png 충돌 각각 종료 2. 충돌 두 경로가 인덱스 로그에 남았다. Harbor.PNG와 1.PNG만 둔 복구본은 distributionHome 정상. 배경 교체 사본 재시작 후 모의 Studio와 실제 Player의 미리보기, 본문 교체, seek, stand 성공. 원본 ZIP 지문 불변|통과|
|제품 전체|Launcher·Workbench·Assets·Template Editor 실물 연결|설치, 미사용 판정, 교체 및 최종 게임 ZIP|3차에서 수행할 범위. 이번 검사는 실제 CLI·Player, 모의 Studio 제어, 별도 검사용 콘텐츠 ZIP을 사용했다. UI에서의 교체, 미사용 표시, 실제 스피커 출력, 이모지 애니메이션의 프레임별 화면 비교는 미실행|미실행|

## 변경 및 인계

- `Assets/Cycle/UI/Common/Scripts/CycleLandscape.cs`, `Assets/Cycle/UI/Editor/CycleLandscapePreview.cs`, `Assets/Game/Bootstrap/CycleBootstrap.Project.cs`에서 종류별 키와 Runtime 실경로 조회를 사용한다. `CycleBootstrap.Capture.cs`는 별도 검수 빌드에서만 자료와 날짜를 검사한다.
- `sample-project/game/template-assets.json`은 ked-template-assets/1, ked-template-cycle, Background `harbor`, Portrait `seoha/a/01`이다. 두 재료에서 SHA-256은 `768e0d3f112b2cda75c98a2905ed25145880ed4b88937ee84ae4e78716496f78`이다. 장소 library와 cafe는 일정 선택값이다. 이 배경은 대본이 참조한다. UI·편집기 전용 파일은 기존 UI 명세를 사용한다.
- `sample-project/story/staging/` 8개와 .composed.json, `game/script/` Yarn 8개를 실제 합성 결과로 갱신했다. bgm tide 8건, sfx page 3건이다. 기존 L08 산출물은 보존했다. `tests/CycleSmoke/CycleSmoke.csproj`, `scripts/setup-local-packages.sh`, `scripts/build-windows.py`, `scripts/CycleAssets.ps1`, `scripts/Test-R03Cycle.ps1`, README를 갱신했다. 공통 자료와 다른 저장소는 수정하지 않았다.
- Launcher 설치 입력은 `Builds/R03/templates/ked-template-cycle/0.7.2/ked-template-cycle-v0.7.2-win-x64.zip`이다. 78,181,493바이트, SHA-256 `969f706645c8e7f33db9c27c9336f66b7948a648de531c5f115297925eaa5357`. 같은 폴더에 release.json, ked-template.sha256, template/이 있다. 고정할 매니페스트 지문은 `6d6c270760ff1c60f41d6ce9a9043e5ee3d7352110a1a41e8f31227888bbb0de`이다. 기존 L08도 0.7.2이므로 지문을 구분한다.
- Launcher와 Assets는 확정 대본, 고유 선언, 정의에서 얻은 자료를 합친다. `emojis[].rigs[].sprite`와 `emojis[].clips[].tracks[]` 중 channel이 sprite인 모든 `keys[].s`를 포함한다. 개별 character·pose는 초상 파일을 확정하지 않는다. `Builds/R03/final/sample-project`는 대본에서 harbor를 사용하지 않는 실물 시험 프로젝트다. `extended.json`의 지문은 `fbdafa4dc95385e68ef11659cf5ed39ca3a57e90ade88d98f83389d948d7427b`이다. 사본을 옮기면 실제 경로와 ID로 st assets를 다시 호출한다.
- `Builds/R03/final/Content.zip`은 검사용 콘텐츠만 담았다. SHA-256 `f5a3d813dc32f0b22283a56a93aa2307bd860b7f572aa1526d722f108cd1b3b6`. 이 사본은 일반 Player에서 검사했다. 검수용 5경로는 동일한 대본 지문의 `Builds/R03/integrated/Content.zip`을 사용했다. SHA-256 `86de6b0f1ffd0ae5e1b2ea18b5c5c0e9baf57d46767630b2793f53555ff8b9fb`. 생성마다 프로젝트 ID가 다르다. 두 ZIP 모두 Launcher가 제작하는 KedStart 포함 감상용 ZIP과 구별한다.
- 증거는 `Builds/R03/qa/ked-template-cycle/0.7.2-20261227-105652/`, `qa/extracted/route.log`, `qa/release-0f548ff4/`, `Builds/R03/final/`에 있다. Git 제외 대상이다. PlayerPrefs 초기화 실패는 관찰하지 않았다. CLI의 st.txt 위치 등록 권한 경고는 직접 경로로 실행해 분리했다. NU1900은 NuGet 취약성 정보 조회 경고다. 기존 seek의 g10_bob 건너뛰기 경고가 남아 있다. 그림 충돌 시 전체 인덱스가 무효화되어 마지막 거부 메시지는 먼저 검사한 harbor를 가리킬 수 있다. 원인은 앞선 인덱스 로그의 충돌 경로로 확인한다.

## 재현

저장소 루트에서 실행한다. Unity가 사용자 파일을 다시 저장하지 않도록 이번 빌드는 `Builds/R03src/`에 Cycle 소스와 로컬 패키지를 복사하고 공통 패키징 스크립트를 사용했다. 아래는 같은 스크립트를 부르는 저장소 명령이다. 기존 판을 보존하기 위해 새 출력 폴더를 지정한다.

```powershell
$cli = '../ked-story-tools/artifacts/R03/cli'
pwsh -NoProfile -File ../ked-launcher/docs/R03/Test-R03.ps1 -Dll "$cli/Ked.AssetKeys.dll"
pwsh -NoProfile -File ../ked-launcher/docs/L08/Test-L08.ps1
dotnet run --project tests/CycleSmoke -c Release -- ../ked-launcher/docs/L08/fixtures/cycle
python scripts/build-windows.py --check
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.16f1/Editor/Unity.exe'
python scripts/build-windows.py --unity $unity --output Builds/R03-recheck
$template = 'Builds/R03-recheck/templates/ked-template-cycle/0.7.2/template'
pwsh -NoProfile -File scripts/Test-CyclePackage.ps1 -Template $template
pwsh -NoProfile -File scripts/Test-R03Cycle.ps1 -Template $template -Output Builds/R03-recheck/cases
```

별도 QA 빌드는 위와 동일한 소스에서 다음 명령으로 실행한다. 이미 열린 Unity 프로젝트는 닫고 빈 대상 경로를 사용한다.

```powershell
$env:KED_BUILD_STAGE = (New-Item -ItemType Directory Builds/R03-recheck/probe).FullName
$env:KED_CAPTURE_TEST = '1'
& $unity -batchmode -quit -buildTarget Win64 -projectPath "$PWD" -executeMethod PlayerPackager.BuildTemplate -logFile "$PWD/Builds/R03-recheck/qa-build.log" | Out-Null
$env:KED_CYCLE_R03 = '1'
$env:KED_CAPTURE_ROOT = (New-Item -ItemType Directory Builds/R03-recheck/screens).FullName
& "$env:KED_BUILD_STAGE/KedPlayer.exe" --project "$PWD/Builds/R03-recheck/cases/압축 해제" --ked-launch distributionHome -logFile "$env:KED_CAPTURE_ROOT/route.log" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 | Out-Null
Get-Content "$env:KED_CAPTURE_ROOT/passed.txt"
```
