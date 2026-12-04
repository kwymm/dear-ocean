# Starts tools/trellis_server.ps1 in its own minimised window, serving up to 1536 (2026-12-04: 1024 on this 16 GB PC).
# Its own process, not a child job of the calling app, so that app's low-memory clean-up cannot stop it; when RAM runs
# out Windows pages to disk instead (slower, not killed). Log: %TEMP%\trellis_server_window.log. Stop: close the window.
$log = Join-Path $env:TEMP "trellis_server_window.log"
$server = Join-Path $PSScriptRoot "trellis_server.ps1"
Start-Process powershell -WindowStyle Minimized -ArgumentList @(
    "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command",
    "`$env:TRELLIS_MAX_RESOLUTION = '1536'; & '$server' *> '$log'")
"started; log: $log"
