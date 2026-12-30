#!/usr/bin/env bash
# Déploie le chart Collector de dev sur un K3s local, dans le namespace collector-lab.
#   infra/lab/up.sh [sha du commit dont l'image est publiée sur GHCR, défaut : HEAD]
# LAB_SCOPE=broker : seulement RabbitMQ et les NetworkPolicies (1 Go de RAM), pour broker-experiment.sh.
# Prérequis : kubectl, helm, openssl ; Traefik et metrics-server (fournis par K3s) ; 5 Go de RAM libres.
set -euo pipefail

LAB_DIR="$(cd "$(dirname "$0")" && pwd)"
ROOT_DIR="$(cd "$LAB_DIR/../.." && pwd)"
NS=collector-lab
DOMAIN=lab.collector.test
SHA="$(git -C "$ROOT_DIR" rev-parse --short=7 "${1:-HEAD}")"
read -r -a KUBECTL <<<"${KUBECTL:-kubectl}"

# Un labo ne doit jamais viser le serveur : le cluster doit être sur cette machine.
NODE="$("${KUBECTL[@]}" get nodes -o jsonpath='{.items[*].metadata.name}')"
if [ "$NODE" != "$(hostname | tr '[:upper:]' '[:lower:]')" ]; then
  echo "Refus : le cluster visé ($NODE) n'est pas cette machine." >&2
  exit 1
fi

"${KUBECTL[@]}" create namespace "$NS" --dry-run=client -o yaml | "${KUBECTL[@]}" apply -f -

# Secrets jetables, tirés au hasard et jamais écrits sur le disque ; mêmes clés qu'Infisical.
if ! "${KUBECTL[@]}" -n "$NS" get secret collector-secrets >/dev/null 2>&1; then
  password() { echo "Lab_$(openssl rand -hex 16)!A1"; }
  "${KUBECTL[@]}" -n "$NS" create secret generic collector-secrets --from-env-file=/dev/stdin <<SECRETS
Jwt__SigningKey=$(openssl rand -hex 32)
RabbitMq__UserName=collector
RabbitMq__Password=$(openssl rand -hex 16)
Maintenance__ApiKey=$(openssl rand -hex 16)
Admin__Emails=admin.lab@collector.test
MSSQL_SA_PASSWORD=$(password)
MSSQL_PASSWORD__identity=$(password)
MSSQL_PASSWORD__catalog=$(password)
MSSQL_PASSWORD__chat=$(password)
MSSQL_PASSWORD__notification=$(password)
MSSQL_PASSWORD__moderation=$(password)
SECRETS
fi

if ! "${KUBECTL[@]}" -n "$NS" get secret collector-tls >/dev/null 2>&1; then
  key="$(openssl genrsa 2048 2>/dev/null)"
  cert="$(openssl req -x509 -new -key <(echo "$key") -days 30 -subj "/CN=$DOMAIN" -addext "subjectAltName=DNS:$DOMAIN")"
  "${KUBECTL[@]}" -n "$NS" create secret tls collector-tls --key <(echo "$key") --cert <(echo "$cert")
fi

render() {
  helm template collector "$ROOT_DIR/infra/helm/collector" --namespace "$NS" \
    -f "$ROOT_DIR/infra/helm/collector/values-dev.yaml" \
    --set global.imageTag="sha-$SHA" --set global.domain="$DOMAIN" --set infisical.enabled=false "$@" \
    >"$LAB_DIR/rendered.yaml"
}

if [ "${LAB_SCOPE:-full}" = broker ]; then
  render --show-only templates/rabbitmq.yaml --show-only templates/networkpolicies.yaml
  "${KUBECTL[@]}" apply -f "$LAB_DIR/rendered.yaml"
else
  render
  "${KUBECTL[@]}" apply -k "$LAB_DIR"
  echo "Images sha-$SHA appliquées."
fi
echo "Attente des pods : ${KUBECTL[*]} -n $NS get pods -w"
