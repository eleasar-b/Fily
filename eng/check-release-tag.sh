#!/usr/bin/env bash
# Checks a release tag: v1.2.3 or v1.2.3-rc.1, and the version without the suffix must be the
# chart's version in charts/fily/Chart.yaml. Usage: eng/check-release-tag.sh v1.2.3
set -euo pipefail
cd "$(dirname "$0")/.."

tag="${1:?usage: eng/check-release-tag.sh <tag>}"
if [[ ! "$tag" =~ ^v[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$ ]]; then
  echo "::error::Tag $tag is not a version tag such as v1.2.3 or v1.2.3-rc.1."
  exit 1
fi
version="${tag#v}"
chart="$(sed -n 's/^version:[[:space:]]*"\{0,1\}\([^"]*\)"\{0,1\}[[:space:]]*$/\1/p' charts/fily/Chart.yaml)"
if [[ "${version%%-*}" != "$chart" ]]; then
  echo "::error::Tag $tag does not match version $chart in charts/fily/Chart.yaml."
  exit 1
fi
echo "Releasing $version"
