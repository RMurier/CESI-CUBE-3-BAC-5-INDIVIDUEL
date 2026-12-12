# 0015. Tests de charge avec k6

- Statut : Accepté
- Date : 2026-10-19

## Contexte

Les consignes demandent un test de charge (« Siege/JMeter ou équivalent ») pour démontrer la
scalabilité. L'outil n'était pas tranché (section 6), et le serveur unique limite la RAM disponible
pour l'outil lui-même.

## Décision

Les tests de charge utilisent **k6**, avec des scénarios versionnés dans `load-tests/`
(`catalog-read.js`, `browse.js`) et des seuils `p(95)<500ms` et `http_req_failed<1%`.

## Conséquences

- Scénarios scriptables en JavaScript, relus et versionnés comme le code.
- Un seuil dépassé fait échouer le run : le scénario est réutilisable comme gate.
- Empreinte faible (environ 50 Mo de RAM).
- Outil équivalent accepté explicitement par les consignes.
- Les métriques k6 peuvent être envoyées à Prometheus (remote-write) pour le dashboard
  « Scalabilité » ; le lancement passe par l'interface locale de
  [0025](0025-interface-de-test-de-charge.md).
