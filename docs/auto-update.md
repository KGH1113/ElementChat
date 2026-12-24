# 자동 업데이트

게임을 켤 때 ElementChat가 GitHub의 최신 릴리스를 확인하고, 새 버전이 있으면 받아서 그 실행에서 바로 적용합니다.
UMM 창(Ctrl + F10)의 ElementChat에서 끌 수 있고, 그 아래에 이번 실행의 결과가 나옵니다.

Element와 같은 런처와 업데이터를 씁니다. 소스는 [Element](https://github.com/KGH1113/Element) 저장소의 `Element.Launcher`와
`Element.Updater`이고, 여기에는 이 모드의 이름과 주소만 있습니다(`ElementChat/Updates/ModIdentity.cs`).

## 설치된 폴더

```text
Mods/ElementChat/
  Info.json                  UMM이 켜는 런처
  UpdateSettings.json        자동 업데이트 설정 (없으면 켜짐, 업데이트해도 그대로)
  Runtime/state.json         지금 버전 · 이전 버전 · 실패한 버전
  Runtime/launchers/<v>/     ElementChat.Launcher.dll
  Runtime/versions/<v>/      모드와 업데이터
```

버전마다 폴더가 따로 있어 실행 중인 파일을 덮어쓰지 않습니다. 런처가 없던 0.4 위에 새 zip을 풀면 런처가 옛 DLL을 지웁니다.

## 게임을 켤 때

1. UMM이 런처를 켭니다. 런처는 지난 실행에서 끝까지 켜지지 못한 버전을 실패로 기록하고 이전 버전으로 되돌립니다.
2. 업데이터가 `releases/latest/download/ElementChat.update.json`을 받습니다(5초 제한). 새 버전이면 zip을 받아 크기와
   SHA-256을 확인합니다.
3. 20초 안에 끝나면 그 버전으로 시작합니다. 넘으면 지금 버전으로 시작하고, 마저 받아 다음 실행에 적용합니다.
4. 새 버전이 켜지지 않으면 지우고, 다음 실행부터 이전 버전을 씁니다. 실패한 버전은 다시 받지 않습니다.

- 새 버전이 더 새 ElementKit을 요구하면 받지 않고 Element가 업데이트되기를 기다립니다.
- Element가 방금 GitHub에 닿지 못했으면 다시 묻지 않습니다.
- Element가 없으면 모드 목록에 `[Needs Element]`를 띄우고 아무것도 하지 않습니다. 이때 켜지지 못한 것으로 치면 멀쩡한 새
  버전이 실패로 남습니다.

## 바꾸지 않는 약속

업데이트는 늘 **이전 버전의 런처와 업데이터**가 합니다. 그래서 아래는 바꾸지 않습니다.

- 매니페스트의 이름과 형식(`schemaVersion: 1`), 패키지 이름 `ElementChat-<os>.zip`
- 패키지 안의 `ElementChat/Runtime/versions/<v>/`와 그 `Info.json`의 `AssemblyName`, `EntryMethod`

두 OS의 zip은 내용이 같습니다. 업데이터가 OS 이름이 붙은 파일을 찾기 때문에 두 이름으로 올립니다.

## 확인하기

```bash
./scripts/run.sh update-check            # 모두 (몇 초)
./scripts/run.sh update-check offline    # 이름에 offline이 들어간 것만
```

게임을 켜지 않고, 만든 패키지를 진짜 UnityModManager와 게임이 쓰는 Mono로 여러 번 켜 봅니다. 로컬 서버가 GitHub을 대신합니다.

게임에서 직접 보려면 설치한 폴더의 `Runtime/versions/<v>/.development`를 지우고 `UpdateSettings.json`에
`"Source": "http://127.0.0.1:<port>/releases/"`를 넣습니다. 루프백 HTTP 주소만 받습니다. `./scripts/run.sh install`로 설치한
버전에는 원래 `.development`가 붙어 스스로 업데이트하지 않습니다.

## 릴리스

1. `ElementChat/Info.json`과 `ElementChat/ElementChat.csproj`의 버전을 함께 올립니다.
2. 릴리스 노트를 직접 쓰려면 `docs/releases/<버전>.md`를 만듭니다.
3. main에 커밋하고 푸시한 뒤 실행합니다.

   ```bash
   ./scripts/run.sh release
   ```

테스트와 `update-check`를 통과한 패키지를 초안으로 올리고, 게시할지 묻습니다. 플레이어는 로그인 없이 받으므로 저장소가 공개여야
합니다. 게시한 버전에 문제가 있으면 고쳐서 더 높은 번호로 냅니다. 이미 받은 플레이어는 이전 버전으로 내려가지 않습니다.
