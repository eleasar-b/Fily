#!/usr/bin/env bash
# Installs Fily with two replicas and the bundled Keycloak on a kind cluster, signs in through
# Keycloak's login form, starts a tus upload, kills the pods while a part of the file is on the
# wire, finishes the upload on the new pods with the same session and checks the file. Signs out.
# Needs docker, kind, kubectl and helm.
# Usage: eng/kind/test.sh [--keep] [--blobs fileSystem|s3]
#   --keep   keep the cluster
#   --blobs  the blob store: a shared volume (default), or S3 on a SeaweedFS in the cluster
set -euo pipefail
cd "$(dirname "$0")/../.."

keep=false
blobs=fileSystem
while (( $# )); do
  case "$1" in
    --keep) keep=true ;;
    --blobs) blobs=$2; shift ;;
    *) echo "Unknown option $1"; exit 2 ;;
  esac
  shift
done

cluster=fily-test
repository=fily-kind-test
work=$(mktemp -d)
trap 'rm -rf "$work"; $keep || kind delete cluster --name "$cluster" >/dev/null 2>&1' EXIT

kind get clusters 2>/dev/null | grep -qx "$cluster" || kind create cluster --name "$cluster" --config eng/kind/cluster.yaml
kubectl config use-context "kind-$cluster" >/dev/null
docker build ${DOCKER_BUILD_ARGS:-} -t "$repository" .
# Tagged with the image id, so a new build rolls the pods
tag=$(docker image inspect -f '{{.Id}}' "$repository" | cut -d: -f2 | head -c 12)
docker tag "$repository" "$repository:$tag"
# An archive, because "kind load docker-image" fails on multi-platform images in some docker setups
docker save "$repository:$tag" -o "$work/image.tar"
kind load image-archive "$work/image.tar" --name "$cluster"

node=$(docker inspect -f '{{range .NetworkSettings.Networks}}{{.IPAddress}}{{end}}' "$cluster-control-plane")
base="http://$node:30080"
if [[ "$blobs" == s3 ]]; then
  kubectl apply -f eng/kind/seaweedfs.yaml
  kubectl rollout status deployment/seaweedfs --timeout 3m
  blobSettings=(--set blobs.store=s3 --set blobs.s3.bucket=fily --set blobs.s3.serviceUrl=http://seaweedfs:8333
    --set blobs.s3.existingSecret=fily-s3 --set blobs.s3.partSizeMiB=5)
else
  blobSettings=(--set blobs.store=fileSystem --set blobs.accessMode=ReadWriteOnce)
fi
helm upgrade --install fily charts/fily --wait --timeout 5m \
  --set image.repository="$repository" --set image.tag="$tag" "${blobSettings[@]}" \
  --set service.type=NodePort --set service.nodePort=30080 \
  --set url="$base" --set keycloak.enabled=true --set keycloak.url="http://$node:30081" \
  --set keycloak.service.type=NodePort --set keycloak.service.nodePort=30081
kubectl rollout status statefulset/fily-postgresql --timeout 3m
kubectl rollout status deployment/fily-keycloak --timeout 5m
kubectl rollout status deployment/fily --timeout 3m

# Every request carries the session, like a browser would
jar="$work/cookies"
curl() { command curl --noproxy '*' -sS -b "$jar" -c "$jar" "$@"; }

status=$(curl --retry 10 --retry-connrefused --retry-delay 1 -o /dev/null -w '%{http_code}' "$base/api/ebyte.fily.files/folders/root")
[[ "$status" == 401 ]] || { echo "Without a session the API answered $status, not 401"; exit 1; }

# A page sends the browser to Keycloak; its form posts the password and Keycloak sends the browser
# back to Fily, which may land on another pod than the one that started the sign-in.
password=$(kubectl get secret fily-keycloak -o jsonpath='{.data.demoPassword}' | base64 -d)
form=$(curl -L --retry 10 --retry-all-errors --retry-delay 2 "$base/files")
action=$(grep -o 'id="kc-form-login"[^>]*action="[^"]*"' <<< "$form" | sed -E 's/.*action="([^"]*)"/\1/; s/&amp;/\&/g')
[[ -n "$action" ]] || { echo "No Keycloak login form"; echo "$form" | head -40; exit 1; }
page=$(curl -L --data-urlencode username=demo --data-urlencode "password=$password" "$action")
grep -q "/shell/shell.js" <<< "$page" || { echo "Sign-in did not end on the Fily shell"; echo "$page" | head -40; exit 1; }
curl -f "$base/api/me"; echo

echo "Upload through $base to the $blobs blob store"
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
    # Send this part slowly (32 s, a busy runner needs over 8 s to kill the pods), and kill every pod while it is on the wire
    curl -X PATCH "$upload" -H "Tus-Resumable: 1.0.0" -H "Upload-Offset: $offset" \
      -H "Content-Type: application/offset+octet-stream" --data-binary @"$work/part" --limit-rate 512K -o /dev/null &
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

root=$(curl "$base/api/ebyte.fily.files/folders/root" | sed -E 's/.*"id":"([^"]+)".*/\1/')
file=$(curl "$base/api/ebyte.fily.files/folders/$root/children" | tr '{' '\n' | grep "\"name\":\"$name\"" | sed -E 's/.*"id":"([^"]+)".*/\1/')
curl "$base/api/ebyte.fily.files/$file/content" -o "$work/download"
cmp "$work/file" "$work/download"
echo "OK: the upload survived killed pods and the file is intact"

# Sign out at Fily and Keycloak: the session is gone, and Keycloak asks for the password again
page=$(curl -L -d "" "$base/auth/sign-out")
grep -q 'id="kc-form-login"' <<< "$page" || { echo "Sign-out did not end on Keycloak's login form"; echo "$page" | head -40; exit 1; }
status=$(curl -o /dev/null -w '%{http_code}' "$base/api/me")
[[ "$status" == 401 ]] || { echo "After sign-out the API answered $status, not 401"; exit 1; }
echo "OK: signed out"
