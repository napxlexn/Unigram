param([int]$Count = 40, [int]$IntervalSec = 90, [string]$Out = "$PSScriptRoot\samples2.csv")
# Like sampler.ps1, but counts types from the full handle list (-a), which includes the Dxgk* types
# that the -s summary leaves out; keeps every 5th full list for diffing.
if (-not (Test-Path $Out)) { "time,pid,name,type,count" | Set-Content -Encoding utf8 $Out }
$dir = Join-Path $PSScriptRoot "snaps"
New-Item -ItemType Directory -Force $dir | Out-Null
for ($i = 0; $i -lt $Count; $i++) {
    $ts = Get-Date -Format "HH:mm:ss"
    foreach ($p in @(Get-Process Telegram, dwm -ErrorAction SilentlyContinue)) {
        $lines = @(& handle -nobanner -a -p $p.Id 2>&1 | Where-Object { $_ -match '^\s*[0-9A-F]+:\s' } | ForEach-Object { ($_ -replace '^\s+', '') })
        if ($i % 5 -eq 0) { $lines | Set-Content -Encoding utf8 (Join-Path $dir ("{0}-{1}-s{2:D2}.txt" -f $p.ProcessName, $p.Id, $i)) }
        $lines | ForEach-Object { if ($_ -match '^[0-9A-F]+:\s+(\S+)') { $Matches[1] } } | Group-Object | ForEach-Object {
            "$ts,$($p.Id),$($p.ProcessName),$($_.Name),$($_.Count)" } | Add-Content -Encoding utf8 $Out
        "$ts,$($p.Id),$($p.ProcessName),TOTAL,$($lines.Count)" | Add-Content -Encoding utf8 $Out
        "$ts,$($p.Id),$($p.ProcessName),PrivateMB,$([math]::Round($p.PrivateMemorySize64/1MB))" | Add-Content -Encoding utf8 $Out
        "$ts,$($p.Id),$($p.ProcessName),GdiUser,$($p.HandleCount)" | Add-Content -Encoding utf8 $Out
    }
    if ($i -lt $Count - 1) { Start-Sleep -Seconds $IntervalSec }
}
