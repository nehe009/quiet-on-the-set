# Piloto de modo administrado en Windows

El servicio **Quiet on the Set Managed Audio** aplica un límite inicial del 25 % al dispositivo multimedia predeterminado. Usa Core Audio desde la sesión 0 y sigue los cambios de salida. Windows ejecuta el servicio como `LocalSystem` y gestiona su arranque y recuperación. El límite se lee al iniciar el servicio desde `%ProgramData%\QuietOnTheSet.Managed\policy.json`.

El piloto utiliza un único máximo para todas las salidas. Las preferencias personales, los perfiles por dispositivo, los horarios y los controles de bandeja pertenecen a la aplicación normal. Para probar el servicio por separado, sal de la aplicación normal antes de comenzar.

## Instalación en un equipo de prueba

Usa una compilación que incluya el modo administrado. Extrae el paquete portátil en una carpeta nueva llamada `QuietOnTheSetManaged` dentro de `Program Files`, con los permisos heredados de esa ubicación. Si el ZIP contiene la subcarpeta `Quiet on the Set`, conserva su contenido y sus dependencias juntos. El ejecutable y todas sus dependencias deben estar en esa ubicación protegida porque Windows los cargará como `SYSTEM`.

Abre **Windows PowerShell como administrador**. Los bloques siguientes se ejecutan directamente en la consola, uno a la vez.

1. Define la ruta al ejecutable. El ejemplo incluye la subcarpeta del ZIP. Ajusta el nombre dentro de `Program Files` si lo extrajiste directamente.

   ```powershell
   $exe = Join-Path $env:ProgramFiles 'QuietOnTheSetManaged\Quiet on the Set\QuietOnTheSetUI.exe'; if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "No se encontró $exe" }
   ```

2. Crea la política y comprueba que el comando termine con código `0`. Si ya existe una política válida, se conserva su máximo.

   ```powershell
   $setup = Start-Process -FilePath $exe -ArgumentList '--initialize-managed-policy' -Wait -PassThru; if ($setup.ExitCode -ne 0) { throw "Error al preparar la política: $($setup.ExitCode)" }
   ```

3. Registra el servicio en modo manual mientras aplicas sus permisos y recuperación. Sin `-Credential`, Windows lo configura con la cuenta `LocalSystem`.

   ```powershell
   $name = 'QuietOnTheSetManaged'; $command = '"{0}" --managed-service' -f $exe; New-Service -Name $name -BinaryPathName $command -DisplayName 'Quiet on the Set Managed Audio' -StartupType Manual -DependsOn 'Audiosrv' -ErrorAction Stop
   ```

4. Reserva el control del servicio para administradores y `SYSTEM`, permite consultar el estado y configura reinicios automáticos tras un fallo.

   ```powershell
   sc.exe sdset $name 'D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;CCLCSWLORC;;;AU)'; if ($LASTEXITCODE -ne 0) { throw "Error al proteger el servicio: $LASTEXITCODE" }
   ```

   ```powershell
   sc.exe failure $name reset= 86400 actions= restart/5000/restart/15000/restart/60000; if ($LASTEXITCODE -ne 0) { throw "Error al configurar la recuperación: $LASTEXITCODE" }
   ```

   ```powershell
   sc.exe failureflag $name 1; if ($LASTEXITCODE -ne 0) { throw "Error al configurar el indicador de recuperación: $LASTEXITCODE" }
   ```

5. Cuando los pasos anteriores hayan terminado correctamente, activa el arranque automático e inicia el servicio.

   ```powershell
   Set-Service -Name $name -StartupType Automatic -ErrorAction Stop; Start-Service -Name $name -ErrorAction Stop; Get-Service -Name $name
   ```

Desde la cuenta estándar, reinicia el equipo y verifica que `Get-Service QuietOnTheSetManaged` muestra `Running`. Intenta subir el volumen por encima del 25 %, primero con la salida habitual y luego con Bluetooth. Comprueba que `Stop-Service QuietOnTheSetManaged -ErrorAction Stop` devuelve acceso denegado en esa cuenta. También comprueba que la cuenta estándar no puede abrir la carpeta de la política para modificarla.

Para elegir otro máximo entre 0 y 100, un administrador puede editar el **archivo existente** manteniendo sus permisos y reiniciar el servicio. Si hay un fallo de inicio, revisa los registros **Sistema** y **Aplicación** del Visor de eventos. La política debe tener un formato como `{"maximumPercent":25}`.

## Retirar el piloto

Desde PowerShell como administrador, detén el servicio y elimina su registro.

```powershell
Stop-Service -Name QuietOnTheSetManaged; sc.exe delete QuietOnTheSetManaged
```

La política queda disponible para reinstalar el piloto con el mismo límite.
