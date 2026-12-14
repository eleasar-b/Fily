# Fily

Fily is a self-hosted file sharing and collaboration platform for Kubernetes, built to run highly
available from the first release. Almost every capability (database, blob storage, caching,
eventing, identity, UI) is a plug-in, loaded with [Splicer](https://github.com/eleasar-b/splicer).

Status: early development.

## Repository layout

| Path | What |
| --- | --- |
| `src/EByte.Fily.Contracts` | Interfaces between the host and the plug-ins: metadata store, blob store, leases, upload handler, sign-in provider |
| `src/EByte.Fily.Host` | The ASP.NET Core host: loads plug-ins, sessions, tus uploads, health probes, the web UI shell (`wwwroot`) |
| `plugins/EByte.Fily.Plugins.Files` | Folders and files: the file tree, its HTTP API, turning finished uploads into files, the Files app (`ui`, Lit and tus-js-client) |
| `plugins/EByte.Fily.Plugins.PostgreSql` | Metadata store (EF Core, migrations applied at start), leases (advisory locks) and Data Protection keys on PostgreSQL |
| `plugins/EByte.Fily.Plugins.Oidc` | Sign-in with an OpenID Connect identity provider |
| `plugins/EByte.Fily.Plugins.FileSystemBlobs` | Blob store on a folder (development, or a ReadWriteMany volume) |
| `plugins/EByte.Fily.Plugins.S3Blobs` | Blob store in an S3 bucket (Amazon S3, MinIO, Ceph, SeaweedFS, Garage) |
| `tests/EByte.Fily.Host.Tests` | Tests of the host, with fake stores and with the real plug-ins |
| `Dockerfile` | The image: host plus built-in plug-ins in `/app/plugins` |
| `charts/fily` | Helm chart |
| `eng/kind` | End-to-end test on a kind cluster |
| `eng/dev` | PostgreSQL and Keycloak for local development (Docker Compose) |
| `.github` | CI (build, tests, kind test, image and chart publishing) and Dependabot |

## Run it

Needs the .NET 11 SDK, Node.js 22 (the build runs `npm install` and `vite build` for plug-in
frontends) and, for the PostgreSQL and S3 tests and local runs, Docker for a PostgreSQL database, a
Keycloak and a SeaweedFS as S3 server (`eng/dev/compose.yaml`; `appsettings.Development.json`
points at PostgreSQL and Keycloak).

```sh
docker compose -f eng/dev/compose.yaml up -d
FILY_TEST_POSTGRES="Host=localhost;Username=fily;Password=fily;Database=fily" \
  FILY_TEST_S3=http://fily:fily-secret@localhost:8333/fily dotnet test
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/EByte.Fily.Host
# web UI: http://localhost:5000/, sign in as demo / demo
curl localhost:5000/healthz/ready
```

Without `FILY_TEST_POSTGRES` the tests that need PostgreSQL are skipped, without `FILY_TEST_S3`
the tests of the S3 blob store.

Every plug-in copies itself into `artifacts/plugins` when it is built. The host loads every plug-in
folder below `Fily:PluginDirectory` (default: `plugins` next to the app; in Development
`artifacts/plugins`). Without that folder it starts with no plug-ins.

## Kubernetes

```sh
docker build -t fily .
# A trial with the bundled Keycloak; reach Fily and Keycloak at these URLs (port-forward, ingress)
helm install fily charts/fily --set image.repository=fily --set image.tag=latest \
  --set url=http://localhost:8080 --set keycloak.enabled=true --set keycloak.url=http://localhost:8081
kubectl port-forward svc/fily 8080:80 & kubectl port-forward svc/fily-keycloak 8081:8080 &
kubectl get secret fily-keycloak -o jsonpath='{.data.demoPassword}' | base64 -d   # user demo
```

The chart runs two Fily pods behind one service, with startup, liveness and readiness probes
(`/healthz/live`, `/healthz/ready`) and a disruption budget that keeps one pod up during node
drains. Every pod can serve every request, including the next part of an upload another pod
started. What the pods share:

- **PostgreSQL** for metadata, leases and the Data Protection keys that protect session cookies,
  so a session works on every pod. By default the chart runs a single PostgreSQL pod, fine
  for development and trials. In production give a connection string in a secret
  (`database.existingSecret`, key `connectionString`, and `postgresql.enabled=false`), and set
  `tcp_keepalives_idle=10`, `tcp_keepalives_interval=5` and `tcp_keepalives_count=3` on the server,
  so the leases of a pod on a lost node free up within about 25 seconds.
- **A blob store** for file content (`blobs.store`, see [Blob stores](#blob-stores)): an S3
  bucket (`s3`), or a volume every pod mounts (`fileSystem`, the default), which with more than
  one node must be ReadWriteMany (NFS, CephFS, a cloud file share).

Sign-in needs an OpenID Connect identity provider (see [Sign-in](#sign-in)): `oidc.authority`
and a secret with the client secret (`oidc.existingSecret`, key `clientSecret`), or
`keycloak.enabled=true` for a bundled Keycloak (development and trials only).

`eng/kind/test.sh` builds the image, installs the chart with Keycloak on a kind cluster, signs in
through Keycloak's login form, starts a tus upload, kills every pod while a part is on the wire,
finishes the upload on the new pods with the same session, compares the file and signs out. With
`--blobs s3` it stores the file in a SeaweedFS in the cluster instead of a volume. CI runs both
for every pull request.

### Blob stores

The image holds both blob store plug-ins; `Fily:BlobStore` (the chart sets it from `blobs.store`)
names the one in use, `Fily.FileSystemBlobs` (the default) or `Fily.S3Blobs`.

The S3 plug-in (`Fily:S3Blobs:*`, chart `blobs.s3.*`) needs an existing bucket. Without
`AccessKey` and `SecretKey` it uses the AWS SDK's default credentials, such as IAM roles for
service accounts. An upload is an S3 multipart upload straight into the blob's key
`blobs/<id>`. S3 parts are at least 5 MiB, but a tus request can end anywhere, so the bytes after
the last full part wait in a tail object `uploads/<id>/tail-<part>` until the next request fills
the part. Nothing lives on a pod, so any pod can continue any upload, also after a pod died
mid-request. An upload has at most 10,000 parts: the default part size of 16 MiB
(`PartSizeMiB`, 5 to 512) allows files up to 160 GiB; each upload request holds one part in
memory. Add a lifecycle rule to the bucket that
aborts incomplete multipart uploads after some days, for uploads nobody finishes.

## CI

Every pull request runs these jobs. Make them required checks for `main` in a branch ruleset (for a
private repository this needs GitHub Pro):

| Job | What it checks |
| --- | --- |
| Lint and scan | `dotnet format --verify-no-changes`, ESLint on the Files app (`npm run lint`), `helm lint` and kubeconform on the rendered chart, Trivy on the npm dependencies |
| Build and test | `dotnet test` against PostgreSQL and SeaweedFS (S3), with a coverage report on the run's summary page |
| Kubernetes (kind) | `eng/kind/test.sh`, once with each blob store |
| Image | Builds the image for `linux/amd64` and `linux/arm64`; Trivy on the image, including the NuGet packages of the host and the plug-ins |

Trivy fails a build on critical findings that have a fix; the log lists the high ones too.

## Images and releases

Once all jobs pass, CI publishes the image to `ghcr.io/eleasar-b/fily`, with an SBOM and a build
provenance attestation, signed keylessly with cosign:

| Trigger | Image tags | Helm chart |
| --- | --- | --- |
| Push to `main` | `main`, `sha-<commit>` | not published |
| Tag `v1.2.3` | `1.2.3`, `1.2`, `latest` | `oci://ghcr.io/eleasar-b/charts/fily`, version `1.2.3` |
| Tag `v1.2.3-rc.1` | `1.2.3-rc.1` | version `1.2.3-rc.1` |

To release, set `version` in `charts/fily/Chart.yaml` to the new version on `main`, then push the
tag (`git tag v1.2.3 && git push origin v1.2.3`). CI refuses a tag that does not match the chart's
version. The published chart's `appVersion` is the tag's version, so it installs the matching image:

```sh
helm install fily oci://ghcr.io/eleasar-b/charts/fily --version 1.2.3
```

The chart is signed the same way. To check a signature:

```sh
cosign verify ghcr.io/eleasar-b/fily:1.2.3 \
  --certificate-identity-regexp '^https://github.com/eleasar-b/Fily/' \
  --certificate-oidc-issuer https://token.actions.githubusercontent.com
```

While the repository is private, its packages are private too: give the cluster an image pull
secret for `ghcr.io` (`imagePullSecrets`), or make the packages public in their settings.

## Database migrations

The PostgreSQL plug-in applies its EF Core migrations when it starts; EF Core locks the database
while it migrates, so pods that start together do not race. To add one after changing the model:

```sh
dotnet tool install -g dotnet-ef
eng/add-migration.sh <MigrationName>
```

## Sign-in

Fily has no accounts of its own: people sign in with an OpenID Connect identity provider (Keycloak,
Entra ID, Authentik, ...). Every page and API needs a session, except the health probes and the
shell's own files. Pages without one go to the identity provider; API calls get 401.

- **The host** keeps the session in a cookie (`fily_session`, HttpOnly, SameSite=Lax, 8 hours,
  sliding, and at most 24 hours after sign-in, so access revoked at the identity provider ends within a
  day). Its Data Protection keys come from a store plug-in (PostgreSQL), so every pod reads every
  pod's cookies.
- **A sign-in provider plug-in** (`ISignInProvider`) starts and ends sessions. The OIDC plug-in runs
  ASP.NET Core's OpenID Connect handler: authorization code flow with PKCE, the code returned in the
  query (works over plain HTTP in development), only the id token kept in the session for sign-out.
  A plug-in for local accounts could implement the same contract later.

| Setting | What |
| --- | --- |
| `Fily:Oidc:Authority` | The issuer URL, such as `https://login.example.com/realms/fily` |
| `Fily:Oidc:ClientId` / `Fily:Oidc:ClientSecret` | A confidential client with the redirect URI `<Fily URL>/signin-oidc` and the post-logout redirect URI `<Fily URL>/signout-callback-oidc` |
| `Fily:Oidc:RequireHttpsMetadata` | `false` allows an HTTP authority (development only) |

The plug-in stops the pod at start when the authority or the client id is missing. Behind a proxy
that ends TLS, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` so the redirect URI uses `https`.

## Web UI

The host serves a small shell (`src/EByte.Fily.Host/wwwroot`): top bar, navigation, the design
tokens and the `fy-*` component styles. Every plug-in with a frontend brings its own app as a
JavaScript module; the shell finds them through `GET /api/shell/apps` and imports each one. The
browser paths of the shell are client routes: the host answers them with `index.html`.

A plug-in gets a frontend like the Files plug-in does:

1. `<SplicerNpmBuild>true</SplicerNpmBuild>` in the project: the build runs `npm run build`, which
   writes the module into `wwwroot`. Splicer serves that folder at `/apps/{plug-in key in lower case}/`.
2. `[assembly: SplicerWebPlugin(FrontendEntry = "index.js")]` names the module.
3. The module registers itself with the shell through `window.fily`:

| Member | What |
| --- | --- |
| `fily.styles` | A `CSSStyleSheet` with the design system; add it to a shadow root (`adoptedStyleSheets`) so the app looks like the rest |
| `fily.registerNavigation({path, label, icon, element})` | Adds a navigation entry; on paths below `path` the shell shows the custom element `element` and sets its `route` property to the rest of the path |
| `fily.navigate(path)` | Changes the page without reloading; plain same-origin links do this too |
| `fily.user` | The signed-in person: `{subject, name, email}` |

The other extension points (file actions, New menu, file viewers) come later.

## HTTP API

Every call needs a session (see [Sign-in](#sign-in)).

| Method and path | What |
| --- | --- |
| `GET /api/me` | The signed-in person: `subject`, `name`, `email` |
| `POST /auth/sign-out` | Ends the session here and at the identity provider |
| `GET /api/files/folders/root` | The root folder |
| `GET /api/files/folders/{id}/children` | A folder's folders and files |
| `POST /api/files/folders/{id}/children` `{"name": "..."}` | Creates a folder |
| `GET /api/files/{id}/content` | Downloads a file |
| `GET /api/shell/apps` | The plug-in frontends for the web UI |
| `/api/uploads` | [tus 1.0](https://tus.io/protocols/resumable-upload) endpoint of the host. The files plug-in checks and completes uploads: metadata `filename` (required), `parentId` (default: root). A taken name gets a number: `report (2).pdf`. |

Any pod can continue any upload: the upload's state lives in PostgreSQL and the blob store, and a
lease (a PostgreSQL advisory lock) makes sure only one pod writes to an upload at a time.
