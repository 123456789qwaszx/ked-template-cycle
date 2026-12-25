# L08 저장소별 완료 보고

- 저장소 `ked-template-cycle` / 브랜치 `dev` / 기준 `b8e592f003343ef09606d51c8ba7fbce41ab1455` / 공통 자료 L08-4A~D 1.0 (2026-12-25)
- `a65bbcc`에서 `sample-project/`와 `tests/CycleSmoke/{CycleSmoke.csproj,Program.cs}`를 변경했다. Starter와 견본은 공통 패키징 도구에 따라 같은 재료를 사용한다. 원고와 출력 기록을 `story/`로 옮기고 `game/script/index.json`을 추가했다. 기존 Chapter, Episode, 대사 ID와 연출을 보존했다.
- `683bf60`에서 `Assets/Cycle/Runtime/CycleFlow.cs`, `Assets/Cycle/Scenes/Cycle.unity`, `Assets/Game/Bootstrap/CycleBootstrap.cs`와 부분 클래스 Capture, LivePreview, Presentation, Preview, Project, Request, Script, Studio, `scripts/Test-CyclePackage.ps1`, `README.md`를 변경했다. 이 보고서는 별도 문서 커밋이다. 푸시와 릴리스는 하지 않았다.
- 고정 Story 이름과 선택, `stories/cycle`, `game/story/cycle`, 고정 견본 명세, 자동 복사, `ked-project/1`, `--story`, `--line`, `--trace-line` 경로를 제거했다. `git grep`으로 Assets, scripts, tests, README와 견본을 확인했다. `--target-story`, `--target-id`, `SampleCopy`, `.Story`도 없다. `previewStart`는 패키지 검사에서 미지원 여부를 확인하는 데만 사용한다. Story Tools는 도구 이름이다.

## 검증

Windows x64, Unity 6000.3.16f1, PowerShell 7.6.9, Python 3.12.14, .NET 8 대상, 로컬 com.ked.presentation 0.1.0 (d8ec2101). 명령은 Cycle 루트 기준이다.

| 검증 항목 | 입력·명령 및 환경 | 기대 결과 | 실제 결과와 증거 | 판정 |
|---|---|---|---|---|
| 공통 자료 검사 | `pwsh -NoProfile -File ../ked-launcher/docs/L08/Test-L08.ps1` | 스키마, CLI 17, 화면 9, 견본 4개 | PASS L08-4C, 종료 0 | 통과 |
| 기존 소스 검사 | `python scripts/build-windows.py --check --output Builds/L08` | 로컬 패키지와 두 재료 정상 | 패키지 4개, UI 연결 15개, GUID 492개, source OK | 통과 |
| 기존 빌드와 회귀 테스트 | `dotnet run --project tests/CycleSmoke -c Release --no-restore -- ../ked-launcher/docs/L08/fixtures/cycle` | 실제 대사, 모든 경로, 일정 및 회차 복원 | 입구 11개, 대사 36개, 조건부 분기 6개, 37개 경로 일치(동행 12, 혼자 25). 양쪽 엔딩 미리보기 전후 저장 바이트 동일. 종료 0. NuGet 취약성 정보 조회는 NU1900 경고 | 통과 |
| 담당 저장소의 새 계약 테스트 | 위 명령의 한글·공백 임시 사본에서 파일 역순 생성 | ch_open 시작, 챕터 8개, 일정 9행 | 공통 견본 대사 11개. 두 견본 각각 9/9 참조 확인, 각 행을 개별 손상시킨 18/18 거부, 입력 보존 및 정상본 재판독 | 통과 |
| Windows 빌드 | 아래 빌드 명령으로 ZIP 생성, 해제 후 Starter와 sample-project 각각 실행 | 홈에서 자동 재생 없음, 잘못된 배포 요청은 종료 2 | 첫 실행에서 Awake 시점의 UI 활성 검사 실패. enabled와 activeInHierarchy로 수정 후 재빌드. 두 재료 모두 제작·배포 홈과 잘못된 요청 거부 확인. 배포본 파일 불변, .ked 미생성. ZIP 내부 307개 파일 SHA-256 재대조 | 통과 |
| 최종 Player DLL | 아래 Test-CyclePackage 명령으로 공통 예제의 경로·대사·자료 키를 실물 견본에 맞춰 검사 | Cycle은 previewStart 거부, 저장 영역 분리, 응답 재사용 금지 | 실제 선언과 매니페스트 기능 일치, CLI 17/17, 화면 9/9와 재소비 거부. 제작·배포 저장 경로 분리, 미리보기 경로 없음 | 통과 |
| 손상·실패·복구 | 최종 DLL과 CycleSmoke | 손상 거부, 정상 복구 | 누락 챕터, 중복 줄, 상위 이동, Yarn 누락 각각 거부 및 원본 복원 후 성공. 쓰기 실패 주입, 재시도, 선택 중 취소, 보상 1회, 회차 분기와 재시작 통과 | 통과 |
| 실물 게임 진행 | 동일 소스에 KED_CAPTURE_TEST=1로 별도 Player 빌드 후 공통 패키징 모듈 build, stage, materialize, launch 사용 | 5개 경로 완주와 수동 슬롯 복원, 편지 미리보기 복귀 | `Builds/L08/qa/routes/capture.log`의 KED_QA_RESUME에서 day=1 slot=free event=meet rapport=0 line=cy_meet_004 및 동일 회차 ID 확인. KED_QA_ROUTE 0~4 동행·혼자·혼자·동행·혼자, 편지 날짜 2·없음·없음·3·없음. 종료 0, screens/passed.txt와 화면 8장 | 통과 |
| 제작 통신 | 패키징 도구의 Studio 모의 연결과 실제 Player | 표시, 실시간 본문 수정, UI 값 수락·거절, seek, stand | 두 재료 모두 previewLine, replaceText, 700000·100000µs 읽기 전용 seek와 seoha stand 확인. initialRapport=3 거부. 탐색 중 g10_bob 모션은 런타임이 건너뜀 | 통과, 모션 재현 제한 |
| 다른 제품과 실물 연동 | Launcher, Workbench, KedStart, Template Editor | 설치와 적용, 프로젝트 생성, 최종 감상 ZIP과 재배포 | 실제 앱 간 연동, 배포 ZIP과 시안 대조는 미실행. 설치 패키지와 임시 작품으로 검증한 범위만 기록 | 미실행 |

