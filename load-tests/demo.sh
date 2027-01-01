#!/usr/bin/env bash
# Démonstration de la montée en charge, en lecture seule, sur dev. À lancer dans un terminal WSL :
#   bash load-tests/demo.sh            démonstration complète (environ 4 minutes)
#   bash load-tests/demo.sh essai      vérification rapide, presque sans charge (30 secondes)
# Réglages possibles : PEAK_VUS (50, maximum 200), RAMP (1m), HOLD (2m), BASE_URL.
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
mode="${1:-demo}"
export BASE_URL="${BASE_URL:-https://dev.collector.romainmurier.com}"
k6="${K6_BIN:-k6}"

case "$mode" in
  demo)  export PEAK_VUS="${PEAK_VUS:-50}" RAMP="${RAMP:-1m}" HOLD="${HOLD:-2m}" ;;
  essai) export PEAK_VUS=1 RAMP=5s HOLD=5s WARMUP=5s COOLDOWN=5s ;;
  *) echo "Usage : bash load-tests/demo.sh [demo|essai]" >&2; exit 2 ;;
esac

# Seul dev est prévu pour être chargé (voir values-dev.yaml).
if [[ "$BASE_URL" != https://dev.* ]]; then
  echo "Ce script ne charge que dev. Pour un autre environnement : node load-tests/ui/server.mjs" >&2
  exit 2
fi
if ! [[ "$PEAK_VUS" =~ ^[0-9]+$ ]] || (( PEAK_VUS < 1 || PEAK_VUS > 200 )); then
  echo "PEAK_VUS doit être compris entre 1 et 200." >&2
  exit 2
fi
if ! command -v "$k6" >/dev/null; then
  echo "k6 n'est pas installé : https://grafana.com/docs/k6/latest/set-up/install-k6/" >&2
  exit 127
fi
if ! curl -fsS -o /dev/null --max-time 15 "$BASE_URL/api/catalog/articles"; then
  echo "Le catalogue de $BASE_URL ne répond pas : test annulé." >&2
  exit 1
fi

cat <<TXT

À ouvrir avant de commencer :
  Headlamp  https://headlamp.collector.romainmurier.com  (Pods, espace de noms collector-dev)
  Grafana   https://grafana.collector.romainmurier.com/d/collector-scalability
Ce qu'on doit voir : le CPU de Catalog dépasse 70 %, des pods collector-catalog s'ajoutent (3 au maximum),
puis disparaissent une à deux minutes après la fin.

Test sur $BASE_URL : jusqu'à $PEAK_VUS visiteurs en même temps.
TXT
if [[ "$mode" == demo && -t 0 ]]; then
  read -rp "Entrée pour lancer, Ctrl+C pour annuler. "
fi

status=0
"$k6" run "$here/catalog-read.js" || status=$?
case "$status" in
  0)  echo "Objectifs tenus : 95 % des réponses en moins de 500 ms, moins de 1 % d'erreurs." ;;
  99) echo "Test terminé, mais un objectif n'est pas tenu : voir les lignes en erreur ci-dessus." ;;
  *)  echo "Le test s'est arrêté (code $status)." ;;
esac
exit "$status"
