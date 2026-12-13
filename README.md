# Fily

Fily is a self-hosted file sharing and collaboration platform for Kubernetes, built to run highly
available from the first release. Almost every capability (database, blob storage, caching,
eventing, identity, UI) is a plug-in, loaded with [Splicer](https://github.com/eleasar-b/splicer).

Status: early development.

## Repository layout

| Path | What |
| --- | --- |
| `src/EByte.Fily.Contracts` | Interfaces between the host and the plug-ins: metadata store, blob store, leases, upload handler |
| `src/EByte.Fily.Host` | The ASP.NET Core host: loads plug-ins, tus uploads, health probes |
| `plugins/EByte.Fily.Plugins.Files` | Folders and files: the file tree, its HTTP API, turning finished uploads into files |
| `plugins/EByte.Fily.Plugins.PostgreSql` | Metadata store (EF Core, migrations applied at start) and leases (advisory locks) on PostgreSQL |
| `plugins/EByte.Fily.Plugins.FileSystemBlobs` | Blob store on a folder (development, or a ReadWriteMany volume) |
| `tests/EByte.Fily.Host.Tests` | Tests of the host, with fake stores and with the real plug-ins |

## Run it

Needs the .NET 11 SDK and, for the PostgreSQL tests and local runs, a PostgreSQL database
(`Host=localhost;Username=fily;Password=fily;Database=fily` in `appsettings.Development.json`).

```sh
FILY_TEST_POSTGRES="Host=localhost;Username=fily;Password=fily;Database=fily" dotnet test
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/EByte.Fily.Host
curl localhost:5000/healthz/ready
curl localhost:5000/api/files/folders/root
```

Without `FILY_TEST_POSTGRES` the tests that need PostgreSQL are skipped.

Every plug-in copies itself into `artifacts/plugins` when it is built. The host loads every plug-in
folder below `Fily:PluginDirectory` (default: `plugins` next to the app; in Development
`artifacts/plugins`). Without that folder it starts with no plug-ins.

## Database migrations

The PostgreSQL plug-in applies its EF Core migrations when it starts; EF Core locks the database
while it migrates, so pods that start together do not race. To add one after changing the model:

```sh
dotnet tool install -g dotnet-ef
eng/add-migration.sh <MigrationName>
```

## HTTP API (development, no authentication yet)

| Method and path | What |
| --- | --- |
| `GET /api/files/folders/root` | The root folder |
| `GET /api/files/folders/{id}/children` | A folder's folders and files |
| `POST /api/files/folders/{id}/children` `{"name": "..."}` | Creates a folder |
| `GET /api/files/{id}/content` | Downloads a file |
| `/api/uploads` | [tus 1.0](https://tus.io/protocols/resumable-upload) endpoint of the host. The files plug-in checks and completes uploads: metadata `filename` (required), `parentId` (default: root). A taken name gets a number: `report (2).pdf`. |

Any pod can continue any upload: the upload's state lives in PostgreSQL and the blob store, and a
lease (a PostgreSQL advisory lock) makes sure only one pod writes to an upload at a time.
