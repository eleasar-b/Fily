# Fily: rules for contributors (humans and AI agents)

Fily is a self-hosted file platform for Kubernetes that runs highly available from the first
release. Almost every capability is a plug-in loaded with [Splicer](https://github.com/eleasar-b/splicer).

## Language

Everything in this repository is written in English: code, comments, XML docs, README and docs,
exception messages, test names, commit messages and pull requests.

## Code rules

- **One type per file**, named after the type; this includes nested helper types.
- **Namespaces start with `EByte` and mirror the folders.** The project folder is the root
  namespace (`src/EByte.Fily.Host`), each subfolder adds a segment (`Hosting` is
  `EByte.Fily.Host.Hosting`). The build enforces this (IDE0130). Prefer more folders over flat projects.
- **Variable names follow the type name**: `HttpClient httpClient`, not `client`. Conventions that
  stay: `ex` for exceptions, `e` for event args, `IServiceCollection services`,
  `IEndpointRouteBuilder endpoints`, short lambda parameters, collections and primitives named after their role.
- **Private fields are `_camelCase`**, static ones too; no `s_` or `t_` prefixes. Constants stay PascalCase.
- **Methods have block bodies**: no expression-bodied methods, constructors, operators or local
  functions. LINQ with lambdas is fine; expression-bodied properties stay allowed.
- **XML documentation** on at least every public and protected member. The build enforces this.
- **Deliberate access modifiers.** Default to `internal` or `private`; seal classes not designed for inheritance.
- **Aim for files under about 300 lines**, split by responsibility, never only to save lines.
- Follow the official
  [.NET C# coding conventions](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions).

## High availability

No pod keeps state another pod needs: no local files beyond temp space, shared state only through
plug-in contracts (metadata store, blob store, cache, leases, event bus). See the architecture
document for the full rules.

## Database neutrality

PostgreSQL is the only database today, but the data model must stay portable so that another store
plug-in (e.g. MySQL) and an offline migration tool between stores stay possible:

- **Timestamps are UTC**: `DateTimeOffset` (or `DateTime` of kind UTC), never local time.
- **No database-specific types in contracts or shared models**: no `jsonb`, arrays, `tsvector` or
  PostgreSQL enums in `EByte.Fily.Contracts` or anything another plug-in sees.
- **Data is touched only through store contracts.** Only the database plug-in (today
  `EByte.Fily.Plugins.PostgreSql`) contains database-specific code: its own SQL, migrations and
  provider types, behind the store contracts. It uses EF Core with a provider-neutral model, so a
  future generic exporter can open the same `DbContext` with two providers and copy the entities.
- **No other plug-in runs its own SQL or uses database-specific types**, and none touches another
  plug-in's tables.

## Build and test

```sh
dotnet test   # .NET 11 SDK
```
