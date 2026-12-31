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
| `plugins/EByte.Fily.Plugins.Notifications` | Keeps the notifications of each person, with their HTTP API and the bell in the top bar |
| `plugins/EByte.Fily.Plugins.Settings` | The settings page's API: shows and saves the settings plug-ins declare |
| `plugins/EByte.Fily.Plugins.Smtp` | Sends mail through an SMTP server, with a test mail from the settings page |
| `plugins/EByte.Fily.Plugins.ApiDocs` | The API page for administrators: an OpenAPI document of the host and the loaded plug-ins, shown in Swagger UI (`ui`) |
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

In Development the host creates its key encryption key in `artifacts/data/keys/kek` (see
[Data Protection keys](#data-protection-keys)); keep it as long as the database.

Without `FILY_TEST_POSTGRES` the tests that need PostgreSQL are skipped, without `FILY_TEST_S3`
the tests of the S3 blob store.

Every plug-in copies itself into `artifacts/plugins` when it is built. The host loads every plug-in
folder below `Fily:PluginDirectory` (default: `plugins` next to the app; in Development
`artifacts/plugins`). Without that folder it starts with no plug-ins.

## Plug-in stages

Fily loads its plug-ins in two phases. A plug-in that marks itself with
`[assembly: FilyPlugin(Stage = PluginStage.Infrastructure)]` loads first: the database (metadata and
user stores, leases, event bus, plug-in data, Data Protection keys) and the blob stores. Then Fily
checks its roles (below) and stops with a message that lists every problem if one is not filled.
Only then do the other plug-ins, feature plug-ins such as Files and OIDC, load.

### Roles

A role is a contract interface marked `[FilyRole(key, name, cardinality)]`: `Fily.MetadataStore`,
`Fily.EventBus`, `Fily.PluginData` and `Fily.BlobStore` take exactly one plug-in, `Fily.SignIn` at
least one, `Fily.Search` any number. Plug-ins declare nothing: Splicer reads from their files, without
loading them, which role interfaces a plug-in implements (provides) and which its public constructors
take (needs: `T` required, `T?` or `IEnumerable<T>` optional). Plug-ins get role services only by
constructor injection, never with `GetService`, so the scan sees every need; the analyzer
`EByte.Fily.Analyzers` (error `FILY0001`, on in every plug-in project) enforces this. The same analyzer
reports Minimal API endpoints (error `FILY0002`, also on in the host): HTTP endpoints are controllers.

When several plug-ins can fill a role that takes exactly one, the setting `Fily:Roles:<key>` picks one
(the key's dots become colons, for example `Fily:Roles:Fily:BlobStore`, environment variable
`Fily__Roles__Fily__BlobStore`); with one candidate no setting is needed. The others stay switched off
and the plug-ins page shows them as disabled with the reason. A plug-in may define its own roles the
same way on interfaces it exports; if nothing provides such a role, only the plug-ins that need it
fail. The plug-ins page lists every role, who provides it and who needs it (`GET
/api/admin/plugins/roles`), and refuses to unload the last plug-in of a role something still needs.

The roles that take exactly one plug-in are Fily's infrastructure roles. Once the infrastructure
plug-ins have loaded, the host binds every interface of those roles to the chosen plug-in's service;
nothing lists them by hand, so a new interface with `[FilyRole]` is bound and checked at start like
the others. Until then the host's container holds a proxy per interface, which host code and plug-ins
take in their constructors. Two markers change that: `[HostOnly]` keeps an interface away from
plug-ins (the plug-in states, every plug-in's data, the Data Protection keys), and `[ProvidedByHost]`
marks one the host builds itself (each plug-in's own `IPluginDataStore`).

Infrastructure plug-ins are never unloaded while Fily runs, so the host keeps their stores; a new
version needs a restart. Settings they read only at start come from the deployment alone (see
[Settings](#settings)).
Feature plug-ins may be unloaded and reloaded at any time and must keep working when that happens.

### Loading and unloading while Fily runs

Administrators unload, load and reload feature plug-ins on the plug-ins page (API below). The choice
is kept per plug-in id in the database (`IPluginStateStore`, PostgreSQL), so an unloaded plug-in
stays unloaded after a restart and on new pods. A change goes out as `plugins.changed` on the event
bus; every pod applies it, waits until an unloaded plug-in's memory is freed, and reports what runs
on it. Pods also apply and report every 30 seconds, which catches events they missed; a pod that has
not reported for two minutes is left out. Unloading a plug-in unloads the plug-ins that need it, and
loading it brings them back. Loading only starts plug-ins that are installed; new ones still come
with the deployment.

- Infrastructure plug-ins cannot be unloaded or reloaded (409).
- `Fily:Plugins:Disabled` (chart: `plugins.disabled`) switches plug-ins off by key, such as
  `EByte.Fily.WebDav,Other.Plugin`; administrators cannot load them (409). This also works for
  infrastructure plug-ins Fily does not use, such as `EByte.Fily.BlobStore.S3` with the file system
  blob store;
  switching off one that Fily needs (the database, the chosen blob store) stops the start.
- The last plug-in that signs people in cannot be unloaded (409), so someone can still sign in.
- A feature plug-in that fails, at start or while Fily runs, is shown as failed and Fily runs
  without it; Load or Reload tries again. Only if that leaves no plug-in that signs people in does
  the start stop, so a broken rollout halts instead of serving an instance nobody can use.
- Each pod reports under `Fily:InstanceName`, by default the host name (in Kubernetes the pod's name).

## Settings

Plug-ins read their settings with `IConfiguration` and `IOptions`, as before. Administrators can
also change them on the settings page; the deployment still wins. From lowest to highest:

1. The default: the initial value of the property in the plug-in's settings class
2. `appsettings.json`
3. The settings page (stored by the database plug-in, secrets encrypted with Data Protection)
4. Environment variables (`Fily__S3Blobs__Bucket`) and the command line

Administrators find the page under Administration > Settings, one panel per section with its own
Save. A value the deployment sets is locked on the page, which names the environment variable. A plug-in
declares what the page shows with attributes on its settings class:

```csharp
[Settings("Fily:Mail", Title = "Mail")]
public sealed class MailOptions
{
    [Setting("SMTP server")]
    public string Host { get; set; } = "";

    [Setting("Port"), Range(1, 65535)]
    public int Port { get; set; } = 587;

    [Setting("Password"), Secret]
    public string Password { get; set; } = "";

    [Setting("Worker threads"), RequiresRestart]
    public int Workers { get; set; } = 2;
}
```

- `[Secret]`: never sent to the browser; an empty field keeps the saved value.
- `[RequiresRestart]`: read only at start. Saving it reloads the feature plug-in on every pod.
- `[Bootstrap]`: only the deployment sets it; the page shows it read-only with its variable.
- `[VisibleWhen(nameof(RequiresSignIn), true)]`: shown only while another setting of the class has
  that value, such as user name and password only when the SMTP server needs sign-in. A hidden
  setting keeps its saved value; the plug-in decides with the switch whether to use it.
- `[SettingsAction("Send test mail", "/api/ebyte.fily.mail.smtp/mail/test")]` on the class: a button in the section that posts to
  one of the plug-in's own actions and shows the text of its `SettingsActionResponse`, or the error. It works with the
  saved values.
- Data annotations (`[Range]`, `[Required]`, ...) are checked before anything is saved, and so are
  rules over several settings in `IValidatableObject.Validate` once each setting is valid on its
  own. Hidden settings (`[VisibleWhen]`) are not checked.

**Rule: a setting whose wrong value can lock the installation out is `[Bootstrap]`.** That covers
every infrastructure connection and its credentials: database, blob store endpoint, bucket, key
prefix and keys, the identity provider, the admin group. Nobody could fix such a value on the page
afterwards. Rotate those secrets with the Kubernetes Secret or secret manager. For the same reason,
a `[RequiresRestart]` setting of an infrastructure plug-in counts as `[Bootstrap]`: infrastructure
plug-ins are never reloaded.

Saving a section is all or nothing. The pod that saves raises the settings' version, applies the
values and tells the other pods over the event bus; a pod also reloads the settings after its bus
connection comes back, so it never misses a change.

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

- **PostgreSQL** for metadata, leases, the event bus (see [Event bus](#event-bus)) and the Data
  Protection keys that protect session cookies, so a session works on every pod. The keys are
  stored encrypted with a key encryption key from a secret every pod mounts (see
  [Data Protection keys](#data-protection-keys)). By default the chart runs a single PostgreSQL pod, fine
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

The image holds both blob store plug-ins; `Fily:Roles:Fily:BlobStore` (the chart sets it from
`blobs.store`) names the one in use, `EByte.Fily.BlobStore.FileSystem` (the default) or
`EByte.Fily.BlobStore.S3`.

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

### Revoked certificates

Fily refuses the identity provider, the S3 service and the mail server if their TLS certificate is
revoked. It also refuses them if it cannot find out: the certificate names no
revocation list (CRL or OCSP), or its address cannot be reached from the pods. If your certificate
authority publishes none, turn the check off for that connection. The chart takes the variables in
`extraEnv`:

| Connection | Turn the check off with |
| --- | --- |
| OpenID Connect | `Fily__Oidc__CheckCertificateRevocation=false` |
| S3 | `Fily__S3Blobs__CheckCertificateRevocation=false` |
| Mail server | the setting on the Settings page, or `Fily__Smtp__CheckCertificateRevocation=false` |

For PostgreSQL the connection string decides: `SSL Mode=VerifyFull;Check Certificate Revocation=true`
turns the check on. Without them, Npgsql accepts every certificate, also a revoked one.

### Event bus

Plug-ins send small notices to every pod through `IEventBus` (inject it): publish JSON of
at most 4 KiB on a topic such as `settings.changed`, subscribe to a topic. `Fily:Roles:Fily:EventBus`
names the plug-in that provides the bus when more than one does; today only the database plug-in's
bus exists, which for PostgreSQL is LISTEN/NOTIFY on one extra connection per pod, so no further service is needed.

Delivery is at most once: a pod whose bus connection is down misses the events of that time. The
bus therefore signals every (re)connection (`SubscribeConnected`), and a consumer reloads its state
there, for example by comparing a version number in the database. Events are not part of a
database transaction: publish after the commit. A feature plug-in's subscriptions end when the
plug-in is unloaded.

## Behind a reverse proxy

Fily speaks plain HTTP on port 8080 and expects a reverse proxy that ends TLS in front of it: a
Kubernetes ingress, Traefik, Caddy, nginx, HAProxy or a cloud load balancer. Two settings make it
see the request the way the browser sent it:

| Setting | What |
| --- | --- |
| `Fily:Url` | The URL people open Fily at, such as `https://files.example.com` (no path: Fily runs at the root of its host). Every request then counts as sent to this scheme and host, whatever the proxy forwards, so cookies get the `Secure` flag and sign-in builds its redirect URIs with it. The chart sets it from `url`. |
| `Fily:TrustedProxies` | IP addresses and networks of proxies whose `X-Forwarded-For`, `X-Forwarded-Proto` and `X-Forwarded-Host` headers Fily believes, comma-separated, such as `10.0.0.0/8, 192.168.1.10`. Loopback is always trusted. Along a chain of trusted proxies (CDN, then ingress) the client is the first address that is not one of them. Chart: `trustedProxies`. |

`Fily:Url` is enough for cookies and sign-in, and needs no trust in headers. `Fily:TrustedProxies`
adds the real client address (logs) and, without `Fily:Url`, scheme and host from the headers. List
only proxies that set those headers themselves and drop what the client sent: Traefik, Caddy and
ingress-nginx do; with plain nginx set `proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;`,
`X-Forwarded-Proto $scheme` and `X-Forwarded-Host $host`. In Kubernetes the ingress controller's
pods are the proxies, so list the cluster's pod network (such as `10.244.0.0/16`). The standard
`Forwarded` header (RFC 7239) is not read; every common proxy sends the `X-Forwarded-*` ones. Do
not set `ASPNETCORE_FORWARDEDHEADERS_ENABLED`: it believes those headers from anyone.

```sh
# One container behind a proxy on the same Docker network
docker run -e Fily__Url=https://files.example.com -e Fily__TrustedProxies=172.16.0.0/12 ... ghcr.io/eleasar-b/fily
```

## CI

Every pull request runs these jobs. Make them required checks for `main` in a branch ruleset (for a
private repository this needs GitHub Pro):

| Job | What it checks |
| --- | --- |
| Lint, build and test | `dotnet format --verify-no-changes`, ESLint on the Files app and the API page (`npm run lint`), `helm lint` and kubeconform on the rendered chart, Trivy on the npm dependencies; `dotnet test` against PostgreSQL and SeaweedFS (S3), with a coverage report on the run's summary page |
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
  sliding). While a session is used, the host asks the identity provider every 15 minutes whether it
  is still valid, so access revoked there ends within 15 minutes, and a session lasts as long as the
  identity provider allows. A visible web UI tab calls `GET /api/session/heartbeat` every 5 minutes (a hidden one does not, so a forgotten tab still idles out), which
  checks after 10 minutes already, so the session stays alive and the check never delays a click or
  an upload. Its Data Protection keys come from a store plug-in (PostgreSQL), so every pod reads
  every pod's cookies.
- **A sign-in provider plug-in** (`ISignInProvider`) starts and ends sessions. The OIDC plug-in runs
  ASP.NET Core's OpenID Connect handler: authorization code flow with PKCE, the code returned in the
  query (works over plain HTTP in development). A plug-in for local accounts could implement the
  same contract later. It asks for `offline_access`, keeps the id token and the refresh token in the
  session and checks the session with the refresh token: the session ends when the identity provider
  answers `invalid_grant` (token revoked, person disabled), and stays when the identity provider
  cannot be reached. With `offline_access` the session does not end when the browser session at the
  identity provider idles out (Keycloak: "Offline Session Idle", 30 days by default). Sign-out
  revokes the refresh token at the identity provider's `revocation_endpoint` and signs out there.
  Pods may refresh the same session at the same moment, so do not turn on refresh token rotation
  for Fily's client. An identity provider that issues no refresh token cannot be asked; its
  sessions end only when idle.

| Setting | What |
| --- | --- |
| `Fily:Oidc:Authority` | The issuer URL, such as `https://login.example.com/realms/fily` |
| `Fily:Oidc:ClientId` / `Fily:Oidc:ClientSecret` | A confidential client with the redirect URI `<Fily URL>/signin-oidc` and the post-logout redirect URI `<Fily URL>/signout-callback-oidc` |
| `Fily:Oidc:RequireHttpsMetadata` | `false` allows an HTTP authority (development only) |
| `Fily:Oidc:CheckCertificateRevocation` | Default `true`: refuses an identity provider whose certificate is revoked or cannot be checked (see [Revoked certificates](#revoked-certificates)) |
| `Fily:Oidc:AccountPageUrl` | Optional page where people change their name, email or password, such as `https://login.example.com/realms/fily/account`; My account links to it. Editable on the Settings page |

The plug-in stops the pod at start when the authority or the client id is missing. Behind a proxy
that ends TLS, set `Fily:Url` (see [Behind a reverse proxy](#behind-a-reverse-proxy)) so the
redirect URI uses `https`.

## Data Protection keys

ASP.NET Core Data Protection keys protect the session cookie, the password cookie of share links and,
later, secrets that administrators store in the settings. All pods share them through the key store
plug-in (PostgreSQL). Before a key is stored, the host encrypts it with AES-256-GCM under a key
encryption key (KEK) that is never in the database, so a copy of the database or a backup is not
enough to forge sessions or read secrets. The KEK is a bootstrap setting: it comes only from an
environment variable or a mounted file, never from the database or the web UI.

| Setting | What |
| --- | --- |
| `Fily:DataProtection:KeyEncryptionKey` | The KEK: 32 random bytes in Base64 (`openssl rand -base64 32`) |
| `Fily:DataProtection:KeyEncryptionKeyFile` | Or a file that holds it, such as a mounted secret |
| `Fily:DataProtection:GenerateKeyEncryptionKey` | `true`: create `KeyEncryptionKeyFile` (mode 600) if it is missing. For a single container only |
| `Fily:DataProtection:PreviousKeyEncryptionKeys` | Earlier KEKs, comma-separated, that only decrypt keys stored before a rotation |

- **Without a KEK Fily does not start**, and says which setting is missing; it never falls back to
  storing keys unencrypted. It also does not start when a key in use is encrypted with a KEK it
  does not have (a wrong key, or a previous key left out after a rotation), because it would
  otherwise make new keys and lose every session and stored secret.
- **Kubernetes:** every pod needs the same KEK, so it comes from a secret
  (`dataProtection.existingSecret`, key `keyEncryptionKey`). Without one the chart creates the secret
  `<release>-data-protection` once and keeps it on upgrades and on uninstall. GitOps tools that
  render without a cluster (Argo CD, `helm template`) cannot look it up and would make a new KEK on
  every render: give `existingSecret` there. Never turn on `GenerateKeyEncryptionKey` in
  Kubernetes, or every pod could end up with its own KEK.
- **A single container:** `-e Fily__DataProtection__GenerateKeyEncryptionKey=true -e
  Fily__DataProtection__KeyEncryptionKeyFile=/data/keys/kek` with a volume on `/data`. The first
  start writes a random KEK there and logs a warning to back it up.
- **Back the KEK up apart from the database.** Without it the stored keys cannot be read: everyone
  has to sign in again, and stored secrets are lost.
- **Rotation:** make the new KEK the current one and move the old one to
  `PreviousKeyEncryptionKeys` (chart: key `previousKeyEncryptionKeys` in the same secret), then
  restart the pods (`kubectl rollout restart deployment/<release>-fily`). At start Fily makes a new
  default key under the new KEK at once; older keys stay readable with the previous KEK. Keep the
  previous KEK as long as data protected with the older keys must stay readable: they are never
  re-encrypted. During the rollout, pods still on the old KEK cannot read sessions that new pods
  started.
- **Upgrade from a version that stored keys unencrypted:** the old keys stay readable, so sessions
  continue. At the first start Fily makes a new encrypted key the default at once, so nothing new
  is protected with an unencrypted key, and it deletes the unencrypted keys once they have expired
  (90 days after they were made; checked at every start and once a day). A pod of the old version
  that still runs during a rolling update does not know the new key until it is replaced, so a
  session started on a new pod may be asked to sign in again there once.

Why not `ProtectKeysWithCertificate`: an X.509 certificate works too, but end users would have to
create and mount a PFX, and on Linux decryption needs every older certificate passed in again. A
random 256-bit key is one environment variable, fits a Kubernetes secret, and rotation is a second
setting.

## Accounts, access and quotas

- **Accounts.** The first request of a new person creates their account, keyed by the sign-in
  plug-in (such as `EByte.Fily.SignIn.Oidc`) and that plug-in's id for the person (its external id; OpenID
  Connect: `sub`). Later requests keep name, email and groups (the `groups` claim) in step with the
  session. Each session (one session cookie) is recorded with when it started, when it was last
  used (at most every 5 minutes) and the client's User-Agent; the account's last activity is the
  latest of its sessions. Sign-out removes the session, and sessions unused for 8 hours are removed
  hourly. Members of `Fily:Users:AdminGroup` (default `fily-admins`) are
  administrators. Accounts live in the user store plug-in (`IUserStore`, PostgreSQL).
- **Spaces.** Every account has its own home folder; everything below it belongs to the account
  and counts against its quota. Upgrading from 0.1 deletes the files stored so far: they had no
  owner. Their blobs stay in the blob store; start with an empty one to get the space back.
- **Access.** The owner may do everything. Others need a grant on the folder or file, or on a
  folder above it: `Read` (view, download), `Write` (also upload, create folders), `Share` (also
  share links), `Manage` (also change access). Grants go to a person or to a group of the
  identity provider. For each person or group the grant closest to the node counts; someone in
  several groups gets the highest. Folders and files a person may not read answer 404, missing
  rights 403. Administrators manage accounts, not other people's files.
- **Quotas.** Per account: the default quota `Fily:Users:DefaultQuota` (such as `50Gi` or `500G`, as in Kubernetes; empty: no limit;
  also on the settings page, where a change applies at once), its own quota, or no limit. A tus
  upload is checked when it starts, against the files and the unfinished uploads (sent bytes in the
  last 24 hours) of the target folder's owner, so an upload into a shared folder counts against the
  owner. The check and the new upload are one step across all pods (a PostgreSQL advisory lock per
  owner); an upload that does not fit gets 507 before any byte is sent. Only the person who started
  an upload can continue it, and only while it is active: 24 hours without bytes and it answers 404,
  and the client starts over. Once an hour one pod discards such uploads and their bytes.
- **Disabled accounts** get 403 on every request.
- **Administration API** (administrators only): `GET /api/admin/users/summary` (counts, storage,
  default quota), `GET /api/admin/users?segment=all|admins|nearQuota|disabled&q=&cursor=&limit=`
  (paged by name; near quota means 90 % of the quota or more), `GET /api/admin/users/{id}`,
  `PUT /api/admin/users/{id}/quota` (`{"kind":"Default|Custom|NoLimit","bytes":…}`),
  `POST /api/admin/users/{id}/disable` and `/enable` (not yourself), `GET /api/admin/groups` (the
  groups any account has, with member count and their storage) and `GET /api/admin/groups/members?name=`.
- **Rename, move, copy, delete.** Taking a folder or file out of a folder (rename, move, delete)
  needs `Write` on that folder; putting one in (move, copy) needs `Write` on the target. Moves stay
  within one person's space (copy across spaces); the tree never gets a cycle, also when two pods move
  folders into each other at once. A copy shares the blobs of its source and counts against the target
  owner's quota (507 if it does not fit); grants and share links are not copied.
- **Trash.** Delete moves a folder or file to the trash: it disappears with everything below it (also
  from share links), frees its name, and keeps counting against the quota. The owner and the person who
  deleted it see it in their trash and can restore it (a taken name gets a number) or remove it for good.
  Once an hour one pod removes what is older than `Fily:Trash:RetentionDays` and deletes blobs that no
  node has used for an hour.
- **Replace.** A tus upload with the metadata `replace=<fileId>` (instead of `parentId`) replaces the
  file's content and needs `Write` on it; the file keeps its id, name, grants and share link. Only the
  growth needs room in the owner's quota. The old content is gone at once (no versions yet): its blob
  goes to the hourly cleanup. When upload names are taken, the web UI asks per file (or for all at once)
  whether to replace it or keep both; keep both is the default.
- **ZIP download.** `GET /api/ebyte.fily.files/zip?ids=…` (and `/api/ebyte.fily.files/public/{token}/zip?ids=…` for share
  links) streams folders and files as one ZIP archive: no temporary file, no compression, ZIP64 where
  an entry or the archive passes 4 GiB. It holds what the person could open one by one, never the
  trash, and at most 50,000 folders and files.
- **Thumbnails.** Plug-ins make them through the `IThumbnailGenerator` contract; the files plug-in keeps
  them and serves `GET /api/ebyte.fily.files/{id}/thumbnail` (and `/api/ebyte.fily.files/public/{token}/files/{id}/thumbnail`),
  and listings say per file whether it can have one (`hasThumbnail`). For each file the generators that
  can make one are asked highest priority first (ties by name); the first image (WebP, PNG or JPEG, at
  most 1 MiB) is kept. A thumbnail is made in the background right after an upload, or on the first
  request if that pod stopped first. It belongs to the content's blob: copies share it, a replace makes a
  new one, and the cleanup deletes it after its blob. It records which generators could make it, so a
  generator plug-in that is added or removed later leads to a new thumbnail (or none) at the next request.
  If every generator fails with an error, nothing is recorded and the pod tries again after 10 minutes. At most
  two thumbnails are made per pod at a time; a request that finds no free slot within 5 seconds answers
  503 `files.thumbnail-busy` and the UI shows the type icon.
  The built-in Thumbnails plug-in makes WebP thumbnails of at most 256 px, without metadata such as the
  GPS position: of JPEG, PNG, GIF, WebP, TIFF, AVIF and SVG files up to 256 MiB (libvips), the first page
  of PDF files up to 100 MiB (PDFium, reading only the blocks it needs from a temporary copy), the first lines of text and source files (bundled JetBrains Mono
  font), the cover picture of audio files (ATL) and the preview stored in OpenDocument files. Its native
  libraries ship for linux-x64 and linux-arm64; elsewhere it makes none. Files without a thumbnail show
  an icon of their type.
- **Share links.** People with `Share` access can create one public link per folder or file
  (`/s/{token}`, 128 random bits), with an optional password and expiry date. Anyone with the link
  can view and download the node and everything below it, without signing in; nothing outside it,
  and nothing below it where a closer grant leaves the creator less than `Share`.
  A link works only while it has not expired and its creator may still share the node, so taking
  that access away, or disabling the account, stops it. The right password sets a cookie for that
  link only, valid for 12 hours or until the password changes. Ten password attempts per link in
  five minutes, then 429 (counted per pod for now).

| Setting | What |
| --- | --- |
| `Fily:Users:AdminGroup` | The group whose members administer Fily; default `fily-admins`; deployment only (chart: `users.adminGroup`) |
| `Fily:Users:DefaultQuota` | The quota of accounts without their own, a number with an optional unit `k`, `M`, `G`, `T`, `P` (1000-based) or `Ki`, `Mi`, `Gi`, `Ti`, `Pi` (1024-based), such as `50Gi` or `500G`; empty for no limit; settings page or chart `users.defaultQuota` |
| `Fily:Trash:RetentionDays` | Days a deleted folder or file stays in the trash before it is removed for good; default 30 (chart: `trash.retentionDays`) |

The bundled Keycloak (chart and `eng/dev`) sends the `groups` claim and puts the demo user into
`fily-admins`. With another identity provider, add the groups to the id token or the userinfo
response, as names without a path.

## Web UI

The host serves a small shell (`src/EByte.Fily.Host/wwwroot`): top bar, navigation, the design
tokens and the `fy-*` component styles. Every plug-in with a frontend brings its own app as a
JavaScript module; the shell finds them through `GET /api/shell/apps` and imports each one. It
asks again after a change on the plug-ins page and whenever the tab becomes visible, and hides the
navigation entries of plug-ins that are no longer loaded. The
browser paths of the shell are client routes: the host answers them with `index.html`. Share
links (`/s/{token}`) get `share.html` instead, a public page without the shell that loads the Files
plug-in's `share.js`; plug-in frontends are served without sign-in for it, as they hold no data.

The bottom of the sidebar shows the signed-in person with a ring of their used storage; it opens a
menu with My account (`/account`: profile, storage split, this browser's session, and "Manage
account" when the sign-in plug-in reports an account page) and Sign out. The theme button in the top
bar cycles System, Light and Dark; the choice is kept per browser (`localStorage` key `fily.theme`,
applied by `/shell/theme.js`), and plug-in pages in a frame can read the same key.

A plug-in gets a frontend like the Files plug-in does:

1. `<SplicerNpmBuild>true</SplicerNpmBuild>` in the project: the build runs `npm run build`, which
   writes the module into `wwwroot`. Splicer serves that folder at `/apps/{plug-in key in lower case}/`.
   A small app needs no build: the settings and notifications plug-ins keep plain modules in `wwwroot`.
2. `[assembly: SplicerWebPlugin(FrontendEntry = "index.js")]` names the module.
3. The module registers itself with the shell through `window.fily`:

| Member | What |
| --- | --- |
| `fily.styles` | A `CSSStyleSheet` with the design system; add it to a shadow root (`adoptedStyleSheets`) so the app looks like the rest |
| `fily.registerNavigation({path, label, icon, element, section})` | Adds a navigation entry; on paths below `path` the shell shows the custom element `element` and sets its `route` property to the rest of the path. `section: "Administration"` puts it under that heading |
| `fily.registerTopBarItem({element})` | Adds the custom element `element` to the top bar, left of the theme button, such as the bell of the notifications plug-in |
| `fily.navigate(path)` | Changes the page without reloading; plain same-origin links do this too |
| `fily.copy(text, button)` | Copies to the clipboard (also on plain HTTP, where the browser has no Clipboard API) and confirms it on the button (green, its icon becomes a check that pops for 1.5 s) and to screen readers; every copy button uses it |
| `fily.toast(message, {kind})` | Shows a short plain text in the bottom left corner, for the result of an action that the page itself does not show. `kind: "error"` stays until closed; without it the message is a success and closes after 5 seconds. Problems with a field belong below that field, those in a dialog inside the dialog |
| `fily.request(path, {method, body})` | Calls the API: sends `body` as JSON, returns the JSON of the answer (or null) and sends the browser through sign-in when the session has ended. A failed call throws a `fily.ApiError` |
| `fily.ApiError` | `code`, `params`, `errors`, `status` and `traceId` as described in [HTTP API](#http-api), and `message`, the English text to show. Without an answer the code is `fily.offline`; an answer from a proxy has none. For requests sent another way: `new fily.ApiError(status, problemDetails)` |
| `fily.user` | The signed-in person as the page loaded, see `GET /api/me` |

```js
try {
  await fily.request(`/api/ebyte.fily.files/${id}`, { method: "PATCH", body: { name } });
} catch (error) {
  problem.textContent = error.message;
}
```

The public page of share links has no shell; there `fily` has only `request` and `ApiError`.

**Live updates.** A visible tab keeps `GET /api/events` open (Server-Sent Events), and a plug-in's backend tells the
tabs of accounts that something changed with `IClientEvents.RaiseAsync(userIds, "name")` (`EByte.Fily.Contracts.Messaging`),
whichever pod they are connected to. The shell dispatches it on `window` as `fily:name`. An event carries no data:
the frontend loads what changed through its API. It also loads on `fily:connected`, which comes after every
(re)connect, when events may have been missed. A plug-in that changes how much storage an account uses raises
`IClientEvents.StorageChanged` for the files' owner; the sidebar then shows the new usage. A reverse proxy must not
buffer this response; nginx follows the `X-Accel-Buffering` header that Fily sends.

A plug-in adds results to the search (the field in the top bar, reached with Ctrl+K or Cmd+K, and `GET /api/search`) by registering an
`ISearchProvider` (`EByte.Fily.Contracts.Search`) in its services. The host asks every provider and lists
their results one after the other; each provider decides itself what the person may see.

**Notifications.** A plug-in tells people about something that happened while they did something else with
`INotifier.NotifyAsync` (`EByte.Fily.Contracts.Notifications`), such as "Ada shared “Budget” with you" to a person or a
group. The host finds the people (never the one who caused it) and hands the notification to every plug-in with an
`INotificationChannel`. The Notifications plug-in keeps them for 90 days: `GET /api/ebyte.fily.notifications`,
`GET /api/ebyte.fily.notifications/unread-count`, `POST /api/ebyte.fily.notifications/read` with `{"ids": [...]}`, or `{}` for all, and
`DELETE /api/ebyte.fily.notifications/{id}`, or `DELETE /api/ebyte.fily.notifications` for all. When a person's notifications change, their
tabs get the event `fily:notifications-changed`. Like errors, a notification has a `code` to translate, its values in
`params` and an English `detail`. The host itself notifies people when their storage reaches 90 % of their quota
(`fily.storage-almost-full`) and when it is full (`fily.storage-full`).

**Mail.** `IMailSender` (`EByte.Fily.Contracts.Mail`) sends a plain text mail to one address, for mail that is not a
notification, such as a link to reset a password. `IsReady` says whether the settings are complete, so a feature that
needs mail can hide itself. The SMTP plug-in provides it; administrators set it up under Administration > Settings >
Mail, without a restart, and check it with "Send test mail", which goes to their own address. The deployment can set
the same values below `Fily:Smtp` (chart: `extraEnv`):

| Setting | What |
| --- | --- |
| `Fily:Smtp:Host` | The mail server; empty (default) for no mail |
| `Fily:Smtp:Port` | Default 587 |
| `Fily:Smtp:Encryption` | `StartTls` (default; fails if the server cannot), `Tls` (from the start, usually port 465) or `None` |
| `Fily:Smtp:CheckCertificateRevocation` | Default `true`: refuses a server whose certificate is revoked, or whose revocation list (CRL or OCSP) cannot be reached |
| `Fily:Smtp:RequiresSignIn`, `UserName`, `Password` | Whether the server wants a user name and password, and which; default no |
| `Fily:Smtp:SenderAddress`, `SenderName` | Where mail comes from; the address is required, the name is `Fily` by default |

The other extension points (file actions, New menu, file viewers) come later.

## HTTP API

Every call needs a session (see [Sign-in](#sign-in)), except those below `/api/ebyte.fily.files/public`.
Administrators find the API of the running installation, with the plug-ins loaded now, on the API
page (API documentation plug-in): `GET /api/ebyte.fily.apidocs/openapi.json` returns it as an OpenAPI 3.1
document, built anew for each request, so plug-ins loaded or unloaded since then show up or go away.
It leaves out the tus endpoint below.

A failed request answers with Problem Details (RFC 9457, `application/problem+json`). Clients act on `code`,
which never changes its meaning, and translate it; `detail` is the English sentence to show without a
translation, `params` holds the values in it, and `traceId` finds the request in the log. Wrong values list
their fields in `errors`:

```json
{
  "type": "urn:fily:problem:fily.invalid-input",
  "status": 400,
  "detail": "Some values are not valid.",
  "code": "fily.invalid-input",
  "errors": [
    { "field": "q", "code": "fily.search-text-length", "detail": "Search for 1 to 255 characters.", "params": { "max": 255 } }
  ],
  "traceId": "00-…"
}
```

A plug-in declares its errors as static `ProblemType` fields (`EByte.Fily.Contracts.Problems`), with codes that
start with its key in kebab case, and throws them from anywhere in a request:
`throw new ProblemException(FilesProblems.ParentAccessNeeded, new ProblemParameter("name", name))`. `FilyProblems` has
the general ones. Every action names the errors it answers with, also those of the services it calls:
`[ProducesProblems(typeof(FilesProblems), nameof(FilesProblems.NameTaken))]`, one attribute per class of errors. The
API page lists them for the operation, next to the few that every action may answer with (`FilyProblems.Always`).
When an action answers with a code it does not name, the host logs a warning, and Fily's own tests fail. Any other exception is a bug: it is logged and answers 500 `fily.unexpected`;
with `ASPNETCORE_ENVIRONMENT=Development` the answer also has the `exception` with its stack trace. Refused
uploads answer like this too; only errors of the tus protocol itself, such as a wrong offset, are plain text.

| Method and path | What |
| --- | --- |
| `GET /api/me` | The signed-in person: `id`, `name`, `email`, `isAdmin`, `groups`, `created`, `quotaBytes` (null for no limit), `storage` (`filesBytes`, `trashBytes`, `uploadBytes`, `totalBytes`), `sessions` (`id`, `created`, `lastActive`, `client`, `isCurrent`; this browser first), `accountPageUrl` |
| `DELETE /api/me/sessions/{id}` | Ends one of the person's sessions (404 if it is not theirs); that browser is signed out at its next request |
| `POST /auth/sign-out` | Ends the session here and at the identity provider |
| `GET /api/session/heartbeat` | Keeps the session alive and checks it at the identity provider (204) |
| `GET /api/directory?query=` | People and groups whose name (or email) contains the query, to give access to |
| `GET /api/admin/users` | Administrators: every account with groups, quota and used bytes, and the default quota |
| `PUT /api/admin/users/{id}` `{"quotaBytes": null, "isDisabled": false}` | Administrators: sets an account's own quota (`null`: the default) and disables or enables it |
| `POST /api/ebyte.fily.mail.smtp/mail/test` | Administrators: sends a test mail to their own address with the saved settings; 502 with the reason if the mail server does not take it |
| `GET /api/ebyte.fily.files/folders/root` | The signed-in person's home folder |
| `GET /api/ebyte.fily.files/folders/{id}` | A folder; every folder and file comes with `ownerId` and the caller's `access` |
| `GET /api/ebyte.fily.files/folders/{id}/path` | The folder and the folders above it that the caller may read, for breadcrumbs |
| `GET /api/ebyte.fily.files/folders/{id}/children` | A folder's folders and files |
| `POST /api/ebyte.fily.files/folders/{id}/children` `{"name": "..."}` | Creates a folder (`Write`) |
| `GET /api/search?q=` | What every plug-in's search provider finds for the caller (up to 50 each): `type`, `id`, `title`, `detail`, `icon`, `url`, `downloadName`. Files finds folders and files by name, own and shared; for admins the host also finds installed plug-ins (`type` `plugin`) |
| `GET /api/ebyte.fily.files/shared` | The folders and files others have given the caller access to |
| `GET /api/ebyte.fily.files/{id}/content` | Downloads a file |
| `GET /api/ebyte.fily.files/{id}/thumbnail` | A file's WebP thumbnail, or 404 `files.no-thumbnail` if it has none |
| `GET /api/ebyte.fily.files/{id}/access` | Owner and grants of a folder or file, inherited ones with the folder they come from (`Manage`) |
| `PUT /api/ebyte.fily.files/{id}/access` `{"principalKind": "User", "principalId": "...", "accessLevel": "Read"}` | Adds or changes a grant (`Manage`); `principalKind` `Group` takes a group name |
| `DELETE /api/ebyte.fily.files/{id}/access?principalKind=&principalId=` | Removes a grant (`Manage`) |
| `GET /api/ebyte.fily.files/{id}/link` | The share link of a folder or file: `path`, `expires`, `hasPassword` (`Share`); 204 if none |
| `PUT /api/ebyte.fily.files/{id}/link` `{"expires": null, "passwordRequired": true, "password": "..."}` | Creates the link or changes its settings, keeping its URL (`Share`); `password` `null` keeps the current one |
| `DELETE /api/ebyte.fily.files/{id}/link` | Removes the link (`Share`) |
| `GET /api/ebyte.fily.files/public/{token}` | Without sign-in: the shared node, who shared it, expiry, and whether the password is still needed |
| `POST /api/ebyte.fily.files/public/{token}/unlock` `{"password": "..."}` | Without sign-in: checks the password and sets the link's cookie (204, 403, 429) |
| `GET /api/ebyte.fily.files/public/{token}/folders/{id}` | Without sign-in: a folder in the link, with `path` from the shared folder and `children` |
| `GET /api/ebyte.fily.files/public/{token}/files/{id}/content` | Without sign-in: downloads a file in the link |
| `GET /api/ebyte.fily.files/public/{token}/files/{id}/thumbnail` | Without sign-in: a file's thumbnail |
| `GET /api/admin/plugins` | Administrators: every installed plug-in with `key`, `name`, `version`, `authors`, `description`, `stage`, whether it should be `loaded`, `lockedBy`, `unloadBlockedReason`, the `dependents` that go with it, the switched-off plug-ins it is `blockedBy`, its `settingsSection`, and its state on each pod (`instances`: `Loaded`, `Unloaded`, `Failed` with `error`, `Leaked`) |
| `POST /api/admin/plugins/{id}/unload` | Administrators: unloads a feature plug-in and its dependents on every pod (202; 409 when not allowed) |
| `POST /api/admin/plugins/{id}/load` | Administrators: loads a feature plug-in on every pod, or tries again after it failed (202; 409 when it needs a switched-off plug-in) |
| `POST /api/admin/plugins/{id}/reload` | Administrators: reloads a feature plug-in and its dependents on every pod from the same files (202) |
| `GET /api/ebyte.fily.settings` | Administrators: every setting the loaded plug-ins declare by section, with `value` (never for secrets), `source` (`Default`, `File`, `Ui`, `Deployment`), `lockedBy` and `environmentVariable` |
| `PUT /api/ebyte.fily.settings/{section}` `{"values": {"Fily:Mail:Port": "2525"}}` | Administrators: saves values of one section, all or none (204, or 400 with the settings' keys as `field` in `errors`); `null` resets one |
| `GET /api/shell/apps` | The plug-in frontends for the web UI |
| `/api/uploads` | [tus 1.0](https://tus.io/protocols/resumable-upload) endpoint of the host. The files plug-in checks and completes uploads: metadata `filename` (required), `parentId` (default: the uploader's home folder; needs `Write`). A taken name gets a number: `report (2).pdf`. |

Any pod can continue any upload: the upload's state lives in PostgreSQL and the blob store, and a
lease (a PostgreSQL advisory lock) makes sure only one pod writes to an upload at a time.
