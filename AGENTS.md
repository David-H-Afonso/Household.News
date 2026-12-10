# Repository instructions

- Start with `README.md` and `README.es.md`. The collector and reader are built as separate images. Keep `Api` independent from Household and keep the API on the reader's private Docker network.
- Preserve article IDs and reading state when updating feeds. Verify the API with `dotnet build Api/Household.News.csproj -c Release` and the reader with `node --check Web/reader.js`.
- Commit source and public example feeds only. Keep the authentication file, live Compose files, databases and personal catalogs outside the repository. `casaos/prepare_compose.py` only materializes a private candidate; live CasaOS changes are a separate operation.
