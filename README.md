# Quiet on the Set

Quiet on the Set limita el volumen principal de Windows. Puedes fijar un máximo general, usar un límite distinto para tus auriculares y bajar ese límite por la noche. La aplicación corrige el volumen cuando supera el máximo y sigue la salida multimedia predeterminada de Windows aunque cambies de dispositivo.

## Instalar y empezar

La versión actual está pensada para **Windows 10 22H2 y Windows 11 en equipos x64**. El instalador completo y el ZIP autocontenido incluyen .NET 10. Para limitar el volumen necesitas una salida de audio activa en Windows.

- Con el **instalador**, ejecuta el archivo `Quiet-on-the-Set-2.1.0-Setup-win-x64.exe`, autoriza la instalación y abre **Quiet on the Set** desde el menú Inicio. El instalador incorpora .NET, ofrece español e inglés y funciona sin conexión. Windows puede mostrar un aviso porque el instalador de prueba carece de firma digital.
- Con el **ZIP**, extrae la carpeta completa y abre `QuietOnTheSetUI.exe`. Puedes usar el modo de escritorio desde una cuenta estándar.
- Si quieres preparar tu propia copia, consulta los pasos de [Compilar y empaquetar](#compilar-y-empaquetar).

Para fijar el máximo, ajusta **Límite general** y pulsa **Bloquear límite**. La contraseña de escritorio es opcional. Si eliges una, escríbela en ambos campos y vuelve a introducirla para desbloquear. Al cerrar o minimizar la ventana, el límite se mantiene mientras la aplicación siga en ejecución. Puedes volver a abrirla desde el icono de la bandeja.

## Salidas, horarios y bandeja

**Límite por salida…** guarda el máximo para el dispositivo multimedia que aparece en ese momento. Por ejemplo, puedes limitar los altavoces al 50 % y unos auriculares Bluetooth al 25 %. El límite general se usa en las salidas que carecen de un máximo propio. Si desconectas una salida, la aplicación vuelve a buscar la que Windows seleccione como predeterminada.

En **Horarios…** puedes activar tres franjas independientes, **Mañana**, **Tarde** y **Noche**. Puedes usar el formato de 12 o 24 horas. Una franja nocturna de **22:00 a 06:00** cruza medianoche sin dividirse en dos. Las franjas activas tienen un inicio y un fin distintos y pueden ser consecutivas. El máximo de una franja solo reduce el límite que ya corresponda al dispositivo.

En **Preferencias…** puedes abrir la interfaz al iniciar sesión, iniciarla en segundo plano u ocultar sus avisos. Si ocultas el icono de la bandeja, **Ctrl + Alt + Mayús + Q** vuelve a abrir la ventana. Usa **Cambiar atajo…** para elegir tu combinación. Si Windows no puede registrar el atajo al arrancar, la aplicación mantiene visible el icono de la bandeja.

La ventana principal reúne los controles de volumen, los horarios y el bloqueo. **Preferencias…** se abre aparte y permite elegir español o inglés, seguir el idioma de Windows y cambiar la apariencia a clara, oscura o la del sistema. El idioma cambia en el momento. Para aplicar una apariencia nueva, sal de la aplicación y vuelve a abrirla. **Acerca de y contacto…** muestra la versión, los datos de contacto y los repositorios del proyecto.

El icono de la app y de la bandeja cambia con el estado de bloqueo. La interfaz se ajusta al área de trabajo de Windows y solo usa desplazamiento si los controles no caben en la pantalla.

## Servicio administrado y desinstalación

Usa **Servicio administrado…** si quieres que el límite empiece con Windows y siga funcionando aunque la interfaz esté cerrada. Desde ahí puedes instalar el servicio, publicar los límites y horarios y consultar qué máximo está aplicando. Una cuenta estándar puede consultar su estado. Windows pide autorización administrativa para instalarlo o gestionarlo.

El arranque de la interfaz al iniciar sesión puede convivir con el servicio. Mientras haya un servicio registrado, la interfaz deja el control del volumen en sus manos. Si pausas o detienes el servicio, el limitador de escritorio sigue suspendido hasta que el servicio se reanude o se desinstale.

Puedes establecer o restablecer la **clave administrada** con permisos de administrador. Una vez configurada, se pide al pausar el servicio o aplicarle cambios. Restablecerla conserva los límites, los horarios y el estado del servicio. Es una clave independiente de la contraseña opcional de escritorio.

Para quitar la aplicación instalada, abre **Configuración de Windows → Aplicaciones → Quiet on the Set → Desinstalar**. Autoriza la operación mediante UAC si Windows lo solicita. El desinstalador intenta retirar primero el servicio que usa esa misma copia. Si no puede retirarlo, cancela la operación para conservar sus archivos. El [modo administrado](MODO-ADMINISTRADO.md) explica cómo instalar el servicio desde el ZIP y qué hacer si ya tienes otra copia registrada.

## Diagnóstico y recuperación

**Preferencias → Registro de diagnóstico…** permite activar un registro de eventos o un registro detallado. Los registros están desactivados inicialmente. Puedes consultar la carpeta desde el diálogo y activar el mismo nivel para el servicio al publicar su configuración. Si necesitas comparar qué ocurre en la sesión estándar y como `SYSTEM`, sigue la [guía de diagnóstico](DIAGNOSTICO-WINDOWS.md).

Las preferencias de escritorio se guardan en `%LOCALAPPDATA%\QuietOnTheSetUI\settings.json`. La app guarda además una copia de respaldo. Si el archivo principal se daña y la copia está disponible, la app la recupera. Si la configuración existente resulta ilegible y no hay una copia utilizable, el modo de escritorio aplica un límite de recuperación del 25 % y muestra un aviso. La política del servicio se guarda aparte en `ProgramData`. La aplicación también puede importar las preferencias compatibles de versiones anteriores.

Con la ventana oculta y el registro apagado, la interfaz consulta el audio cuando necesita aplicar un límite o actualizar su estado. El servicio pausado deja de comprobar el audio y la cola de diagnóstico se crea al activar el registro. Aún no hay cifras de consumo de CPU o RAM verificadas en Windows.

## Opciones al ejecutar

Estas opciones afectan a la sesión actual. Puedes escribirlas sin prefijo o con `-`, `--` o `/`.

| Opción | Qué hace |
| --- | --- |
| `lock` | Arranca con el límite de escritorio bloqueado. |
| `maxvol=50` | Selecciona temporalmente el 50 % como máximo de escritorio. Mientras se usa este valor, sustituye el límite general y el de la salida. Las franjas activas aún pueden reducirlo. |
| `min` | Arranca en segundo plano. |
| `quiet` | Silencia los avisos de la bandeja durante esa sesión. |

```powershell
.\QuietOnTheSetUI.exe -lock -maxvol=40 -min -quiet
```

## Compilar y empaquetar

Desde la raíz del repositorio, con el **SDK de .NET 10**, ejecuta estos comandos en Windows.

```powershell
dotnet test QuietOnTheSet.Tests/QuietOnTheSet.Tests.csproj -c Release
dotnet publish QuietOnTheSetUI/QuietOnTheSetUI.csproj -c Release -r win-x64 --self-contained -o artifacts/win-x64
```

Para armar el instalador, usa **NSIS 3.11 o posterior** y **Python 3**. Pasa la carpeta publicada en el paso anterior y deja `makensis` en el PATH, o indica su ruta con `--makensis`. El ejecutable se guarda en `artifacts/installer`. El repositorio también conserva el script de Inno Setup.

```powershell
python installer/build_installer.py artifacts/win-x64
```

Si necesitas una salida más pequeña y el equipo ya tiene **.NET Desktop Runtime 10 x64**, puedes generar una distribución dependiente del runtime con `--self-contained false` y otra carpeta de salida. El instalador NSIS actual usa la publicación completa.

La última compilación de prueba pasó **56 pruebas automatizadas**. Se comprobó la instalación y desinstalación sin servicio activo en Wine. Sigue pendiente probar en Windows el instalador con un servicio activo, el aviso de UAC, el restablecimiento de clave y distintos niveles de escala de pantalla.

## Créditos

Esta versión es el fork de **Nehemias Velasquez**. El sitio web y el contacto de WhatsApp también están en **Acerca de y contacto…**. [Sitio web](https://ofertastecnologicas.com.co/) · [Fork actual](https://github.com/nehe009/quiet-on-the-set)

El proyecto parte de **Quiet on the Set**, de Troy Larson, y del fork de RenOfHeavens. [Proyecto original](https://github.com/troylar/quiet-on-the-set) · [Fork de RenOfHeavens](https://github.com/RenOfHeavens/quiet-on-the-set) · [Licencia MIT](LICENSE)
