# Household · Noticias

[English](README.md) · **Español** · [Construcción de imágenes](.github/workflows/images.yml)

Lector autoalojado de RSS y anuncios de Steam. El estado de lectura queda guardado en el servidor y se comparte entre los dispositivos que usan el lector web. La primera versión es un piloto para un lector, con tres feeds RSS y dos juegos de Steam.

| Contenedor | Función | Imagen de GHCR |
| --- | --- | --- |
| `household-news-api` | API ASP.NET Core 10, recolector y datos persistentes en SQLite | `ghcr.io/david-h-afonso/household-news-api:0.1.0` |
| `household-news-web` | Lector adaptable con autenticación y proxy nginx | `ghcr.io/david-h-afonso/household-news-web:0.1.0` |

El lector llega a la API por una red Docker dedicada. Noticias no depende de la API, el front ni las bases de datos de Household.

## Arrancar con las imágenes publicadas

En un host Linux con Docker Compose y `htpasswd`, crea un archivo de autenticación fuera del repositorio. `htpasswd` te pedirá la contraseña:

```bash
install -d -m 700 "$HOME/.config/household-news"
export NEWS_HTPASSWD_PATH="$HOME/.config/household-news/news.htpasswd"
test -e "$NEWS_HTPASSWD_PATH" || htpasswd -cB "$NEWS_HTPASSWD_PATH" reader
chmod 644 "$NEWS_HTPASSWD_PATH"
docker compose -p household-news -f casaos/news.compose.yml up -d --wait
```

El directorio privado protege los hashes en el host. El montaje de solo lectura permite a nginx leer el archivo dentro del contenedor. Abre **`http://127.0.0.1:6094`** en el host e inicia sesión. Para leer desde el móvil, usa un proxy HTTPS privado o una VPN; el puerto queda limitado al host por defecto. `/healthz` comprueba la salud; el lector, `/api/` y `/rss.xml` requieren autenticación.

El [workflow de `main`](.github/workflows/images.yml) construye y comprueba las dos imágenes Linux/amd64 antes de publicarlas en GHCR. Crea una etiqueta de versión a partir de `Api/Household.News.csproj` y otra con el SHA del commit. GitHub puede crear los paquetes como privados: en ese caso, usa una sesión autorizada en el registro para descargarlos. El workflow no despliega ningún servidor.

## Configuración y comprobación

- El catálogo inicial vive en [`Api/sources.json`](Api/sources.json): Eurogamer.es, GamingOnLinux, el blog de Factorio y los anuncios de Portal y Factorio. Para cambiar el catálogo, monta otro archivo de solo lectura y define `News__CatalogPath`. Al editarlo, conserva los IDs de las fuentes.
- **Actualizar lista** vuelve a leer los artículos guardados. El recolector consulta los proveedores en segundo plano. Abrir una noticia o pulsar **Marcar leída** guarda el estado; **Marcar sin leer** lo revierte. `/rss.xml` ofrece los titulares; un lector RSS externo no comparte esas marcas.
- `NEWS_COLLECT=false` desactiva las consultas en pruebas aisladas. `NEWS_API_IMAGE` y `NEWS_WEB_IMAGE` permiten elegir otras referencias de imagen, por ejemplo un digest ya comprobado.

```bash
dotnet build Api/Household.News.csproj -c Release
node --check Web/reader.js
```

## Añadir a una app Household existente en CasaOS

Usa [`casaos/news.compose.yml`](casaos/news.compose.yml) para incorporar los dos servicios, su red y su propio volumen. Para una instalación de Household con sus dos servicios habituales, [`casaos/prepare_compose.py`](casaos/prepare_compose.py) genera un candidato de reemplazo en un directorio privado con Python y PyYAML. Conserva los metadatos `x-casaos`, los nombres y los montajes existentes, y retira únicamente los ajustes heredados o redundantes que reconoce. El preparador no escribe el Compose activo ni despliega la app.

Valida en privado el original y el candidato con `docker compose config`. Conserva el Compose anterior del proyecto y los digests de sus imágenes antes de sustituirlo. Los datos de Noticias quedan en su volumen; actualizar el lector no requiere mover los datos de Household.
