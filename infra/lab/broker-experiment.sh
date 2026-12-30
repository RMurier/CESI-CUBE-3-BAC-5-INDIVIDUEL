#!/usr/bin/env bash
# Joue les scénarios RabbitMQ de docs/experimentation.md contre le broker déployé par up.sh.
#   LAB_SCOPE=broker infra/lab/up.sh && infra/lab/broker-experiment.sh
# Prérequis : SDK .NET 10, kubectl, et être sur le nœud K3s (le ClusterIP doit être joignable).
set -euo pipefail

LAB_DIR="$(cd "$(dirname "$0")" && pwd)"
NS=collector-lab
read -r -a KUBECTL <<<"${KUBECTL:-kubectl}"
KUBECTL+=(-n "$NS")
DOTNET="${DOTNET:-dotnet}"
ARTIFACTS="${LAB_ARTIFACTS:-$(mktemp -d)}"

free_mb="$(df -Pm "$LAB_DIR" | awk 'NR==2 {print $4}')"
if [ "$free_mb" -lt 150 ]; then
  echo "Refus : $free_mb Mo libres seulement sur le disque du dépôt." >&2
  exit 1
fi

secret() { "${KUBECTL[@]}" get secret collector-secrets -o "jsonpath={.data.$1}" | base64 -d; }

# Isolation réseau : un pod éphémère porte l'étiquette d'un service et tente une connexion TCP.
# L'image est celle du broker, déjà présente sur le nœud. Le pod est retiré par kubectl run --rm.
probe() { # étiquette, port, résultat attendu
  local result
  result="$("${KUBECTL[@]}" run "lab-probe-$1-$2" --rm -i --quiet --restart=Never \
    --image="$("${KUBECTL[@]}" get statefulset collector-rabbitmq -o 'jsonpath={.spec.template.spec.containers[0].image}')" \
    --image-pull-policy=IfNotPresent --labels="app.kubernetes.io/name=$1" --command -- \
    bash -c "sleep 3; timeout 4 bash -c '</dev/tcp/collector-rabbitmq/$2' 2>/dev/null && echo ouvert || echo refusé")"
  if [ "$result" = "$3" ]; then echo "OK    S6 isolation | $1 -> rabbitmq:$2 = $result"
  else echo "ÉCHEC S6 isolation | $1 -> rabbitmq:$2 = $result (attendu : $3)"; return 1; fi
}

status=0
LAB_BROKER_HOST="$("${KUBECTL[@]}" get service collector-rabbitmq -o 'jsonpath={.spec.clusterIP}')" \
LAB_BROKER_USER="$(secret RabbitMq__UserName)" LAB_BROKER_PASSWORD="$(secret RabbitMq__Password)" \
LAB_KUBECTL="${KUBECTL[*]}" \
  "$DOTNET" run --project "$LAB_DIR/BrokerLab" -c Release --artifacts-path "$ARTIFACTS" || status=1

probe catalog 5672 ouvert || status=1
probe frontend 5672 refusé || status=1
probe catalog 15672 refusé || status=1
exit "$status"
