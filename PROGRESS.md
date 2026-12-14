# Progress
## 2026-07-10
- .NET 8 WPF 앱 신규 구성
- 이벤트 기반 텍스트/이미지/파일 수집, 중복 제거 및 카테고리별 20개 제한 구현
- DPAPI 암호화 저장, 트레이, 일시정지, 삭제 구현
- 모니터 선택, 좌/우 앵커, 자유 배치 및 크기/위치 저장 구현
- 핵심 기록 로직 테스트 러너 추가

## 검증
- `dotnet build .\ClipboardManager.sln -c Release`: 경고 0, 오류 0
- 핵심 테스트 7개 통과: 중복 이동, 카테고리 한도, 누락 경로, 삭제
- 실제 텍스트 복사 이벤트 수신 및 DPAPI 암호화 `history.dat` 생성 확인
- 3초 유휴 측정에서 프로세스 누적 CPU 시간 증가 없음
- 앱 프로세스 응답 및 트레이 상주 확인
- 스크린샷은 생성했으나 Windows 샌드박스 ACL 오류로 이미지 직접 판독은 미완료


## 2026-07-11 배포
- self-contained Windows x64 단일 EXE 게시
- 바탕화면과 현재 사용자 시작프로그램 폴더에 동일 EXE 배치
- 단일 인스턴스 보호 추가 및 두 번째 실행 즉시 종료 확인
- 두 배포 파일의 SHA-256 해시 일치 확인


## 2026-07-11 App icon
- Converted the supplied PNG into a 7-size Windows ICO (16-256 px).
- Embedded the icon in the executable and republished the self-contained build.
- Replaced Desktop and Startup executables; verified matching hashes and successful launch.


## 2026-07-11 UI follow-up
- Replaced the font-dependent media tab glyph with a fixed vector image icon.
- Replaced the ambiguous II control with stateful pause/play vector controls and tooltips.
- Moved window and item delete X controls upward by 4 px.
- Added mutually exclusive Top, Normal, and Bottom window-level modes.
- Renamed status to Clipboard monitoring and clarified the monitored formats.
- Build and 7 core tests passed; self-contained Desktop and Startup EXEs redeployed.


## 2026-07-11 Header, focus, and tray follow-up
- Rollback snapshot: backups/20260711-034607 (source, runtime settings, Desktop EXE, Startup EXE).
- Raised window and item delete controls to -6 px.
- Added standard Normal-mode click focus; verified another app can cover it afterward.
- Removed the white non-client edge with WindowChrome; added a black header and a 2 px separator after a 3 px gap.
- System tray now extracts and uses the same embedded application icon as the EXE.
- Build passed with zero warnings/errors; 7/7 core tests passed; deployment hashes match.


## 2026-07-11 Z-order and privacy tooltip follow-up
- Rollback snapshot: backups/20260711-035908.
- Window level modes now call TOPMOST, NOTOPMOST+TOP, and NOTOPMOST+BOTTOM immediately.
- Internal handled child clicks are captured via handledEventsToo and force foreground in Normal mode.
- Verified internal-area click focus and subsequent other-app cover behavior with real mouse input.
- Raised item delete X to -8 px; raised minimize to -5 px and window X to -11 px.
- Expanded monitoring tooltip: local Windows events only, no cloud/external server, DPAPI local encryption, pause guidance for sensitive data.
- Build passed with zero warnings/errors; 7/7 tests passed; Desktop and Startup EXEs redeployed.


## 2026-07-11 Header micro-adjustment
- Raised the window close X by another 2 px (final margin -13 px).
- Removed the previously added 2 px header separator.
- Retained only the 3 px spacing below the 26 px header controls (header row now 29 px).
- Build passed with zero warnings/errors; 7/7 tests passed; Desktop and Startup EXEs redeployed.


## 2026-07-11 Long-text preview and tooltip follow-up
- Rollback snapshot: backups/20260711-041212.
- Removed the apparent black hover stripe by keeping the 26 px hover surface fixed and offsetting only the glyphs.
- Long text preview now uses the first two non-empty lines and appends two spaces plus ellipsis when truncated.
- Replaced the unbounded text tooltip with an auto-sized, max 540x380 tooltip and a max 360 px vertical ScrollViewer.
- Added explicit mouse-wheel forwarding to the tooltip ScrollViewer.
- Added long-preview regression coverage; 8/8 core tests pass and deployment hashes match.


## 2026-07-11 Close-position restoration
- Compared the previous and current close glyph using captured white-pixel bounds.
- Restored the close glyph to the previous visual height and kept the hover surface independent.
- Increased the black header, inner title grid, and hover surface from 26 px to 27 px.
- Preserved bounded long-text tooltip mouse-wheel scrolling.
- Build passed and Desktop/Startup self-contained EXEs were redeployed.


## 2026-07-11 Header optical centering
- Moved the close glyph downward and aligned the minimize glyph to the same optical center.
- Applied a shared vertical correction to status text, settings, minimize, and close glyphs while keeping hover surfaces fixed.
- Kept the black header at 27 px and centered content to balance top and bottom padding.
- Verified a fresh header render where supported; WPF PrintWindow omits custom right-side button templates on this host.
- 8/8 tests pass; Desktop and Startup hashes match; latest app responds.