## 인계 사항

- Launcher 설치 입력은 `Builds/L08/templates/ked-template-cycle/0.7.2/ked-template-cycle-v0.7.2-win-x64.zip`이다. 78,176,475바이트, SHA-256 `fcad473a3e58ac0ad18841c63fc9ec36b68c122ed2f1d96e679b052e72857acd`.
- 작품에 고정할 `template/ked-template.json` 원본 지문은 `82ae0397b357c853d37092517f97d97e0a736e126fc6cd28901ddfd230090453`이다. 같은 디렉터리의 `ked-template.sha256`, `release.json`에서 대조한다. `template/Player/KedPlayer.exe` SHA-256은 `d3db57b9b88a2d8fedd1621461ddd7b29ed18001efd29a93ef9f31d4e8a483cd`이다.
- 버전 0.7.2 유지, minimumLauncher 0.9.0, content/save/editVersion 각 1, ked-template/2, ked-launch/2. 지원 기능은 studioHome, distributionHome, display, previewLine, seek, stand, replaceText, schedule이다. 같은 버전의 과거 설치본과 지문을 구분한다.
- Launcher에서 위 ZIP을 검사한 뒤 두 재료 각각에 새 ID와 실제 지문을 발급한다. studioHome에서 처음부터를 선택하고 도서관에 진입한다. cy_meet_004에서 슬롯 저장·복원 후 cy_letter_001 미리보기를 종료하고 날짜, 일정, 회차를 대조한다. 원고 없이 distributionHome으로도 확인한다. 공통 런타임 담당자는 `line:cy_meet_004` 탐색 시 `<<at in motion seoha g10_bob>>` 미지원 경고를 확인할 수 있다.
- 최종 실행 증거는 `Builds/L08/qa/ked-template-cycle/0.7.2-20261225-160844/`의 build 로그, 두 studioHome.reports.json 및 배포·거부 로그다. 검수용 별도 빌드는 설치용이 아니다. 모든 빌드 결과는 Git 제외 대상이다.
- 기존 사용자 변경 `Assets/KedUI/Common/Fonts/NotoSansKR-Medium SDF.asset`을 보존했다. 빌드는 해당 폰트만 기준 커밋에서 가져온 `Builds/S/` 격리 사본에서 수행했다. Unity가 사본에 기록한 폰트 캐시와 설정은 원본에 반영하지 않았다. 다른 저장소 및 공통 자료는 수정하지 않았다.

재현 시 Unity를 닫고 새 출력 폴더를 사용한다. 아래는 같은 패키징 도구를 호출하는 저장소 진입점과 생성된 패키지 검사 명령이다.

```powershell
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.16f1\Editor\Unity.exe'
python scripts/build-windows.py --unity $unity --output Builds/L08-recheck
pwsh -NoProfile -File scripts/Test-CyclePackage.ps1 -Template Builds/L08/templates/ked-template-cycle/0.7.2/template
```
