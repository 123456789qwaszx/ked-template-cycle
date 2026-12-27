# KED Cycle · 사흘의 책갈피

Unity 6000.3.16f1 프로젝트입니다. 공통 패키지 네 저장소는 같은 부모 폴더에 둡니다. 공통 실행 패키지는 로컬 `com.ked.presentation@0.1.0`의 R03 구현(6b2d16fb)을 사용합니다.

- 끝까지 진행하려면 Launcher에서 Cycle 견본으로 작품을 생성한 뒤 게임 홈에서 처음부터를 선택합니다. 사흘 동안 도서관과 카페를 방문합니다. 도서관에서 두 번 긍정적으로 답하면 저녁 편지를 받고 동행 엔딩으로 갑니다. 첫 만남에서 거절하고 도서관만 방문하면 혼자 엔딩입니다.
- 타이틀과 항구 등은 아래의 개별 프리팹에서 수정합니다. 원화와 음향은 `sample-project/assets`, GUI 리소스는 `Assets/Cycle/UI/Art`에 있습니다.
- `story/project.vnproject.json`을 Director에서 편집합니다. Tools로 `story/staging/`을 합성합니다. 8개 진행 그래프, 11개 대화 입구와 6개 조건부 분기 대본을 사용합니다.
- `bash scripts/setup-local-packages.sh`로 형제 패키지를 확인하고 `python scripts/build-windows.py --check --output Builds/R03`로 소스와 견본을 점검합니다. Windows 빌드는 `--check` 대신 `--unity "Unity.exe의 절대 경로"`를 줍니다. 같은 버전의 패키지를 다시 만들 때는 새 출력 경로를 지정하세요.

## L09-R03-4 자료 검사

- PowerShell 7.5 이상과 Tools의 `../ked-story-tools/artifacts/R03/cli/st.exe`가 필요합니다. 위치를 바꾼 경우 빌드에 `KED_ST_CLI` 환경 변수를 지정하고 검사에는 `-Cli`로 같은 경로를 전달합니다. 검사용 공통 자료는 `../ked-launcher/docs/R03`과 `../ked-launcher/docs/L08`입니다.
- Unity는 Runtime의 `Core/Ked.AssetKeys.dll`을 사용합니다. CycleSmoke도 같은 파일을 직접 참조합니다. 템플릿에 DLL을 추가하지 않습니다.
- `game/template-assets.json`에 고유 화면의 배경 `harbor`와 초상 `seoha/a/01`을 선언합니다. `library`와 `cafe`는 일정의 방문 장소이며 해당 장면의 배경은 Yarn에서 참조합니다. UI 스킨과 편집기 견본 이미지는 기존 UI 명세에 둡니다.
- 소리는 `bgm tide`, `sfx page`처럼 종류 루트와 확장자를 제외한 키로 작성합니다. 이모지 정의는 리그 기본 그림과 sprite 트랙의 모든 프레임을 검사합니다.
- 설치 패키지 생성 후 `pwsh -NoProfile -File scripts/Test-R03Cycle.ps1 -Template Builds/R03/templates/ked-template-cycle/0.7.2/template`으로 실제 CLI 재합성, 두 재료의 사용처, 손상·복구와 검사용 콘텐츠 ZIP을 검사합니다. 설치용 ZIP과 검사용 콘텐츠 ZIP의 용도는 [완료 보고서](docs/L09-R03-4-REPORT.ko.md)에 정리했습니다.

## 구조

- `Assets/Cycle/Runtime/CycleFlow.cs`가 하루와 회차를 관리한다. T02-01 일정표 9행을 `sample-project/game/cycle/schedule.json`으로 옮겼다. 마지막 날은 생성자에서 3으로 설정한다.
- 회차당 `CycleSession` 하나에 실제 PlaybackUnit과 선택 UI, 저장 구현을 전달한다. 자유 시간에는 `Begin("library")` 또는 `Begin("cafe")`를, 자동 시간에는 `Begin()`을 호출한다. 시나리오의 첫 챕터를 자동으로 열지 않는다.
- `SceneRunner`가 최종 장면을 확정하면 상태를 보관한다. 메인 스레드에서 `Poll()`을 호출해 드라이버 종료 후 한 번만 진행시킨다. Committed이면 다음 시간대 또는 엔딩을 표시한다. Interrupted이면 실패 또는 중지로 처리한다. 취소하려면 ExitAsync 완료 후 Poll까지 호출한다.
- 미리보기에는 게임 진행용 세션을 연결하지 않는다. `CyclePreview`가 저장소 없이 같은 무대를 사용한다. 기존 회차로 복귀할 때는 활성 저장을 다시 읽는다.

## 일정 저장과 복원

저장할 때는 `CycleSession` 생성자에 같은 런타임의 `Unit`과 `Memory`, 선택 화면, 게임 전용 `ILocalSaveStore`, 콘텐츠 버전과 초 단위 시계를 전달한다. 기존에 `IScenePersistence`만 전달하는 생성자는 외부 저장 구현을 사용하는 시험용 경로이며 `Slots`와 `AutoResume`은 생성하지 않는다.

