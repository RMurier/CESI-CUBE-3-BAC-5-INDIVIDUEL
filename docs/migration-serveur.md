# Migrer vers un nouveau serveur

Ordre à suivre pour déplacer Collector.shop. Le pipeline redéploie ensuite tout seul l'application et le monitoring.
Détail des secrets : [README du chart](../infra/helm/collector/README.md).

## Avant de choisir le serveur

- **Mémoire** : 16 Go au moins pour dev, uat et prod. Chaque environnement réserve 2 Go pour SQL Server, auxquels
  s'ajoutent les services, RabbitMQ et le monitoring. Compter davantage si Airflow ou SonarQube sont sur la machine.
- **Disque** : 100 Go ou plus. L'ancien serveur s'est arrêté disque plein.
- **Processeur** : x86-64, SQL Server ne tourne pas nativement sur ARM.
- **Ports** : 80 et 443 ouverts depuis Internet (site et certificats).

## Étapes

1. **Installer K3s** avec ses options par défaut : Traefik, metrics-server et NetworkPolicies sont inclus.
   Puis garder la vraie adresse des visiteurs : par défaut, K3s la remplace par une adresse interne, et Traefik refuse alors
   Airflow (403 sur `/internal/*`, voir `maintenance.allowedCidrs`). La limite de tentatives de connexion par adresse en dépend aussi.
   ```bash
   sudo k3s kubectl apply -f - <<'EOF'
   apiVersion: helm.cattle.io/v1
   kind: HelmChartConfig
   metadata:
     name: traefik
     namespace: kube-system
   spec:
     valuesContent: |-
       service:
         spec:
           externalTrafficPolicy: Local
   EOF
   ```
2. **Installer cert-manager**, puis créer un `ClusterIssuer` nommé exactement `letsencrypt` :

   ```yaml
   apiVersion: cert-manager.io/v1
   kind: ClusterIssuer
   metadata:
     name: letsencrypt
   spec:
     acme:
       server: https://acme-v02.api.letsencrypt.org/directory
       email: <email de contact>
       privateKeySecretRef:
         name: letsencrypt-account
       solvers:
         - http01:
             ingress:
               class: traefik
   ```

3. **Installer l'opérateur Infisical** au niveau du cluster. Les secrets applicatifs restent dans Infisical, mais les
   **clés SQL ont changé**. Dans chaque environnement (`dev`, `staging`, `prod`), créer `MSSQL_SA_PASSWORD` et
   `MSSQL_PASSWORD__identity`, `__catalog`, `__chat`, `__notification`, `__moderation`. Une valeur différente pour
   chacune : `echo "Db_$(openssl rand -hex 16)"'!A1'`. Les anciennes `MSSQL_SA_PASSWORD__*` et `ConnectionStrings__*` ne
   servent plus.
4. **Pointer le DNS** vers la nouvelle IP : `dev.collector`, `uat.collector`, `collector`, `grafana.collector` et
   `headlamp.collector`, sous `romainmurier.com`.
5. **Installer un runner GitHub sur ce serveur** (Settings > Actions > Runners). Il doit être sur la même machine que
   K3s : le kubeconfig vise `127.0.0.1`.
6. **Retirer l'ancien runner** de la même page. Sinon GitHub peut lui confier un déploiement.
7. **Remplacer le secret GitHub `KUBE_CONFIG_B64`** par la sortie de `sudo base64 -w0 /etc/rancher/k3s/k3s.yaml`.
8. **Pousser sur `develop`** : dev et le monitoring se déploient. Puis `master` pour uat, puis une release pour prod.

## Ce qui dépend de l'emplacement des autres outils

| Outil | S'il déménage aussi |
|---|---|
| Airflow | Mettre à jour `AIRFLOW_SSH_HOST`, `AIRFLOW_SSH_USER`, `AIRFLOW_SSH_PASSWORD`, et `AIRFLOW_SSH_KNOWN_HOSTS` s'il est défini. Recréer les variables `collector_<env>_maintenance_key`. Garder `/opt/airflow-dev/dags` et `/opt/airflow-prod/dags` |
| SonarQube | Mettre à jour `SONAR_HOST_URL` et `SONAR_TOKEN`, recréer le projet `collector-shop` et sa Quality Gate |
| Stripe | Rien, tant que les domaines ne changent pas |

## Données

Les bases ne suivent pas : elles sont recréées vides au premier démarrage. Pour un POC, c'est le plus simple ; il suffit
de recréer les comptes de démonstration. Pour les conserver, lancer le DAG `collector_db_backup` **avant**
d'éteindre l'ancien serveur, puis restaurer chaque copie (voir `infra/airflow/README.md`).

## Vérifier

```bash
kubectl get clusterissuer letsencrypt                       # READY = True
kubectl -n collector-dev get pods,certificate               # tout prêt
kubectl -n collector-dev get hpa collector-catalog          # une valeur de CPU, pas <unknown>
curl -I https://dev.collector.romainmurier.com              # 200
```

- [ ] Inscription, email de confirmation reçu, connexion
- [ ] Article publié puis en ligne en quelques secondes
- [ ] Achat de test avec Stripe
- [ ] Grafana et Headlamp accessibles
- [ ] Un DAG `collector_*` lancé à la main réussit
- [x] Test de charge k6 : noter p95 et taux d'erreur dans le README, section 9

## À revoir ensuite dans le dépôt

- Les commentaires de `pipeline.yml` et le plan de remédiation (L8) décrivent l'ancien serveur.
- Les `requests` CPU de 50m venaient de sa petite capacité. Catalog est passé à 250m en dev après le test de charge du 2027-01-01.
