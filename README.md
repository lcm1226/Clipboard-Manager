# Clipboard Manager

Windows 10/11용 저자원 클립보드 기록 앱입니다. 텍스트와 이미지·파일 기록을 분리해 각각 최대 20개까지 보관하며, 기록 내용은 현재 Windows 사용자 전용 DPAPI 암호문으로 로컬에 저장합니다.

## 주요 기능

- Windows 클립보드 변경 이벤트 기반 감시
- 텍스트, 이미지, 파일·폴더 목록 지원
- 중복 기록을 생성하지 않고 기존 항목을 맨 위로 이동
- 최대 8개 항목 고정 및 최신 고정 순 정렬
- 좌·우 화면 고정, 항상 위·일반·항상 아래 모드
- 시스템 트레이 상주 및 Windows 시작 시 실행 옵션
- 클라우드나 외부 서버로 데이터를 전송하지 않는 로컬 전용 구조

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

## 자체 포함 단일 EXE 게시

```powershell
dotnet publish .\src\ClipboardManager\ClipboardManager.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false
```

게시된 실행 파일은 `publish\win-x64\ClipboardManager.exe`입니다. 사용자 기록과 설정은 저장소가 아니라 `%LocalAppData%\ClipboardManager`에 저장됩니다.
