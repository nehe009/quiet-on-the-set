#Requires -Version 5.1
#Requires -RunAsAdministrator

[CmdletBinding()]
param(
    [ValidateRange(5, 180)] [int] $Seconds = 45,
    [ValidateRange(0, 100)] [int] $Cap
)

$ErrorActionPreference = 'Stop'

$root = Join-Path $env:ProgramFiles 'QuietOnTheSetDiagnostic'
$appFolder = $root
$exe = Join-Path $appFolder 'QuietOnTheSetUI.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    $appFolder = Join-Path $root 'Quiet on the Set'
    $exe = Join-Path $appFolder 'QuietOnTheSetUI.exe'
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
        throw "No se encontró QuietOnTheSetUI.exe. Extrae el ZIP de diagnóstico en $root y vuelve a ejecutar el script."
    }
}

$id = [Guid]::NewGuid().ToString('N')
$task = "QuietOnTheSet-Diagnostic-$id"
$log = Join-Path $root "quiet-system-$id.jsonl"
$taskArguments = '--diagnose-audio "{0}" --seconds={1}' -f $log, $Seconds
if ($PSBoundParameters.ContainsKey('Cap')) {
    $taskArguments += ' --cap={0}' -f $Cap
}

Write-Host "Iniciando el diagnóstico como SYSTEM. La captura dura $Seconds segundos."
Write-Host "Reporte: $log"
$action = New-ScheduledTaskAction -Execute $exe -Argument $taskArguments -WorkingDirectory $appFolder
$principal = New-ScheduledTaskPrincipal -UserId 'SYSTEM' -LogonType ServiceAccount -RunLevel Highest
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Seconds ($Seconds + 45))

Register-ScheduledTask -TaskName $task -Action $action -Principal $principal -Settings $settings | Out-Null
try {
    $startedAt = (Get-Date).AddSeconds(-2)
    Start-ScheduledTask -TaskName $task
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    do {
        Start-Sleep -Seconds 2
        $state = (Get-ScheduledTask -TaskName $task).State
        $info = Get-ScheduledTaskInfo -TaskName $task
        $finished = $info.LastRunTime -ge $startedAt -and $state -notin @('Running', 'Queued')
        $elapsed = [int]$clock.Elapsed.TotalSeconds
        $percent = [Math]::Min(99, [int](100 * $elapsed / $Seconds))
        Write-Progress -Activity 'Diagnóstico de audio' -Status "$state · $elapsed s" -PercentComplete $percent
    } until ($finished -or $clock.Elapsed.TotalSeconds -ge ($Seconds + 45))

    if (-not $finished) {
        throw "La tarea superó el tiempo de espera. Revisa si quedó un reporte parcial en $log"
    }

    $result = '0x{0:X8}' -f $info.LastTaskResult
    Write-Host "Resultado del Programador de tareas: $result"
    if (-not (Test-Path -LiteralPath $log -PathType Leaf)) {
        throw "La tarea terminó, pero no creó el reporte en $log. Resultado: $result"
    }

    $lastRecord = Get-Content -LiteralPath $log -Tail 1 | ConvertFrom-Json
    if ($lastRecord.kind -ne 'complete' -or $info.LastTaskResult -ne 0) {
        throw "La captura quedó incompleta. Conserva el reporte parcial en $log. Resultado: $result"
    }

    Write-Host "Reporte listo: $log"
} finally {
    Write-Progress -Activity 'Diagnóstico de audio' -Completed
    try {
        if ((Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue).State -in @('Running', 'Queued')) {
            Stop-ScheduledTask -TaskName $task
        }
    } finally {
        Unregister-ScheduledTask -TaskName $task -Confirm:$false
    }
}
