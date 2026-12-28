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
- **No minimal APIs**: HTTP endpoints are controller actions (`[ApiController]`), not `MapGet`/`MapPost`
  lambdas, in the host as well as in plug-ins. The build enforces this (FILY0002).
- **Controllers get their services through constructor injection**, not `[FromServices]` on action
  parameters; a controller is created per request anyway, so a service only one action needs costs nothing extra.
- **No lambdas for "normal" methods**: logic lives in named methods. Lambdas are for short inline
  expressions only (LINQ, a one-line callback); never as an endpoint handler or a `Func`/`Action`
  variable that stands in for a method.
- **No top-level statements**: `Program` is a class with a `Main` method. The build enforces this (IDE0211).
- **No "DTO"**: never use the term DTO (or a `Dto` suffix) in names, comments or docs. Name API shapes
  by their HTTP role: `...Response` for what an endpoint returns, `...Request` for a body the client
  sends, no suffix when the name is clear without one. Not `...Contract`: it clashes with the
  `EByte.Fily.Contracts` namespace.
- **Expected errors are `ProblemException`s** with a declared `ProblemType` (stable code, English sentence without
  ids or code names); everything else that is thrown is a bug and answers 500. No `Problem(...)` results and no
  exception filters. Every action names the errors it answers with in `[ProducesProblems]`; tests fail on a missing one.
- **XML documentation** on at least every public and protected member. The build enforces this.
- **Deliberate access modifiers.** Default to `internal` or `private`; seal classes not designed for inheritance.
- **Aim for files under about 300 lines**, split by responsibility, never only to save lines.
- Follow the official
  [.NET C# coding conventions](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions).

## Commits

Commit messages follow [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/):
`<type>(<optional scope>): <summary>`, such as `feat(users): add the admin API for groups` or
`fix(uploads): keep the quota lock until the session is stored`. Types: `feat`, `fix`, `refactor`,
`perf`, `test`, `docs`, `build`, `ci`, `chore`; a breaking change gets `!` after the type or scope.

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
- **No other plug-in gets its own database connection, `DbContext`, schema or migrations**, and none
  references a database provider package or runs SQL. Other plug-ins persist only through contracts
  that every database plug-in implements.

Core platform data (file tree, grants, quotas, leases, event bus) keeps its specific contracts in
the database plug-in. Feature data (e.g. settings, share links) is to move onto a generic,
planned contract, `IPluginDataStore`:

- A plug-in declares collections (`DataCollection<T>`): a key plus typed indexed fields, optionally
  unique. Items come back as `StoredItem<T>` (key, version, value).
- Operations: get, put with optimistic concurrency on the version, delete, query filtered and
  sorted only on declared indexed fields with cursor paging, count, and an atomic batch within one
  plug-in. No joins or free aggregations.
- The database plug-in creates one real table per collection (typed indexed columns, JSON body,
  version), named from the plug-in key and the collection, so a plug-in sees only its own data. It
  adds new indexed columns itself; plug-ins migrate the shape of their items themselves.

A `DbContext` per plug-in was rejected: its migrations are provider-specific, the rules above could
not be enforced, every plug-in would depend on a provider, and diffing models at run time relies on
internal EF Core API and turns renames into drop and add.

## Build and test

```sh
dotnet test   # .NET 11 SDK
```
