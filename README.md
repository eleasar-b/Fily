# Fily

Fily is a self-hosted file sharing and collaboration platform for Kubernetes, built to run highly
available from the first release. Almost every capability (database, blob storage, caching,
eventing, identity, UI) is a plug-in, loaded with [Splicer](https://github.com/eleasar-b/splicer).

Status: early development.

## Repository layout

| Path | What |
| --- | --- |
| `src/EByte.Fily.Host` | The ASP.NET Core host: loads plug-ins, serves their APIs and UI files, health probes |
| `tests/EByte.Fily.Host.Tests` | Tests of the host |

## Run it

```sh
dotnet test                                   # .NET 11 SDK
dotnet run --project src/EByte.Fily.Host
curl localhost:5000/healthz/live              # liveness probe
curl localhost:5000/healthz/ready             # readiness probe
```

The host loads every plug-in folder below `Fily:PluginDirectory` (default: `plugins` next to the
app). Without that folder it starts with no plug-ins.
