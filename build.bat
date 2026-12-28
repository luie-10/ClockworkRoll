@echo off
chcp 65001 >nul
REM 사용법: build.bat ["C:\Program Files\Unity\Hub\Editor\6000.3.25f1\Editor\Unity.exe"]
REM 에디터에서 이 프로젝트를 닫고 실행한다
set UNITY=%~1
if "%UNITY%"=="" set UNITY=C:\Program Files\Unity\Hub\Editor\6000.3.25f1\Editor\Unity.exe
"%UNITY%" -batchmode -nographics -quit -projectPath "%~dp0." -executeMethod BuildScript.BuildWindows -logFile "%~dp0build.log"
if errorlevel 1 (
  echo 빌드 실패. build.log를 확인하세요
  exit /b 1
)
echo 빌드 완료: Builds\Windows\ClockworkRoll.exe
