# Run manually in an interactive Windows session with both clients already open.
$ErrorActionPreference = 'Stop'
$exe = Join-Path $env:LOCALAPPDATA 'DeskRelay\DeskRelay.exe'
if (!(Test-Path -LiteralPath $exe)) { throw 'Install DeskRelay first.' }
function Read-RelayStatus {
    $line = (& $exe check | Out-String).Trim()
    if ($LASTEXITCODE -or $line -notmatch 'main=[1-9]\d* second=[1-9]\d* sky1=0 sky2=0') {
        throw 'Open both ChatGPT accounts and quit all Skydive overlays before testing.'
    }
    $line
}
$before = Read-RelayStatus
$jobs = 1..5 | ForEach-Object {
    Start-Process -FilePath $exe -ArgumentList 'startup' -PassThru -WindowStyle Hidden
}
foreach ($job in $jobs) {
    if (!$job.WaitForExit(60000) -or $job.ExitCode -ne 0) { throw 'Concurrent request failed.' }
}
if ($before -ne (Read-RelayStatus)) { throw 'Client identity changed.' }
'PASS: five concurrent startup requests kept both client PIDs and left Skydive closed.'
