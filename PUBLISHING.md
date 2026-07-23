# Publicacion y actualizaciones

## Privacidad

Los archivos `loginusers.vdf`, `config.vdf`, ajustes, tokens y respaldos no forman
parte del programa publicado. El launcher los guarda por usuario en:

```text
%LOCALAPPDATA%\OffgamerPC_LAUNCH\
```

En particular, los VDF quedan en:

```text
%LOCALAPPDATA%\OffgamerPC_LAUNCH\backups\steam-vdf\
```

El `.gitignore` de la raiz bloquea respaldos, archivos VDF, secretos, logs,
compilaciones e instaladores para evitar que se agreguen accidentalmente.

## Repositorio requerido

El repositorio que contiene los Releases debe ser publico para que el launcher
pueda consultar y descargar actualizaciones sin incluir credenciales de GitHub.
El codigo puede mantenerse en otro repositorio privado si se desea, pero en ese
caso el flujo de publicacion debe copiar los MSI y sus huellas a un repositorio
publico de descargas.

La URL predeterminada es:

```text
https://github.com/AnthonyTQM/OffgamerPC_LAUNCH
```

GitHub Actions reemplaza esa URL por la del repositorio donde se ejecuta el flujo,
por lo que un cambio de nombre del repositorio no requiere modificar el codigo.

## Primera publicacion

1. Crear en GitHub el repositorio `OffgamerPC_LAUNCH`.
2. Subir este proyecto a la rama `main`.
3. Confirmar que el flujo `Validar proyecto` termina correctamente.
4. Crear y subir una etiqueta igual a la version del archivo
   `OffgamerPC_LAUNCH/OffgamerPC_LAUNCH.csproj`.

Para la version actual:

```powershell
git tag v1.0.14
git push origin main
git push origin v1.0.14
```

La etiqueta inicia el flujo `Publicar actualizacion`, que:

1. Ejecuta las pruebas.
2. Genera el MSI y el ZIP portable.
3. Genera una huella SHA-256 para cada archivo.
4. Crea el GitHub Release.

## Publicaciones posteriores

Ejemplo para publicar `1.0.15`:

```powershell
.\OffgamerPC_LAUNCH\tools\set-version.ps1 -Version 1.0.15
git add .
git commit -m "Publicar version 1.0.15"
git push origin main
git tag v1.0.15
git push origin v1.0.15
```

Los launchers instalados consultan la ultima version estable al abrirse. El usuario
tambien puede comprobarla manualmente desde Ajustes. Antes de ejecutar el MSI, el
launcher verifica su huella SHA-256 y bloquea cualquier archivo modificado.

## Reglas que no deben romperse

- La etiqueta debe tener formato `vX.Y.Z` y coincidir con el `.csproj`.
- No publicar un MSI sin su archivo `.msi.sha256`.
- No reutilizar una etiqueta para contenidos distintos.
- No agregar tokens personales de GitHub al programa.
- No mover ni borrar `%LOCALAPPDATA%\OffgamerPC_LAUNCH` durante una actualizacion.
