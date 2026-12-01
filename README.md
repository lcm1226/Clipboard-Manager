# Clipboard Manager

Windows 10/11용 클립보드 기록 앱입니다. 텍스트와 이미지·파일은 탭으로 나뉘며, 두 탭을 합친 보관 한도는 설정에서 20, 30, 50, 100개 중 선택할 수 있습니다. 기록과 이미지 파일은 현재 Windows 사용자 전용 DPAPI로 암호화해 로컬에 저장합니다.

## 주요 기능

- Windows 클립보드 변경 이벤트 기반 감시
- 텍스트, 이미지, 파일·폴더 목록 지원
- 중복 기록을 생성하지 않고 기존 항목을 맨 위로 이동
- 전체 한도 안에서 항목 고정. 고정·일반 구역 안에서 드래그로 순서를 바꾸고 재시작 후에도 순서 유지
- 고정·일반 항목 사이의 구분선. 구역을 바꾸려면 핀 버튼 사용
- 설정에서 텍스트와 이미지·파일의 열 수를 각각 1~4열로 선택. 기본값은 텍스트 1열, 이미지·파일 2열
- 좁은 카드에 다 담기지 않는 텍스트와 파일명은 공백 한 칸과 세 점으로 줄여 표시
- 헤더의 돋보기 또는 앱 안의 `Ctrl+F`로 현재 탭 검색. 텍스트 본문과 파일 경로를 찾으며 `Esc`로 검색 닫기
- 좌·우 화면 고정, 항상 위·일반·항상 아래 모드
- 시스템 트레이 상주 및 Windows 시작 시 실행 옵션
- 클라우드나 외부 서버로 데이터를 전송하지 않는 로컬 전용 구조

새 프로필의 기본 한도는 20개입니다. 이전 프로필은 기존 기록을 수용할 수 있는 가장 작은 한도로 시작합니다. 전체 한도를 초과하면 고정되지 않은 가장 오래된 항목을 제거합니다. 모든 자리가 고정되면 새 항목을 기록할 여유가 생길 때까지 기존 항목을 보존합니다.

검색창에서 아래 방향키를 누르면 첫 결과로 이동하고, Enter를 누르면 항목을 다시 복사합니다. 카드에 포커스가 있으면 방향키로 이동하고 `Ctrl+↑/↓`로 같은 구역 안에서 순서를 바꿀 수 있습니다. 마우스 오른쪽 메뉴에도 순서 변경이 있습니다.

## 개발 환경

- Windows 10/11 x64
- .NET 8 SDK

## 저장소 받기

```powershell
git clone https://github.com/lcm1226/Clipboard-Manager.git
cd Clipboard-Manager
```

이미 clone한 폴더에서 최신 변경을 받을 때는 다음 명령을 실행합니다.

```powershell
git pull
```

## 빌드 및 실행

```powershell
dotnet build .\ClipboardManager.sln -c Release
dotnet run --project .\src\ClipboardManager\ClipboardManager.csproj -c Release
```

## 핵심 테스트

```powershell
dotnet run --project .\tests\ClipboardManager.Tests\ClipboardManager.Tests.csproj -c Release
```

암호화 이전과 WPF 화면, 메모리는 별도 합성 프로필로 검증할 수 있습니다. 첫 실행에 새 경로를 사용하세요. 실제 클립보드 감시는 이 검증에서 꺼져 있습니다.

```powershell
$checks = '.\tests\ClipboardManager.WindowsChecks\ClipboardManager.WindowsChecks.csproj'
$profile = '.\artifacts\synthetic-verification'
dotnet run -c Release --project $checks -- seed $profile
dotnet run -c Release --project $checks -- probe $profile
dotnet run -c Release --project $checks -- render $profile
```

## 자체 포함 단일 EXE 게시

```powershell
dotnet publish .\src\ClipboardManager\ClipboardManager.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false
```

게시된 실행 파일은 `publish\win-x64\ClipboardManager.exe`입니다. 사용자 기록과 설정은 저장소가 아니라 `%LocalAppData%\ClipboardManager`에 저장됩니다.
