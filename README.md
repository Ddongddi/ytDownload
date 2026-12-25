# ytDownload

Windows 10·11 x64용 한국어 동영상·음원 다운로드 앱입니다. C# WinForms와 .NET Framework 4.8을 사용합니다.

## 설치와 사용

[최신 릴리즈](https://github.com/Ddongddi/ytDownload/releases/latest)에서 `ytDownload-Setup.exe`를 내려받아 실행하세요. 기존 yt-dlp, FFmpeg, FFprobe, Deno를 찾아 사용하고, 필요한 도구만 동의를 받아 WinGet으로 설치합니다. 도구 설정에서 실행 파일을 직접 지정할 수도 있습니다.

- 링크를 한 줄에 하나씩 입력하고 형식과 저장 폴더를 선택합니다. 영상과 재생목록이 함께 있는 링크는 **목록 전체**를 선택하면 재생목록을 받습니다.
- 링크는 하나씩 처리합니다. 현재 취소는 해당 작업의 임시 파일을 정리하고 다음 링크로 넘어갑니다. 전체 중지는 대기열도 멈춥니다.
- 다운로드 권한을 가진 콘텐츠에 사용하세요.

## 업데이트

설치된 앱은 시작할 때 GitHub에서 최신 정식 버전을 확인합니다. 새 버전이 있으면 **업데이트** 버튼을 누르세요. 대기 중인 링크를 먼저 처리해야 합니다. 설치 파일과 버전 태그의 서명을 검증한 뒤 설치하고 앱을 다시 엽니다. 외부 다운로드 도구는 각 도구의 설치 방식에 따라 별도로 업데이트합니다.

## 빌드와 릴리즈

Windows PowerShell에서 Inno Setup 6과 .NET Framework 4.8을 준비한 다음 `powershell -NoProfile -File .\build.ps1`을 실행하면 `dist\ytDownload-Setup.exe`가 생성됩니다.

릴리즈 담당자는 `version.txt`를 변경해 커밋하고 빌드한 뒤, 서명 키가 있는 Windows 계정에서 `powershell -NoProfile -File .\sign-release.ps1`을 실행합니다. 버전 앞에 `v`를 붙인 태그로 정식 릴리즈를 만들고 `ytDownload-Setup.exe`와 `ytDownload-Setup.exe.sig`를 함께 첨부합니다. 서명은 버전 태그와 설치 파일의 SHA-256 해시를 묶어 검증합니다.
