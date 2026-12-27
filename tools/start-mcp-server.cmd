@echo off
rem Starts the MCP for Unity server on http://127.0.0.1:8080/mcp (this machine only).
rem Keep this window open while an AI agent works with the Unity Editor.
call "%~dp0_env.cmd"

if not exist "%ROOT%\.tools\uv\uvx.exe" (
  echo uvx.exe not found in %ROOT%\.tools\uv
  pause
  exit /b 1
)

"%ROOT%\.tools\uv\uvx.exe" --from "mcpforunityserver==10.3.0" mcp-for-unity --transport http --http-url http://127.0.0.1:8080
