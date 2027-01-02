# Servicio administrado en Windows

El modo de escritorio limita el volumen mientras se ejecuta en la sesión del usuario. El servicio administrado permite mantener ese límite desde el arranque de Windows, incluso si nadie ha abierto Quiet on the Set. Windows ejecuta el servicio como `LocalSystem` y vuelve a iniciarlo si el proceso falla.

## Instalar el servicio

1. Instala Quiet on the Set en la carpeta predeterminada del instalador, `Archivos de programa\Quiet on the Set`. Si usas el ZIP, un administrador puede extraerlo en `Archivos de programa\QuietOnTheSetManaged` y conservar la subcarpeta `Quiet on the Set` que viene dentro.
2. Abre `QuietOnTheSetUI.exe` desde esa copia. Configura el límite general, los límites por salida y los horarios que quieras usar.
3. Abre **Servicio administrado…** y revisa el resumen. Pulsa **Instalar servicio**. Desde una cuenta estándar, Windows solicitará credenciales de administrador. Si se cancela UAC, la instalación se cancela.
4. Comprueba que el servicio esté activo e intenta subir el volumen por encima del máximo. Usa **Aplicar al servicio** cuando necesites publicar nuevos límites, horarios o ajustes de diagnóstico.

La carpeta de instalación debe conservar los permisos de **Archivos de programa**. Quiet on the Set comprueba que las cuentas estándar carezcan de permisos para modificar el ejecutable y sus dependencias. Si tienes un servicio registrado desde otra copia, abre esa copia para administrarlo. Si vas a cambiar de ubicación, retira el servicio anterior y vuelve a instalarlo desde la nueva copia.

## Consultar, pausar y actualizar

Una cuenta estándar puede consultar el estado del servicio y el máximo que informa Windows. Para cambiar la configuración, **Aplicar al servicio** guarda la política y espera la confirmación de que el servicio activo la cargó. Si aparece un aviso de que no hubo confirmación, vuelve a comprobar el estado y el límite aplicado. Si el servicio está detenido, leerá la política guardada la próxima vez que arranque.

**Pausar servicio** suspende el ajuste de volumen y **Reanudar servicio** lo restablece. Al reiniciar Windows, el servicio vuelve a arrancar. Puedes dejar activada la opción **Abrir al iniciar sesión** en Preferencias para que la interfaz también se abra. Si el servicio figura como instalado, la interfaz se dedica a mostrar su estado y preparar cambios, incluso si el servicio está pausado o detenido.

La política se guarda en `%ProgramData%\QuietOnTheSet.Managed\policy.json`, con acceso reservado a administradores y `SYSTEM`. Cada salida usa su máximo propio si lo tiene. El máximo general cubre las demás salidas. Una franja activa puede reducir el límite que corresponda.

## Establecer o restablecer la clave

En **Servicio administrado…**, pulsa **Restablecer clave administrada…**. Tras autorizar la operación con Windows, escribe y confirma la clave nueva. Puedes usar el mismo procedimiento si olvidas la anterior. El servicio conserva su estado, sus límites y sus horarios durante todo el cambio.

A partir de entonces, **Pausar servicio** y **Aplicar al servicio** requieren esa clave además de la autorización de Windows. Para iniciar, reanudar o desinstalar el servicio se aplican los permisos de administrador de Windows. La clave administrada es independiente de la contraseña opcional del modo de escritorio.

La aplicación guarda un verificador PBKDF2 con sal en `HKLM\SOFTWARE\QuietOnTheSet\ManagedAudio\Credentials`. Solo administradores y `SYSTEM` pueden acceder a esa subclave. Si activaste el registro de escritorio, este anota la solicitud de restablecimiento y su resultado sin incluir la clave.

## Quitar el servicio o la aplicación

- Si quieres conservar la aplicación, usa **Desinstalar servicio** dentro de **Servicio administrado…**. La política se conserva en `ProgramData`.
- Si instalaste la aplicación con el instalador, puedes quitarla desde **Configuración de Windows → Aplicaciones → Quiet on the Set → Desinstalar**. UAC solicita permisos administrativos si corresponde. El desinstalador retira el servicio que utiliza esa copia antes de borrar sus archivos. Si la retirada falla, cancela la desinstalación.
- Si usas el ZIP, quita primero el servicio desde la misma copia que lo registró. Después sal de la aplicación y elimina su carpeta.

## Comprobarlo en un equipo de prueba

1. Configura un límite, inicia el servicio y reinicia Windows. Entra con una cuenta estándar y comprueba que el límite actúe aunque la interfaz esté cerrada.
2. Cambia de salida, por ejemplo entre los altavoces y Bluetooth, y comprueba si se aplica el máximo de cada una.
3. Selecciona **Pausar servicio** desde la cuenta estándar y cancela UAC. Comprueba que el servicio siga activo.
4. Restablece la clave con autorización administrativa. Intenta aplicar un cambio primero con la clave anterior y después con la nueva. Durante el restablecimiento, el límite debe mantenerse.

Si el servicio no arranca, consulta los registros **Sistema** y **Aplicación** del Visor de eventos de Windows. Para guardar eventos de audio, elige un nivel en **Preferencias → Registro de diagnóstico…** y pulsa **Aplicar al servicio**. Usa **Copiar ruta del registro del servicio** para localizar el archivo. [Guía de diagnóstico](DIAGNOSTICO-WINDOWS.md)
