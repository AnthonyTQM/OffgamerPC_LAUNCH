# Downloadable Fixes Source

Cada fix va en su propia carpeta:

```text
tools/downloadable-fixes-source/
  rdr2-es-latam/
    metadata.json
    content/
      archivos del fix...
```

`metadata.json` minimo:

```json
{
  "title": "Traduccion Espanol LATAM",
  "gameName": "Red Dead Redemption 2",
  "version": "1.0.0"
}
```

Campos opcionales:

```json
{
  "title": "Traduccion Espanol LATAM",
  "gameName": "Red Dead Redemption 2",
  "version": "1.0.0",
  "category": "translation",
  "description": "Paquete de traduccion legal.",
  "steamAppId": "1174180",
  "installSubdirectory": "",
  "requiredRelativePaths": [
    "RDR2.exe",
    "x64"
  ]
}
```

Notas:

- `steamAppId`: si lo pones, el launcher intenta detectar automaticamente la carpeta del juego en Steam.
- `requiredRelativePaths`: archivos o carpetas que deben existir dentro del juego para validar que la ruta elegida es correcta.
- `installSubdirectory`: subcarpeta relativa dentro del juego donde se copian los archivos del fix. Si lo dejas vacio, copia sobre la raiz del juego.
