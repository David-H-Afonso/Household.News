# Household · Noticias

[English](README.md) · **Español** · [Construcción de imágenes](.github/workflows/images.yml)

Lector autoalojado de RSS y anuncios de Steam con formato de periódico. Se abre en `/noticias` con la cuenta y la sesión de Household. La lectura, los guardados, el interés y las notas privadas se guardan por cuenta y aparecen en los demás navegadores.

| Contenedor | Función | Imagen de GHCR |
| --- | --- | --- |
| `household-news-api` | API ASP.NET Core 10, recolector y datos persistentes en SQLite | `ghcr.io/david-h-afonso/household-news-api:0.10.2` |
| `household-news-web` | Recursos del lector editorial y proxy nginx | `ghcr.io/david-h-afonso/household-news-web:0.10.2` |

El recolector y el volumen de Noticias son propios. **Household Front 2.5.0 o posterior** abre `/noticias` y usa el token de la sesión en peticiones al mismo dominio; la API de Noticias lo verifica con `/auth/me` de Household. La recolección sigue funcionando sin Household. Se usa una red propia para Noticias y `household-net` para comunicar ambas aplicaciones. No se comparte la base de Household ni su clave de firma, y no hay un segundo login.

## Arrancar con las imágenes publicadas

Añade [`casaos/news.compose.yml`](casaos/news.compose.yml) al proyecto Compose de Household. Abre **`/noticias` en el mismo dominio HTTPS de Household**. El puerto local `6094` se usa para comprobar el servicio. La API y `/rss.xml` requieren el token de Household; el lector permite descargar el RSS con la sesión abierta.

**Juegos y tecnología** es la edición principal. **Actualidad española** tiene su propia pestaña (`/noticias/?edicion=espana`) y feed (`/rss.xml?edition=espana`). Para asignar una fuente a Actualidad añade `"edition": "espana"`; los catálogos anteriores se conservan en `portada`. Con Household Front 2.6.0 o posterior, **Añadir a inicio** instala o ayuda a crear un icono que abre `/noticias/` directamente.

El [workflow de `main`](.github/workflows/images.yml) construye y comprueba las dos imágenes Linux/amd64 antes de publicarlas en GHCR. Crea una etiqueta de versión a partir de `Api/Household.News.csproj` y otra con el SHA del commit. GitHub puede crear los paquetes como privados: en ese caso, usa una sesión autorizada en el registro para descargarlos. El workflow no despliega ningún servidor.

## Configuración y comprobación

Al actualizar, cada cuenta empieza sin RSS suscritos. Steam sigue funcionando como antes. En **Ajustes → RSS** puedes elegir medios del directorio o añadir un RSS HTTPS público. La importación JSON admite nuevas definiciones en `customFeeds` (`name`, `url`, `edition`, sin `id` para una fuente nueva). Cada edición se pliega y se selecciona en bloque por separado. Quitar un medio no borra el historial ni las valoraciones. Las imágenes de RSS se obtienen mediante la API autenticada, con comprobación de red pública, redirecciones y tamaño; el navegador no contacta directamente con los servidores de imágenes. Si un medio deniega la petición al servidor, se muestra la marca de la fuente en vez de una fotografía. Las portadas de RSS personales siguen limitadas a la cuenta suscrita.

**Ajustes → Copias** permite descargar y restaurar una copia privada de la cuenta (hasta 8 MiB para restaurar). Restaura los dos perfiles y combina los estados de los artículos con los existentes; las marcas de artículos que falten se aplican si se vuelven a recolectar. Solo deben usarse URL de RSS públicas, sin tokens. Para copiar la instalación completa, ejecuta `python3 casaos/backup_news.py /ruta/privada/de/copias` en el servidor. Hace una instantánea online de SQLite, comprueba su integridad y guarda el catálogo bajo su bloqueo con los SHA-256. No guardes las copias junto a la base activa. Para restaurar una instalación, detén Noticias; para revertir solo la imagen, conserva la base actual.

