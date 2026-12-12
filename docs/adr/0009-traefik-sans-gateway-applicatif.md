# 0009. Traefik en entrée réseau, sans gateway applicatif

- Statut : Accepté
- Date : 2026-10-11

## Contexte

Un gateway applicatif custom (YARP) avait été prévu devant les services. Traefik est déjà présent
sur le serveur, fourni nativement par K3s, et sait router en HTTP/HTTPS vers les `Service` K8s.
Pour un développeur seul, un gateway de plus est du code à maintenir.

## Décision

**Traefik** est la seule entrée réseau : des `IngressRoute` du chart Helm routent par chemin
(`/api/identity`, `/api/catalog`, `/hubs/chat` et `/api/chat`, `/api/notifications`) vers chaque service, avec TLS
fourni par cert-manager. Le gateway YARP est abandonné.

## Conséquences

- Moins de code à maintenir, pas de saut applicatif intermédiaire.
- Traefik ne valide pas les JWT : chaque service valide le sien (voir
  [0004](0004-authentification-jwt-maison.md)), ce qui évite un point de défaillance unique.
- Les préoccupations transverses passent par des `Middleware` Traefik, par exemple la restriction
  d'IP optionnelle des endpoints `/internal/*` (`maintenance.allowedCidrs`, qui demande Traefik v3).
- Le port `/metrics` des services n'est jamais routé par Traefik.
