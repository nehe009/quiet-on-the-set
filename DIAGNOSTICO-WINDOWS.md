# Diagnóstico de audio en Windows

## Registro desde la aplicación

Abre **Preferencias → Registro de diagnóstico…**. Elige **Eventos** para guardar cambios de salida, límites, correcciones y errores. **Detallado** añade aproximadamente una lectura de volumen por segundo. La opción inicial es **Desactivado**. Usa **Abrir carpeta de registros** para encontrar `audio.jsonl` y, si se rotó, `audio.previous.jsonl` en `%LOCALAPPDATA%\QuietOnTheSetUI\Logs`. Cambiar a **Desactivado** detiene las nuevas capturas y conserva los archivos existentes.

Para activar el mismo nivel en el servicio, selecciónalo primero en Preferencias y luego pulsa **Aplicar al servicio** en **Servicio administrado…**, o instala el servicio con ese nivel ya seleccionado. **Copiar ruta del registro del servicio** indica dónde buscar `audio-service.jsonl` y `audio-service.previous.jsonl`, dentro del directorio protegido en `ProgramData`. Ábrelos o cópialos desde una cuenta administradora. Se conservan hasta dos archivos de 512 KiB por contexto.

## Captura puntual de audio

Esta prueba compara el acceso a la salida multimedia predeterminada desde una sesión de usuario estándar y desde `SYSTEM`. El modo de diagnóstico abre el mismo endpoint de Core Audio que usa el limitador, recopila muestras durante 45 segundos y termina. Se puede ejecutar con Quiet on the Set abierto, aunque para comparar los resultados conviene salir de la app habitual antes de la prueba.

El registro JSONL muestra la sesión, el tipo de cuenta, la versión de Windows, los cambios de salida, los niveles de volumen y los códigos de error de Core Audio. Las referencias de dispositivo son huellas que permiten comparar salidas entre los dos registros. El archivo omite nombres de cuenta y de dispositivos, identificadores originales, rutas, preferencias y contenido de audio.

## 1. Sesión estándar

Desde PowerShell en la cuenta estándar, entra en la carpeta que contiene `QuietOnTheSetUI.exe` y ejecuta lo siguiente. Durante los 45 segundos, cambia el volumen y, si tienes otra salida a mano, selecciónala y vuelve a la anterior. Puedes anotar en qué orden hiciste los cambios.

```powershell
$log = Join-Path $env:TEMP ('quiet-standard-{0}.jsonl' -f [Guid]::NewGuid())
$process = Start-Process -FilePath .\QuietOnTheSetUI.exe `
  -ArgumentList ('--diagnose-audio "{0}" --seconds=45' -f $log) -Wait -PassThru
$process.ExitCode
if (Test-Path -LiteralPath $log -PathType Leaf) { Get-Item -LiteralPath $log }
else { Write-Warning "No se creó el reporte en $log" }
```

En modo diagnóstico la app trabaja en segundo plano. Si se abre la ventana normal con estos argumentos, comprueba que ejecutaste el archivo del ZIP de diagnóstico. El código de salida `0` con un registro `complete` indica que la captura terminó, incluso si Core Audio no encontró una salida. `1` indica un fallo de la captura o al abrir el archivo y `2` indica argumentos no válidos. Usa una ruta nueva para cada ejecución.

## 2. Tarea temporal como SYSTEM

Mantén la misma sesión estándar activa en el escritorio. Un administrador debe extraer el ZIP de diagnóstico en una carpeta nueva llamada `QuietOnTheSetDiagnostic` bajo `Program Files`, con los permisos heredados de esa ubicación. El script reconoce tanto la carpeta que contiene el ejecutable directamente como la subcarpeta `Quiet on the Set` que incluye el ZIP.

Guarda [Diagnostico-System.ps1](Diagnostico-System.ps1) en esa misma carpeta. En PowerShell **como administrador**, si ves el prompt `>>`, pulsa **Ctrl+C** hasta volver al prompt normal `PS C:\…>`. Luego ejecuta esta sola línea.

```powershell
& (Join-Path $env:ProgramFiles 'QuietOnTheSetDiagnostic\Diagnostico-System.ps1')
```

El script muestra la ruta del reporte antes de empezar y el avance durante la captura. Si puedes, repite desde la sesión estándar los mismos cambios de volumen y salida. Al terminar, el script muestra la ruta del JSONL y el resultado del Programador de tareas. La tarea temporal se elimina al salir.

## Prueba opcional de escritura

Con los dos registros de lectura listos, puedes repetir una captura estándar con una ruta nueva y añadir `--cap=25` **al final** de los argumentos para que el comando funcione también con el ZIP publicado. Para la captura como SYSTEM, añade `-Cap 25` a la línea que ejecuta el script. Eso permite comprobar si esa cuenta también puede **reducir el volumen real** del endpoint. Si el volumen supera el porcentaje durante la captura, el diagnóstico intenta bajarlo y lee el valor resultante. El volumen queda en el nivel alcanzado al finalizar. Usa un valor entre 0 y 100, elegido para la prueba.

Comparte los dos archivos `.jsonl`, el orden de los cambios de salida y, si hiciste la prueba de escritura, qué cambió en el indicador de volumen de la sesión estándar. Una captura completa termina con un registro `complete`.
