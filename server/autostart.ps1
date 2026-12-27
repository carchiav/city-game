# Lets the room server start with Windows: a task that runs under "Local Service", an account without special rights,
# whether or not somebody is signed in, and a firewall rule for this program and its port only.
# -Show only says what it would do.
param([switch]$Show)
$ErrorActionPreference = 'Stop'; $name = 'City rooms'; $here = $PSScriptRoot; $exe = "$here\CityRooms.exe"; $start = "$here\Start room server.cmd"
foreach ($f in $exe, $start) { if (-not (Test-Path -LiteralPath $f)) { Write-Host "Not found: $f"; exit 1 } }
$m = [regex]::Match([IO.File]::ReadAllText($start), '(?m)^set PORT=(\d+)\s*$'); if (-not $m.Success) { Write-Host 'There is no port in "Start room server.cmd"'; exit 1 }; $port = $m.Groups[1].Value

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $Show -and -not $admin) {   # Windows asks for permission, the rest happens in a window of its own
    try { Start-Process "$PSHOME\powershell.exe" -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`"" } catch { Write-Host 'Without permission as administrator this does not work.'; exit 1 }; exit 0 }

$action = New-ScheduledTaskAction -Execute "$env:SystemRoot\System32\cmd.exe" -Argument "/s /c `"`"$start`" hidden`"" -WorkingDirectory $here
$when = New-ScheduledTaskTrigger -AtStartup
$who = New-ScheduledTaskPrincipal -UserId 'S-1-5-19' -LogonType ServiceAccount -RunLevel Limited
$how = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 999 -RestartInterval (New-TimeSpan -Minutes 1) -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew
$task = New-ScheduledTask -Action $action -Trigger $when -Principal $who -Settings $how -Description 'City Game room server'
if ($Show) { "port $port"; "runs: $($action.Execute) $($action.Arguments)"; "as $($who.UserId), limit $($how.ExecutionTimeLimit), restart $($how.RestartCount) times every $($how.RestartInterval)"; exit 0 }

function StopOurs {   # only the program in this folder, however it was started
    Stop-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue; Start-Sleep 1
    Get-CimInstance Win32_Process -Filter "Name='cmd.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($start) } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }   # a window that would start it again
    Get-CimInstance Win32_Process -Filter "Name='CityRooms.exe'" | Where-Object { $_.ExecutablePath -eq $exe } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
}
try {
    if (Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue) {
        $a = Read-Host 'The room server already starts with Windows. Enter: set it up anew. R and Enter: take it out'
        StopOurs
        if ($a -eq 'r') { Unregister-ScheduledTask -TaskName $name -Confirm:$false; Get-NetFirewallRule -DisplayName $name -ErrorAction SilentlyContinue | Remove-NetFirewallRule; Write-Host 'Done. It no longer starts with Windows, and its port is closed in the firewall.'; Read-Host 'Enter closes this window'; exit 0 }
    }
    StopOurs
    $other = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($other) { throw "Port $port is taken by $((Get-Process -Id $other.OwningProcess).ProcessName). Close it and try again." }
    foreach ($d in 'files', 'log') { New-Item -ItemType Directory "$here\$d" -Force | Out-Null }
    # the account may read this folder, write where files and the log lie, and put a newer CityRooms.exe in place of this one. It can't change the start files
    & "$env:SystemRoot\System32\icacls.exe" $here /grant '*S-1-5-19:(OI)(CI)RX' /q | Out-Null; if ($LASTEXITCODE) { throw 'The rights for this folder could not be set' }
    foreach ($d in 'files', 'log') { & "$env:SystemRoot\System32\icacls.exe" "$here\$d" /grant '*S-1-5-19:(OI)(CI)M' /t /q | Out-Null; if ($LASTEXITCODE) { throw "The rights for the folder $d could not be set" } }
    & "$env:SystemRoot\System32\icacls.exe" $here /grant '*S-1-5-19:(WD)' /q | Out-Null; if ($LASTEXITCODE) { throw 'The rights for this folder could not be set' }
    & "$env:SystemRoot\System32\icacls.exe" $exe /grant '*S-1-5-19:M' /q | Out-Null; if ($LASTEXITCODE) { throw 'The rights for the program could not be set' }
    Get-NetFirewallRule -DisplayName $name -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    New-NetFirewallRule -DisplayName $name -Direction Inbound -Action Allow -Protocol TCP -LocalPort $port -Program $exe -Profile Any | Out-Null
    Register-ScheduledTask -TaskName $name -InputObject $task -Force | Out-Null; Start-ScheduledTask -TaskName $name
    Write-Host "Set up. Looking whether it runs ..."; Start-Sleep 5; $up = $false; try { $t = New-Object Net.Sockets.TcpClient; $t.Connect('127.0.0.1', [int]$port); $up = $t.Connected; $t.Close() } catch { }   # not the program itself: this window has all rights, and the program can be replaced without them
    if (-not $up) { Write-Host "It does not answer yet. What it says is in $here\log\log.txt" } else { Write-Host 'From now on it starts with Windows. Leave this folder where it is.' }
} catch { Write-Host "That did not work: $($_.Exception.Message)" }
Read-Host 'Enter closes this window'