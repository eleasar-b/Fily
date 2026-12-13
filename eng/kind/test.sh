#!/usr/bin/env bash
# Installs Fily with two replicas on a kind cluster, starts a tus upload, kills the pods while a
# part of the file is on the wire, finishes the upload on the new pods and checks the file.
# Needs docker, kind, kubectl and helm. Usage: eng/kind/test.sh [--keep] (keep the cluster).
set -euo pipefail
cd "$(dirname "$0")/../.."

cluster=fily-test
repository=fily-kind-test
work=$(mktemp -d)
trap 'rm -rf "$work"; [[ "${1:-}" == "--keep" ]] || kind delete cluster --name "$cluster" >/dev/null 2>&1' EXIT

kind get clusters 2>/dev/null | grep -qx "$cluster" || kind create cluster --name "$cluster" --config eng/kind/cluster.yaml
kubectl config use-context "kind-$cluster" >/dev/null
docker build ${DOCKER_BUILD_ARGS:-} -t "$repository" .
# Tagged with the image id, so a new build rolls the pods
tag=$(docker image inspect -f '{{.Id}}' "$repository" | cut -d: -f2 | head -c 12)
docker tag "$repository" "$repository:$tag"
# An archive, because "kind load docker-image" fails on multi-platform images in some docker setups
docker save "$repository:$tag" -o "$work/image.tar"
kind load image-archive "$work/image.tar" --name "$cluster"

helm upgrade --install fily charts/fily --wait --timeout 5m \
  --set image.repository="$repository" --set image.tag="$tag" \
  --set service.type=NodePort --set blobs.accessMode=ReadWriteOnce
kubectl rollout status statefulset/fily-postgresql --timeout 3m
kubectl rollout status deployment/fily --timeout 3m

node=$(docker inspect -f '{{range .NetworkSettings.Networks}}{{.IPAddress}}{{end}}' "$cluster-control-plane")
base="http://$node:$(kubectl get svc fily -o jsonpath='{.spec.ports[0].nodePort}')"
curl() { command curl --noproxy '*' -sS "$@"; }

echo "Upload through $base"
head -c $((48 * 1024 * 1024)) /dev/urandom > "$work/file"
size=$(stat -c %s "$work/file")
name="kind-test-$(date +%s).bin"
upload=$(curl --retry 10 --retry-all-errors --retry-delay 1 -i -X POST "$base/api/uploads" -H "Tus-Resumable: 1.0.0" -H "Upload-Length: $size" \
  -H "Upload-Metadata: filename $(printf %s "$name" | base64 -w0)" | tr -d '\r' | awk 'tolower($1)=="location:"{print $2}')
[[ -n "$upload" ]] || { echo "Creating the upload failed"; exit 1; }
[[ "$upload" == http* ]] || upload="$base$upload"

chunk=$((16 * 1024 * 1024))
killed=false
interrupted=0
for attempt in $(seq 1 120); do
  offset=$(curl -I "$upload" -H "Tus-Resumable: 1.0.0" 2>/dev/null | tr -d '\r' | awk 'tolower($1)=="upload-offset:"{print $2}') || true
  if [[ -z "$offset" ]]; then sleep 1; continue; fi
  if (( offset == size )); then break; fi
  dd if="$work/file" of="$work/part" iflag=skip_bytes,count_bytes skip="$offset" count="$chunk" status=none
  if ! $killed && (( offset > 0 )); then
    # Send this part slowly, and kill every pod while it is on the wire
    curl -X PATCH "$upload" -H "Tus-Resumable: 1.0.0" -H "Upload-Offset: $offset" \
      -H "Content-Type: application/offset+octet-stream" --data-binary @"$work/part" --limit-rate 2M -o /dev/null &
    patch=$!
    sleep 2
    for pod in $(kubectl get pods -l app.kubernetes.io/component=server -o name); do
      kubectl delete "$pod" --grace-period=0 --force >/dev/null 2>&1
      sleep 1
      kill -0 "$patch" 2>/dev/null || break # the request died with its pod
    done
    wait "$patch" || interrupted=$((interrupted + 1))
    killed=true
    echo "Killed the pods at offset $offset"
    continue
  fi
  curl -X PATCH "$upload" -H "Tus-Resumable: 1.0.0" -H "Upload-Offset: $offset" \
    -H "Content-Type: application/offset+octet-stream" --data-binary @"$work/part" -o /dev/null -D "$work/headers" || { sleep 1; continue; }
  # Fily removes a finished upload, so the last answer is the only place that says it is complete
  offset=$(tr -d '\r' < "$work/headers" | awk 'tolower($1)=="upload-offset:"{print $2}')
  if [[ "$offset" == "$size" ]]; then break; fi
done
echo
(( offset == size )) || { echo "Upload did not finish: offset ${offset:-?} of $size"; exit 1; }
(( interrupted > 0 )) || { echo "No request was interrupted; the test did not kill the serving pod"; exit 1; }

root=$(curl "$base/api/files/folders/root" | sed -E 's/.*"id":"([^"]+)".*/\1/')
file=$(curl "$base/api/files/folders/$root/children" | tr '{' '\n' | grep "\"name\":\"$name\"" | sed -E 's/.*"id":"([^"]+)".*/\1/')
curl "$base/api/files/$file/content" -o "$work/download"
cmp "$work/file" "$work/download"
echo "OK: the upload survived killed pods and the file is intact"