- [`Api/sources.json`](Api/sources.json) es un catálogo de ejemplo. Para cambiarlo, monta otro archivo de solo lectura y define `News__CatalogPath`. Conserva los IDs de las fuentes. `dotnet Household.News.dll catalog-check` imprime el SHA-256 que está cargado si se ejecuta **dentro del contenedor de la API**.
- Para cargar un RSS descargado, usa `dotnet Household.News.dll import-rss <id-de-fuente> <archivo.xml>` dentro del contenedor de la API, con la fuente activa y el archivo disponible. Inserta las entradas nuevas sin reemplazar artículos existentes ni registrar una consulta en línea como correcta.
- **Actualizar titulares** consulta los RSS disponibles de la pestaña y recarga la lista. Respeta las pausas por error o limitación y no acelera las consultas de Steam. Las tarjetas tienen el mismo tamaño y el orden sigue siendo por fecha. Nintenderos usa la portada declarada en la página cuando el RSS no trae una imagen propia; Steam usa la portada del juego si el anuncio no tiene imagen.
- Abrir un titular en el lector lo marca como leído y guarda la primera y última apertura por cuenta. Marcarlo como no leído no borra esas fechas. **Me interesa** guarda el artículo. **No me interesa** también lo guarda con su valoración, pero solo para esa cuenta atenúa la fila en la lista del lector hasta la próxima recarga o consulta de fuentes, y la excluye de PhoneBox y del RSS. Se puede deshacer inmediatamente. No se elimina de la base ni afecta a otros usuarios. La nota privada es opcional y editable. Usa la API de copia en línea de SQLite para incluir cambios confirmados en WAL; comprueba con `PRAGMA integrity_check` y guarda la copia cifrada.
- **PhoneBox (opcional):** `News__PhoneBoxConfigPath` apunta a un JSON privado montado de solo lectura con `ownerId`, `webhookUrl`, `webhookToken` y `certificateSha256`. Sin ese archivo no se publica nada. El receptor debe ser un webhook HTTPS privado de PhoneBox en `/api/push/household-news`; el certificado está fijado por SHA-256. El panel recibe solo titulares de la edición principal, sus marcas y un identificador de acción; nunca recibe notas, contraseñas ni tokens. La acción local `phonebox-open <id>` solo se ejecuta en el contenedor tras un toque explícito, registra la apertura para la cuenta configurada y devuelve un enlace público. No expone un endpoint de escritura sin sesión.
- `NEWS_PUBLIC_URL` es la URL HTTPS de Household acabada en `/noticias`, usada en el RSS. `NEWS_HOUSEHOLD_SESSION_URL` define el `/auth/me` de confianza; el valor por defecto apunta a la API de Household por la red de Docker. `NEWS_COLLECT=false` desactiva consultas en pruebas. `NEWS_API_IMAGE` y `NEWS_WEB_IMAGE` permiten fijar digests.

La imagen de la fuente FitGirl en `Web/assets/fitgirl-repacks.jpg` fue aportada por el usuario; no se han verificado independientemente su origen ni sus condiciones de reutilización.

```bash
dotnet build Api/Household.News.csproj -c Release
dotnet run --project tests/BridgeTests.csproj -c Release
node --check Web/reader.js
```

## Añadir a una app Household existente en CasaOS

Para un Household con sus dos servicios habituales, [`casaos/prepare_compose.py`](casaos/prepare_compose.py) genera un candidato privado con Python y PyYAML; conserva `x-casaos`, nombres y montajes. Si Noticias ya está instalada, actualiza ambos servicios en la misma ficha, añade el acceso a `household-net`, conserva el montaje del catálogo y el volumen, y retira el montaje `htpasswd`. Se puede mantener la URL anterior como redirección a `/noticias` de Household.

Valida ambos Compose con `docker compose config` y copia la SQLite de Noticias antes de aplicar el cambio. Para traspasar las marcas antiguas de leído, usa `NEWS_LEGACY_READER_USER_ID` con el ID confirmado del lector de Household. La importación se hace una vez y conserva las filas originales; sin un ID no se asigna la lectura a otra cuenta. No es necesario mover los datos de Household.

## Pendiente: revisión y filtros

Diseñar una vista para revisar guardados, «Me interesa», «No me interesa» y notas, con filtros por fuente y fecha. Ya se guardan el artículo, la fecha de guardado, el interés y la nota por cuenta. La portada mantiene el orden cronológico y el filtro de no leídas; los artículos no interesantes se conservan en SQLite pero no aparecen en la lista activa.