## 2026-07-11 Header padding and startup cleanup
- Removed the Startup-folder EXE while preserving the user-selected HKCU Run registration.
- Confirmed tray ghost icons are Explorer cache only: one real process, no resource or security impact.
- Optically aligned status, settings, minimize, and close controls to the 27 px header center.
- Final status render measured y=11-24 with exactly 11 px top and 11 px bottom padding.
- Build passed, 8/8 tests passed, Desktop EXE redeployed, latest app responds.

## 2026-08-03 Windows 11 portable package
- Rebuilt the latest source as a self-contained single-file `win-x64` executable for Windows 11.
- Verified a clean Release build with zero warnings/errors and 23/23 core tests passing.
- Packaged only `Clipboard Manager.exe` so the archive can be extracted and run without installing .NET.

## 2026-08-06 GitHub source repository
- Added a repository ignore policy that excludes builds, packaged executables, backups, screenshots, IDE files, and local runtime data.
- Replaced the damaged README with UTF-8 Korean setup, clone, pull, test, and single-file publish instructions.
- Prepared the source, tests, and application icon for the initial private GitHub repository push.

## 2026-12-01 Memory audit and history controls
- Added persistent per-tab, per-section drag ordering, a non-interactive 4 DIP divider, and the shared 20/30/50/100 item limit. Pins have no independent cap. Reducing the limit below the number of pins is rejected. Legacy profiles start with the smallest supported limit that fits their history.
- Moved original PNGs and bounded thumbnail files to individually encrypted storage. Only metadata stays loaded. Legacy migration preserves image bytes; a damaged index is protected from automatic overwrite. The history list recycles rows and releases them when hidden.
- Original Desktop app, 35.2 s idle sampling: total working set 153.5–154.7 MiB, private commit 169.2–169.3 MiB, CPU time unchanged. A separate process-counter snapshot recorded 101.3 MiB in the private working set.
- New Release verification host (100 synthetic clips, including 10 images): private working set 36.3–38.9 MiB; total working set 116.0–125.7 MiB; private commit 81.2–99.7 MiB. The host uses an isolated profile with clipboard monitoring disabled, so this is not a matched before/after production benchmark.
- Release build produced zero warnings/errors. 24 core assertions passed. Isolated Windows checks covered DPAPI migration, original bytes and portrait thumbnail bounds, image pruning, corrupted-index protection, settings, row virtualization, and the divider. Inspected the rendered text and media screens. Live mouse drag and the replacement of the Desktop binary remain outside the verified results.

## 2026-12-01 Search and matched memory comparison
- Added collapsible current-tab search below the header, full-text and file-path matching, keyboard navigation and re-copy, and mouse/keyboard alternatives to reorder by dragging.
- Read clipboard updates with bounded retries and a sequence check. The app marks its own re-copy payloads so the next unrelated copy remains eligible for capture. Existing sensitive-clip retention behavior is preserved.
- Compared baseline `3347258` with the updated build using the same 20 text clips and 10 synthesized PNGs (43,224,530 original image bytes). Both harnesses used the same WPF window lifecycle and three samples per state with clipboard monitoring disabled. Fixtures and the isolated baseline are in ignored `artifacts/`.
- Last hidden-state sample: private working set 242.1 → 46.3 MiB; total working set 331.3 → 135.1 MiB. This measures an image-heavy fixture. It does not establish identical savings for text-only histories or production clipboard activity.
- Repeating the updated probe after the final search UI adjustments yielded 39.0 MiB private and 124.9 MiB total in the hidden state.
- Release builds passed with zero warnings/errors and 27 core assertions passed. The Windows harness verifies minimum-width search rendering, tab filtering, close/reset, and synthetic Unicode/bitmap/file-drop handling with retry, exhaustion, stale sequence, and own-copy cases. It does not inject native mouse/keyboard events or write the system clipboard.

## 2026-12-01 Configurable card columns
- Added independently stored 1–4 column options for text and media while preserving the existing 1/2 defaults and full-row pin divider. Drag direction and keyboard navigation follow the configured grid.
- Card previews fit the actual WPF layout width and append one space plus three dots where clipped. Source clipboard content and full-text search stay intact.
- All 27 core checks passed. Isolated WPF checks verified minimum-width four-column cards, settings persistence, and preview expansion on resize. The self-contained Windows x64 build launched successfully from the Desktop; Windows startup registration was verified separately from a reboot.

## 2026-12-01 Clip spacing
- Reduced vertical card gaps by 2 DIPs, widened horizontal gaps by 3 DIPs, and reduced the leading inset. Confirmed the minimum-width four-column layout with the isolated WPF render.

## 2026-12-01 Per-card focus
- Made row containers visually neutral and moved pointer emphasis to each card while preserving per-card keyboard focus. Isolated WPF pixel comparisons confirmed row selection does not repaint multi-card rows.

## 2026-12-01 Text card first line
- Let the first text line share the control row with a 3 DIP clearance before the pin, and let the second line use the card width. Shifted the text-card pin glyph right 2 DIPs and the delete control up 3 DIPs. Very narrow cards keep the text below the controls.
- Passed core checks and inspected the isolated two-column render. WPF checks covered both the shared row and the narrow-width fallback.

## 2026-12-14 Windows release integration
- Incorporated the Windows x64 .NET 10 migration into the latest card layout without replacing the installed application or changing its data schema.
- Added a Releases entry point and documented runtime inclusion, unsigned builds, local data storage, and download verification.
