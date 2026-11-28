# Starts the Neon Shift server + the playit.gg tunnel. Friends connect to: stallion-constr.tun.ply.gg:18008
# Keep this window open while people play. Close it (or Ctrl+C) to stop hosting.
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$env:NEONSHIFT_DATA = Join-Path $here "data"
if (-not (Test-Path "$here\server\NeonShift.Server.exe")) {
    dotnet publish "$here\..\server\NeonShift.Server" -c Release -o "$here\server"
}
$server = Start-Process "$here\server\NeonShift.Server.exe" -PassThru -NoNewWindow
Write-Host "Server started (pid $($server.Id)). Starting playit tunnel..." -ForegroundColor Cyan
try { & "$here\playit.exe" } finally { Stop-Process -Id $server.Id -ErrorAction SilentlyContinue }
