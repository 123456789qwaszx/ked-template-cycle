# KED Cycle

Unity 6000.3.16f1 · .NET 8. Git Bash에서 아래 명령으로 개발용 작업 폴더를 준비합니다.

```bash
git clone --branch dev https://github.com/123456789qwaszx/ked-template-cycle.git
cd ked-template-cycle
bash scripts/setup-local-packages.sh
```

세 패키지는 같은 부모 폴더 아래에 둡니다. 스크립트는 새로 복제한 패키지를 지정된 커밋으로 맞춥니다. 기존 체크아웃은 수정하지 않으므로 버전 차이 경고가 뜨면 현재 작업부터 확인하세요. T02-02 ZIP의 패키지 폴더는 당시 버전의 스냅샷입니다. 새로 시작할 때는 별도 빈 폴더를 권장합니다.

로컬 패키지 경로와 잠금 파일은 `python3 ../ked-presentation-runtime/scripts/verify-template.py`로 검사할 수 있습니다.

이 프로젝트는 일정과 Chapter 실행을 검증하는 단계입니다. 아직 플레이 가능한 Unity 씬이나 연출 대본, 전용 UI는 없습니다.

## 구조

- `Assets/Cycle/CycleFlow.cs`가 하루와 회차를 관리한다. T02-01 일정표 9행을 `sample-project/game/cycle/schedule.json`으로 옮겼다. 마지막 날은 생성자에서 3으로 설정한다.
- `sample-project/game/story/cycle`의 8개 진행 그래프는 엑셀의 챕터 대조표로 만든 시험 데이터다. 실제 게임 제작에서는 Story Director에서 내보낸 그래프와 대사를 사용한다. 엑셀 실시간 연결은 없다.
- 회차당 `CycleSession` 하나에 실제 PlaybackUnit과 선택 UI, 저장 구현을 전달한다. 자유 시간에는 `Begin("library")` 또는 `Begin("cafe")`를, 자동 시간에는 `Begin()`을 호출한다. 시나리오의 첫 챕터를 자동으로 열지 않는다.
- `SceneRunner`가 최종 장면을 확정하면 상태를 보관한다. 메인 스레드에서 `Poll()`을 호출해 드라이버 종료 후 한 번만 진행시킨다. Committed이면 다음 시간대 또는 엔딩을 표시한다. Interrupted이면 실패 또는 중지로 처리한다. 취소하려면 ExitAsync 완료 후 Poll까지 호출한다.
- 미리보기에는 게임 진행용 세션을 연결하지 않는다. Unity 화면 및 편집기 연결은 후속 작업이다.

## 일정 저장과 복원

저장할 때는 `CycleSession` 생성자에 같은 런타임의 `Unit`과 `Memory`, 선택 화면, 게임 전용 `ILocalSaveStore`, 콘텐츠 버전과 초 단위 시계를 전달한다. 기존에 `IScenePersistence`만 전달하는 생성자는 외부 저장 구현을 사용하는 시험용 경로이며 `Slots`와 `AutoResume`은 생성하지 않는다.

- 새 세션에서 `Resume()`을 호출해 활성 회차를 연다. 반환값이 거짓이면 새 게임을 시작할 수 있다. 이벤트 진행 중이면 챕터와 선택 경로, 대사 위치를 복원한다. 이미 완료한 챕터이면 일정 또는 엔딩으로 복귀한다.
- 화면 연결 시 `LineDisplayed`에 `session.AutoResume.Update`를 구독하고 종료할 때 해제한다. 수동 슬롯은 `session.Slots`를 이용한다. 대사 위치가 없는 일정 선택 화면에서는 수동 슬롯을 만들지 않는다.
- `CycleSave.cs`가 날짜, 시간대, 호감도, 완료 이력, 실행 중인 일정 ID와 엔딩을 저장한다. 같은 챕터를 쓰는 일정도 ID로 구별한다. 일정표를 호환되지 않게 바꾸면 콘텐츠 버전도 변경한다.
- 장면이 확정될 때 복사본에 결과를 반영해 진행 데이터와 함께 기록한다. 저장에 성공한 뒤 실행 중인 일정은 `Poll()`이 한 번만 갱신한다. 과거 장면은 그 장면의 진입 상태를 사용한다.

## .NET 8 검증

`dotnet run --project tests/CycleSmoke`

실제 ProgressionContentLoader, ProgressionDriver, SceneRunner, PlaybackUnit을 사용한다. 화면, 선택 입력과 Unity 로그는 대역이다. 일정 조합 시험은 저장 대역을 쓰며, 복원 시험은 임시 폴더에 실제 회차와 슬롯을 기록한다. 세 날의 장소와 답변 조합 64개를 실행해 중복을 제거하고 `expected.json`에 옮긴 원본 엑셀 경로 37개와 비교한다. 경로마다 장소, 이벤트 순서, 변화량, 최종 호감도와 엔딩을 확인한다. 추가로 저장 실패, 선택 도중 취소, 재시도, 중복 소비를 검사한다.
