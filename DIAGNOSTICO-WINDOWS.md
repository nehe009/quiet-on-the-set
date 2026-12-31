# Diagnóstico de audio en Windows

Esta prueba compara el acceso a la salida multimedia predeterminada desde una sesión de usuario estándar y desde `SYSTEM`. El modo de diagnóstico abre el mismo endpoint de Core Audio que usa el limitador, recopila muestras durante 45 segundos y termina. Se puede ejecutar con Quiet on the Set abierto, aunque para comparar los resultados conviene salir de la app habitual antes de la prueba.

El registro JSONL muestra la sesión, el tipo de cuenta, la versión de Windows, los cambios de salida, los niveles de volumen y los códigos de error de Core Audio. Las referencias de dispositivo son huellas que permiten comparar salidas entre los dos registros. El archivo omite nombres de cuenta y de dispositivos, identificadores originales, rutas, preferencias y contenido de audio.

## 1. Sesión estándar

Desde PowerShell en la cuenta estándar, entra en la carpeta que contiene `QuietOnTheSetUI.exe` y ejecuta lo siguiente. Durante los 45 segundos, cambia el volumen y, si tienes otra salida a mano, selecciónala y vuelve a la anterior. Puedes anotar en qué orden hiciste los cambios.

```powershell
$log = Join-Path $env:TEMP ('quiet-standard-{0}.jsonl' -f [Guid]::NewGuid())
$process = Start-Process -FilePath .\QuietOnTheSetUI.exe `
  -ArgumentList ('--diagnose-audio "{0}" --seconds=45' -f $log) -Wait -PassThru
$process.ExitCode
$log
```

El código de salida `0` indica que la captura terminó, incluso si Core Audio no encontró una salida. `1` indica un fallo de la captura o al abrir el archivo y `2` indica argumentos no válidos. Usa una ruta nueva para cada ejecución.

## 2. Tarea temporal como SYSTEM

Mantén la misma sesión estándar activa en el escritorio. Un administrador debe extraer una copia nueva del ZIP en una carpeta bajo `Program Files` con los permisos heredados de esa ubicación. Usa esa copia para la tarea elevada. El siguiente ejemplo supone que el ejecutable quedó directamente en `C:\Program Files\QuietOnTheSetDiagnostic\QuietOnTheSetUI.exe`. Ajusta la ruta al directorio protegido que hayas usado.

Desde PowerShell **como administrador**, ejecuta el bloque. Si puedes, repite en la sesión estándar los mismos cambios de volumen y salida mientras se recopilan los datos. El bloque elimina su propia tarea temporal al terminar.

```powershell
$folder = Join-Path $env:ProgramFiles 'QuietOnTheSetDiagnostic'
$exe = Join-Path $folder 'QuietOnTheSetUI.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "No se encontró $exe" }

$id = [Guid]::NewGuid().ToString('N')
$task = "QuietOnTheSet-Diagnostic-$id"
$log = Join-Path $folder "quiet-system-$id.jsonl"
$argsForTask = '--diagnose-audio "{0}" --seconds=45' -f $log
$action = New-ScheduledTaskAction -Execute $exe -Argument $argsForTask -WorkingDirectory $folder
$principal = New-ScheduledTaskPrincipal -UserId 'SYSTEM' -LogonType ServiceAccount -RunLevel Highest
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
  -ExecutionTimeLimit (New-TimeSpan -Minutes 2)

Register-ScheduledTask -TaskName $task -Action $action -Principal $principal -Settings $settings -ErrorAction Stop | Out-Null
try {
    Start-ScheduledTask -TaskName $task -ErrorAction Stop
    $deadline = (Get-Date).AddSeconds(90)
    do {
        Start-Sleep -Seconds 2
        $info = Get-ScheduledTaskInfo -TaskName $task
        $state = (Get-ScheduledTask -TaskName $task).State
    } while ((Get-Date) -lt $deadline -and ($info.LastRunTime.Year -lt 2000 -or $state -eq 'Running' -or $state -eq 'Queued'))
    $info | Select-Object LastRunTime, LastTaskResult
    $log
} finally {
    if ((Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue).State -eq 'Running') {
        Stop-ScheduledTask -TaskName $task
    }
    Unregister-ScheduledTask -TaskName $task -Confirm:$false
}
```

## Prueba opcional de escritura

Con los dos registros de lectura listos, puedes repetir una captura con una ruta nueva y añadir `--cap=25` a los argumentos. Eso permite comprobar si esa cuenta también puede **reducir el volumen real** del endpoint. Si el volumen supera el porcentaje durante la captura, el diagnóstico intenta bajarlo y lee el valor resultante. El volumen queda en el nivel alcanzado al finalizar. Usa un valor entre 0 y 100, elegido para la prueba.

Comparte los dos archivos `.jsonl`, el orden de los cambios de salida y, si hiciste la prueba de escritura, qué cambió en el indicador de volumen de la sesión estándar. Una captura completa termina con un registro `complete`.