- 새 세션에서 `Resume()`을 호출해 활성 회차를 연다. 반환값이 거짓이면 새 게임을 시작할 수 있다. 이벤트 진행 중이면 챕터와 선택 경로, 대사 위치를 복원한다. 이미 완료한 챕터이면 일정 또는 엔딩으로 복귀한다.
- 화면 연결 시 `LineDisplayed`에 `session.AutoResume.Update`를 구독하고 종료할 때 해제한다. 수동 슬롯은 `session.Slots`를 이용한다. 대사 위치가 없는 일정 선택 화면에서는 수동 슬롯을 만들지 않는다.
- `CycleSave.cs`가 날짜, 시간대, 호감도, 완료 이력, 실행 중인 일정 ID와 엔딩을 저장한다. 같은 챕터를 쓰는 일정도 ID로 구별한다. 일정표를 호환되지 않게 바꾸면 콘텐츠 버전도 변경한다.
- 장면이 확정될 때 복사본에 결과를 반영해 진행 데이터와 함께 기록한다. 저장에 성공한 뒤 실행 중인 일정은 `Poll()`이 한 번만 갱신한다. 과거 장면은 그 장면의 진입 상태를 사용한다.

## .NET 8 검증

`dotnet run --project tests/CycleSmoke`

실제 ProgressionContentLoader, ProgressionDriver, SceneRunner, PlaybackUnit을 사용한다. 화면, 선택 입력과 Unity 로그는 대역이다. 일정 조합 시험은 저장 대역을 쓰며, 복원 시험은 임시 폴더에 실제 회차와 슬롯을 기록한다. 세 날의 장소와 답변 조합 64개를 실행해 중복을 제거하고 `expected.json`에 옮긴 원본 엑셀 경로 37개와 비교한다. 경로마다 장소, 이벤트 순서, 변화량, 최종 호감도와 엔딩을 확인한다. 추가로 저장 실패, 선택 도중 취소, 재시도, 중복 소비를 검사한다.

## L08 · Cycle 0.7.2

패키징 도구가 Git에 등록된 `sample-project/`를 Starter와 견본에 함께 사용합니다. 두 재료 모두 작품 명세를 포함하지 않습니다. Launcher가 발급한 `ked-project/2` 작품의 절대 경로로 실행하세요.

```powershell
& $player --project $root --ked-launch studioHome
& $player --project $root --ked-launch previewLine --preview-line line:cy_open_001
```

각 명령은 별도 최초 실행 예입니다. Player는 `game/script/index.json` 순서로 진행 파일을 읽고 `game/cycle/schedule.json`의 ChapterId로 진입합니다. 새 회차는 홈에서 시작합니다. 지원 기능은 studioHome, distributionHome, display, previewLine, seek, stand, replaceText, schedule입니다. 제작용 잠금, 요청, 로그는 `.ked/`에 둡니다. 직접 실행한 미리보기는 저장소를 열지 않고 종료합니다.

공통 견본까지 검사하려면 `dotnet run --project tests/CycleSmoke -c Release -- ../ked-launcher/docs/L08/fixtures/cycle`을 실행하세요.

화면별 Scripts, Prefabs, Presentation, Playback은 `Assets/Cycle/UI/Screens`에 있습니다. `Ked.Samples.UI`는 프리팹 참조를 보존한 프로젝트 내 어셈블리입니다. 화면 검사는 `Tools/KED/Validate UI`에서 실행합니다.

## Cycle 화면 편집

### 타이틀 편집 규칙

**Tools → KED → UI Screens**에서 Title을 검색합니다. **씬 선택**은 RootLayer의 인스턴스로 이동합니다. **프리팹**을 누르면 [CycleTitle.prefab](Assets/Cycle/UI/Screens/Title/Prefabs/CycleTitle.prefab)이 열립니다. 화면 스크립트와 Presentation은 같은 Title 폴더의 Scripts와 Presentation에 있습니다.

- 씬에는 작업용 루트 위치와 활성 상태만 남깁니다. 실행 시 루트 위치가 초기화됩니다. 자식 배치, 글꼴, 색상, 버튼은 원본 프리팹에서 수정합니다.
- 프리팹 모드에서 보이는 견본 이미지는 sample-project에서 임시로 읽습니다. 게임에서 사용되는 이미지는 작품 데이터가 결정합니다.
- 디자인 변경은 프리팹 하나에만 기록되어야 합니다. 프리팹을 저장한 뒤 전체 검사로 화면 연결과 씬 오버라이드를 확인합니다.
- CycleTitle의 버튼은 Inspector 참조로 연결됩니다. 버튼 교체 시 CycleTitle과 CycleButtonLook 참조를 확인합니다. CycleBootstrap은 씬의 KedUIHost를 직접 사용합니다.
- 제목 크기는 Title의 TMP Auto Size Max를 조절합니다. Start, Resume, Load의 위치는 TitleCard 아래에서 각 RectTransform으로 조정합니다.

### 화면별 원본

