#!/usr/bin/env bash
# Adds an EF Core migration to the PostgreSQL plug-in: eng/add-migration.sh <Name>
# Needs the dotnet-ef tool (dotnet tool install -g dotnet-ef). Builds a separate configuration
# with the design-time package, so nothing of it reaches the plug-in folder.
set -euo pipefail
name="${1:?usage: eng/add-migration.sh <MigrationName>}"
root="$(cd "$(dirname "$0")/.." && pwd)"
project="$root/plugins/EByte.Fily.Plugins.PostgreSql"

dotnet build "$project" -c EfDesign
# The plug-in compiles against these without copying them; the design-time tool needs them next to it.
output="$project/bin/EfDesign/net11.0"
cp "$root/src/EByte.Fily.Contracts/bin/EfDesign/net11.0/EByte.Fily.Contracts.dll" "$output/"
cp "$(find ~/.nuget/packages/ebyte.splicer.abstractions -name EByte.Splicer.Abstractions.dll -path '*net11.0*' | sort | tail -1)" "$output/"
dotnet ef migrations add "$name" --project "$project" --configuration EfDesign --no-build --output-dir Migrations
