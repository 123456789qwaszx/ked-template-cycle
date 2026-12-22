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
- 미리보기에는 진행 세션을 연결하지 않는다. 실제 Unity 미리보기 분기와 저장 복구는 아직 없다. 현재 실행의 중복 처리는 방지하지만 파일 기록 도중 게임이 종료되면 복구할 수 없다. 후속 작업에서 회차 ID, 이벤트 실행 ID, 날짜, 시간대, 누적 호감도, 완료 이력과 진행 저장을 함께 확정해야 한다.

## .NET 8 검증

`dotnet run --project tests/CycleSmoke`

실제 ProgressionContentLoader, ProgressionDriver, SceneRunner, PlaybackUnit을 사용한다. 화면, 선택 입력, 저장 장치와 Unity 로그는 대역이다. 세 날의 장소와 답변 조합 64개를 실행해 중복을 제거하고 `expected.json`에 옮긴 원본 엑셀 경로 37개와 비교한다. 경로마다 장소, 이벤트 순서, 변화량, 최종 호감도와 엔딩을 확인한다. 추가로 저장 실패, 선택 도중 취소, 재시도, 중복 소비를 검사한다.