Unity에서 **Tools → KED → UI Screens**를 열고 화면 키, 오브젝트 이름, 클래스명 또는 역할로 검색합니다. **씬 선택**으로 캔버스 내 위치를 확인하고 **프리팹**으로 개별 화면 원본을 엽니다. 저장·불러오기 페이지도 RecordPanel을 거치지 않고 열 수 있습니다. 검사 전 프리팹을 저장하세요.
**Presentation**은 캔버스에 연결된 에셋을 선택하고 **C#**은 화면 스크립트를 엽니다. **전체 검사**에서 누락이나 중복이 보고되면 화면의 UIViewKey와 KedUIHost의 presentations를 대조하세요. 잘못된 연결은 시작 단계에서 오류로 처리합니다.

`Assets/Cycle/UI/Screens`에서 다음 프리팹을 열어 수정합니다. 화면마다 같은 폴더의 Scripts와 Presentation에 동작과 화면 설정이 있습니다.

| 화면 | 프리팹 | 편집 위치 |
| --- | --- | --- |
| 타이틀 | Title/Prefabs/CycleTitle.prefab | TitleCard, Settings, Quit |
| 항구·일정·활동 | Harbor/Prefabs/CycleHarbor.prefab | Schedule, Scenery/Locations, LibraryCard, CafeCard |
| 엔딩 | Ending/Prefabs/CycleEnding.prefab | Together와 Alone을 하나씩 활성화해 편집 |
| 환경설정 | Settings/Prefabs/CycleSettings.prefab | Speed, Delay, Music, Effects, Display |
| 오류 안내 | Problem/Prefabs/CycleProblem.prefab | Reason, Retry, Close |

`Assets/Cycle/Scenes/Cycle.unity`의 KedUICanvas가 화면과 Presentation을 등록합니다. 배치와 이미지 수정은 개별 프리팹에서 합니다. 프리팹 모드에서는 sample-project의 항구 배경과 인물을 임시로 표시합니다. 이미지가 프리팹에 저장되지는 않습니다. 게임에서는 현재 작품 폴더의 이미지를 불러옵니다. 핀은 배경과 함께 확대되고 하단 카드는 고정됩니다. 날짜, 이어하기 가능 여부, 설정값, 오류 문구는 게임 상태를 따릅니다.

CycleButtonLook의 기본 이미지는 같은 오브젝트의 Image에, 포커스와 상태별 스프라이트는 컴포넌트에 지정합니다. 수정 후 `Tools/KED/Validate UI`로 연결을 검사합니다.


- 대사창과 선택지는 `Assets/Cycle/UI/Screens/Play/Prefabs/PlayScreen.prefab`의 DialogueFrame과 OptionsRoot에서 편집합니다. 작품의 대화 설정과 와이드 화면용 Presentation은 실행 시 적용됩니다.
- 같은 프리팹에서 Evening을 잠시 켜면 편지 배치와 버튼을 편집할 수 있습니다. 저장 전 Evening은 다시 끕니다. 편지 본문과 표시 글자 수는 재생 중 대사에서 가져옵니다.
- 선택지의 기본 이미지는 KedOptionItem 프리팹의 Image에서, 선택 및 비활성 이미지는 CustomOptionItem에서 정합니다.
- 메뉴, 백로그, 확인창, 알림창, 기록 화면은 각 화면의 Prefabs 폴더에서 수정합니다. 버튼의 상태별 이미지는 KedButton, 슬롯의 채움 및 오류 이미지는 SaveSlotCard에서 지정합니다.
- CycleHeading이 붙은 제목은 실행 시 KedUIHost의 명조 글꼴을 사용합니다. 프리팹 글꼴을 유지하려면 해당 컴포넌트를 끕니다.

## 화면 폴더와 참조 규칙

`Assets/Cycle/UI/Screens/<기능>`에서 한 화면에 필요한 파일을 찾습니다.

- `Scripts/<클래스>.cs`와 `Prefabs/<클래스>.prefab`의 이름을 맞춥니다. 화면 키는 `UIViewKey`에 선언하고 같은 기능의 `Presentation/<화면 키>Presentation.asset`을 씬의 KedUIHost에 한 번 등록합니다.
- 이름으로 찾는 고정 요소는 Refs에 선언합니다. Inspector로 연결하는 복합 컨트롤은 해당 화면 안의 자식으로 둡니다. 여러 화면이 쓰는 위젯은 `UI/Common/Scripts`에서 관리합니다.
- 화면 전환은 `UI/Runtime/Flow`, 씬 연결은 `UI/Runtime/KedUIHost.cs`, 편집 도구는 `UI/Editor`에 있습니다.
- 씬에 화면을 펼쳐 두고 자식의 변경만 해당 프리팹에 Apply합니다. 중첩 페이지는 페이지 원본에 적용합니다. 작업용 루트 위치와 활성 상태는 씬에 남겨 둡니다.
- 저장 후 **Tools → KED → Validate UI**로 검사합니다. Unity를 열기 전에는 `python scripts/verify-ui.py`로 저장된 연결을 확인할 수 있습니다.

배포 시 글꼴 라이선스를 수집하는 경로는 `Assets/KedUI/Common/Fonts`와 `Assets/Game/Fonts`로 유지합니다. 게임 진행 코드는 `Assets/Cycle/Runtime`에 있습니다.
