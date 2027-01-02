# Diagnóstico de audio en Windows

## Registro desde la aplicación

Abre **Preferencias → Registro de diagnóstico…**. Elige **Eventos** para guardar cambios de salida, límites, correcciones y errores. **Detallado** añade aproximadamente una lectura de volumen por segundo. La opción inicial es **Desactivado**. Usa **Abrir carpeta de registros** para encontrar `audio.jsonl` y, si se rotó, `audio.previous.jsonl` en `%LOCALAPPDATA%\QuietOnTheSetUI\Logs`. Cambiar a **Desactivado** detiene las nuevas capturas y conserva los archivos existentes.

Para activar el mismo nivel en el servicio, selecciónalo primero en Preferencias y luego pulsa **Aplicar al servicio** en **Servicio administrado…**, o instala el servicio con ese nivel ya seleccionado. **Copiar ruta del registro del servicio** indica dónde buscar `audio-service.jsonl` y `audio-service.previous.jsonl`, dentro del directorio protegido en `ProgramData`. Ábrelos o cópialos desde una cuenta administradora. Se conservan hasta dos archivos de 512 KiB por contexto.

## Captura puntual de audio

La captura puntual sirve para comparar lo que Windows informa desde la cuenta que usa el equipo y desde `SYSTEM`. La versión actual incluye esta función en el mismo ejecutable de la aplicación. La captura dura 45 segundos de forma predeterminada y, salvo que elijas un límite de prueba, solo lee el volumen. Para evitar que el limitador altere una prueba comparativa, sal de la aplicación o pausa el servicio con autorización administrativa, según el modo que tengas activo.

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

En modo diagnóstico la app trabaja en segundo plano. Si se abre la ventana normal con estos argumentos, comprueba que la ruta apunta al ejecutable actualizado y que PowerShell recibió todos los argumentos. El código de salida `0` con un registro `complete` indica que la captura terminó, incluso si Core Audio no encontró una salida. `1` indica un fallo de la captura o al abrir el archivo y `2` indica argumentos no válidos. Usa una ruta nueva para cada ejecución.

## 2. Tarea temporal como SYSTEM

Mantén la misma sesión estándar activa en el escritorio. Un administrador debe extraer el ZIP autocontenido en una carpeta nueva llamada `QuietOnTheSetDiagnostic` bajo `Program Files`, con los permisos heredados de esa ubicación. El script reconoce tanto la carpeta que contiene el ejecutable directamente como la subcarpeta `Quiet on the Set` que incluye el ZIP.

Coloca el script en la carpeta `QuietOnTheSetDiagnostic`, fuera de la subcarpeta `Quiet on the Set` si existe. [Diagnostico-System.ps1](Diagnostico-System.ps1)

En PowerShell **como administrador**, si ves el prompt `>>`, pulsa **Ctrl+C** hasta volver al prompt normal `PS C:\…>`. Luego ejecuta esta línea.

```powershell
& (Join-Path $env:ProgramFiles 'QuietOnTheSetDiagnostic\Diagnostico-System.ps1')
```

El script muestra la ruta del reporte antes de empezar y el avance durante la captura. El archivo `quiet-system-*.jsonl` queda en `%ProgramFiles%\QuietOnTheSetDiagnostic`. Si puedes, repite desde la sesión estándar los mismos cambios de volumen y salida. Al terminar, el script muestra la ruta del JSONL y el resultado del Programador de tareas. La tarea temporal se elimina al salir.

## Prueba opcional de escritura

Con los dos registros de lectura listos, puedes repetir una captura estándar con una ruta nueva y añadir `--cap=25` dentro de la cadena que pasas a `-ArgumentList`. Para la captura como SYSTEM, añade `-Cap 25` a la línea que ejecuta el script. Eso permite comprobar si esa cuenta también puede **reducir el volumen real** del endpoint. Si el volumen supera el porcentaje durante la captura, el diagnóstico intenta bajarlo y lee el valor resultante. El volumen queda en el nivel alcanzado al finalizar. Usa un valor entre 0 y 100, elegido para la prueba.

Comparte los dos archivos `.jsonl`, el orden de los cambios de salida y, si hiciste la prueba de escritura, qué cambió en el indicador de volumen de la sesión estándar. Una captura completa termina con un registro `complete`.
