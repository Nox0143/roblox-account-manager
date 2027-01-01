param([string]$Exe, [string]$Out, [string[]]$Parts = @('folders','news','quit','menu','custom','run','queue','tray','kick','plan','accounts','design','extras','online','core'), [int]$Gleichzeitig = 6)
# Startet hoechstens $Gleichzeitig Teile auf einmal und mit niedriger Prioritaet, damit der PC nebenher benutzbar bleibt.
if (Test-Path "$Out\*") { "Der Ordner $Out ist nicht leer. Nimm einen neuen, sonst stoeren alte Testdaten."; exit 1 }
$wait = New-Object System.Collections.Queue (, $Parts)
$run = @()
while ($wait.Count -or $run.Count) {
  while ($wait.Count -and $run.Count -lt $Gleichzeitig) {
    $x = $wait.Dequeue(); $p = Start-Process $Exe -ArgumentList '--selftest',"$Out\$x",$x -PassThru; $null = $p.Handle
    try { $p.PriorityClass = 'BelowNormal' } catch { }
    $run += [pscustomobject]@{ N = $x; P = $p; End = (Get-Date).AddSeconds($(if ($x -eq 'folders') { 210 } else { 95 })) }
  }
  Start-Sleep -Milliseconds 200
  foreach ($r in $run) {
    if (-not $r.P.HasExited) { if ((Get-Date) -gt $r.End) { "== $($r.N): Timeout"; $r.P.Kill(); $r.P.WaitForExit() } else { continue } }
    elseif (Test-Path "$Out\$($r.N)\result.txt") {
      $l = Get-Content "$Out\$($r.N)\result.txt" -Encoding UTF8
      "== $($r.N): $(@($l -like 'OK*').Count) OK, $(@($l -notlike 'OK*').Count) Fehler"; $l -notlike 'OK*'
    } else { "== $($r.N): kein Ergebnis" }
    $r.N = ''
  }
  $run = @($run | Where-Object { $_.N })
}
