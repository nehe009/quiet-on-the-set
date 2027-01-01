# Servicio administrado en Windows

**Servicio administrado…** permite instalar, consultar, iniciar, pausar, reanudar y desinstalar el limitador de Windows. El servicio corre como `LocalSystem`, arranca con Windows y se reinicia si el proceso falla. Windows solicita elevación para las acciones de administración cuando la aplicación está abierta sin privilegios de administrador. Si cancelas UAC, la operación se cancela.

## Preparar la copia que ejecutará Windows

Instala Quiet on the Set en la carpeta predeterminada del instalador, `Archivos de programa\Quiet on the Set`. Para usar el ZIP, un administrador puede extraer una copia limpia directamente en `Archivos de programa\QuietOnTheSetManaged`, conservando la subcarpeta `Quiet on the Set` del ZIP y los permisos heredados de esa ubicación. Abre `QuietOnTheSetUI.exe` desde esa copia.

El ejecutable y sus dependencias deben estar en esa ubicación protegida. La aplicación comprueba que el contenido tiene propietarios de confianza, que las cuentas estándar carecen de permisos de escritura y que la ruta instalada carece de enlaces de redirección. Si instalaste el piloto anterior, actualiza la copia que utiliza su servicio antes de administrarlo desde la ventana.

## Instalar y configurar el servicio

1. Elige el máximo general con el deslizador. Configura los máximos por dispositivo y las franjas de mañana, tarde y noche que quieras publicar.
2. Abre **Servicio administrado…**. Revisa el máximo general, el número de perfiles por salida y las franjas habilitadas que muestra el diálogo. Pulsa **Instalar servicio** y autoriza la operación si Windows lo solicita.
3. El servicio empieza a aplicar esos valores. **Aplicar al servicio** publica los cambios posteriores. El límite general se usa en las salidas sin perfil. En una franja activa se aplica el menor entre el máximo de la franja y el de la salida.
4. Usa **Pausar servicio** para suspender temporalmente el control o **Reanudar servicio** para volver a aplicarlo. Tras reiniciar, Windows arranca el servicio activo. **Desinstalar servicio** retira el servicio y conserva la política para una prueba posterior.

La política se guarda en `%ProgramData%\QuietOnTheSet.Managed\policy.json`, con acceso reservado a administradores y `SYSTEM`. El estado y el máximo aplicado se pueden consultar desde una cuenta estándar. Cuando el servicio está registrado, la interfaz muestra su estado y deja el control de volumen en manos del servicio. Puedes preparar cambios locales para publicarlos después con autorización administrativa.

**Iniciar al iniciar sesión** abre la interfaz en la sesión del usuario. Se puede dejar activado junto con el arranque automático del servicio. La interfaz solo aplica su propio límite cuando Windows confirma que el servicio está desinstalado. Si el servicio está pausado, detenido o la interfaz no puede consultar su estado, el límite de escritorio queda suspendido.

El nivel elegido en **Preferencias → Registro de diagnóstico…** se publica junto con los límites. El diálogo del servicio permite copiar la ruta del registro protegido. Consulta [Diagnóstico de audio](DIAGNOSTICO-WINDOWS.md) para compartirlo.

## Verificar desde una cuenta estándar

Reinicia el equipo con el servicio instalado. Entra desde la cuenta estándar, comprueba el estado y prueba subir el volumen por encima del límite en la salida habitual y por Bluetooth. Desde PowerShell sin elevar, `Get-Service QuietOnTheSetManaged` permite consultar el estado y `Stop-Service QuietOnTheSetManaged -ErrorAction Stop` debe rechazar la operación. La opción **Pausar servicio** en la interfaz debe solicitar UAC si la aplicación está abierta sin elevación.

Si el servicio falla al iniciar, revisa **Sistema** y **Aplicación** en el Visor de eventos. Antes de quitar una copia portátil, desinstala el servicio desde su diálogo.
