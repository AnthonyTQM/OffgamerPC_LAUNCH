# Microsoft Store

Este launcher esta preparado para subirse a Microsoft Store usando la ruta de aplicaciones Win32 con instalador propio (`MSI/EXE`).

Se eligio esta via porque el launcher depende de comportamiento clasico de escritorio:

- Escribe y limpia claves de Steam en `HKCU`.
- Genera accesos directos con argumentos de linea de comandos.
- Necesita conservar semantica Win32 completa sin virtualizacion de MSIX.

## Generar el instalador

Desde la raiz del proyecto ejecuta:

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\build-installer.ps1
```

El MSI final se deja en:

```text
artifacts\installer\
```

## Publicacion recomendada

En Partner Center crea una publicacion de tipo Win32 y sube el MSI generado.

Puntos a revisar antes de enviar:

- Version del instalador actualizada.
- Icono y capturas de la ficha de Store.
- Comando silencioso validado si Partner Center lo solicita.
- Prueba limpia de instalacion, actualizacion y desinstalacion.
