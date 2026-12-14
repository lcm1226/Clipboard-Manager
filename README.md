# Clipboard Manager

방금 복사한 내용을 다시 찾고, 자주 쓰는 항목을 화면 가장자리에 고정해 두는 Windows용 클립보드 기록 앱입니다.

## Windows x64 다운로드

**[Clipboard Manager 다운로드 · Windows x64 EXE](https://github.com/lcm1226/Clipboard-Manager/releases/latest/download/ClipboardManager.exe)**

받은 `ClipboardManager.exe`를 실행하세요. .NET 런타임이 포함되어 있어 따로 설치할 필요가 없습니다. [릴리스 목록 및 SHA-256 확인](https://github.com/lcm1226/Clipboard-Manager/releases)에서 변경 사항과 런타임 고지문을 볼 수 있습니다.

- Windows x64에서 실행합니다. 버전·에디션별 지원 범위는 [Microsoft의 .NET 10 Windows 지원 표](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions)를 확인하세요.
- 공개 빌드는 코드 서명되지 않습니다. Windows에서 경고하거나 실행을 차단할 수 있습니다. [Microsoft의 SmartScreen 안내](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation)를 참고하세요. 게시된 SHA-256은 다운로드 파일이 배포본과 일치하는지 확인하는 값이며, 디지털 서명을 대신하지 않습니다.
- 기록은 앱 밖으로 전송하지 않습니다. 기록과 이미지 데이터는 현재 Windows 사용자의 DPAPI로 암호화하며, 설정과 함께 `%LocalAppData%\ClipboardManager`에 저장됩니다. Windows 시작 시 실행은 선택 사항입니다.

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

- Windows x64 (위 Microsoft 지원 표 참조)
- [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)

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
