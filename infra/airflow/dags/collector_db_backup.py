"""
Sauvegarde quotidienne des bases Collector
==========================================
Même principe que omnia_db_backup et porty_db_backup : un ZIP par base sur le serveur Airflow, 31 copies gardées, un
email de résumé. Deux différences :
  - aucune connexion SQL : chaque service fournit la copie de SA base (GET /internal/backup) ;
  - pas de pièce jointe : la copie contient des adresses et des emails de clients.

Variables Airflow (Admin > Variables) :
  collector_backup_dir   dossier des copies, par défaut /opt/airflow/backups/collector
  smtp_host, smtp_port, smtp_user, smtp_password, smtp_from   celles des autres DAGs de sauvegarde
"""
import json
import os
import smtplib
import zipfile
from datetime import datetime, timezone
from email.mime.text import MIMEText
from pathlib import Path

import requests
from airflow import DAG
from airflow.sdk import Variable, task

from collector_config import DAG_DEFAULTS, DEFAULT_ARGS, TAGS, get_environment, get_environment_names

SERVICES = {
    "identity": "/api/identity",
    "catalog": "/api/catalog",
    "chat": "/api/chat",
    "notification": "/api/notifications",
    "moderation": "/api/moderation",
}
KEPT_COPIES = 31
CONNECT_TIMEOUT_SECONDS = 10
READ_TIMEOUT_SECONDS = 300


def check_archive(path: Path) -> int:
    """Refuse une copie coupée ou abîmée ; renvoie le nombre de lignes sauvegardées."""
    with zipfile.ZipFile(path) as archive:
        broken = archive.testzip()
        if broken:
            raise ValueError(f"copie abîmée : {broken}")
        # Écrit en dernier par le service : absent, la copie est incomplète (KeyError).
        manifest = json.loads(archive.read("manifest.json"))
    return sum(table["Rows"] for table in manifest["Tables"])


def delete_old_copies(folder: Path) -> None:
    for old in sorted(folder.glob("*.zip"), reverse=True)[KEPT_COPIES:]:
        old.unlink()


with DAG(
    "collector_db_backup",
    description="Sauvegarde quotidienne des cinq bases de chaque environnement, hors du serveur du site",
    schedule="0 2 * * *",
    tags=TAGS + ["collector_db_backup"],
    **{k: v for k, v in DAG_DEFAULTS.items() if k != "tags"},
) as dag:

    @task
    def targets() -> list[dict]:
        # Sans les clés : ce que renvoie une tâche est visible dans Airflow, et une clé absente ne doit arrêter que son environnement.
        return [{"env": name, "service": service} for name in get_environment_names() for service in SERVICES]

    @task(max_active_tis_per_dag=2)
    def backup(target: dict) -> dict:
        env = get_environment(target["env"])
        service = target["service"]
        folder = Path(Variable.get("collector_backup_dir", default="/opt/airflow/backups/collector")) / env["name"] / service
        folder.mkdir(parents=True, exist_ok=True, mode=0o700)
        copy = folder / f"{service}_{datetime.now(timezone.utc):%Y%m%d_%H%M%S}.zip"
        partial = copy.with_suffix(".part")

        with requests.get(
            f"{env['base_url']}{SERVICES[service]}/internal/backup",
            headers={"X-Maintenance-Key": env["key"]},
            timeout=(CONNECT_TIMEOUT_SECONDS, READ_TIMEOUT_SECONDS),
            stream=True,
        ) as response:
            # Toléré seulement avant la première copie : ensuite, un 404 est une panne.
            if response.status_code == 404 and not any(folder.glob("*.zip")):
                print(f"[{env['name']}] {service} : version déployée sans sauvegarde")
                return {**target, "file": None}
            response.raise_for_status()
            try:
                # Lisible seulement par Airflow : la copie contient des données personnelles.
                with open(partial, "wb", opener=lambda path, flags: os.open(path, flags, 0o600)) as file:
                    for chunk in response.iter_content(chunk_size=1024 * 1024):
                        file.write(chunk)
                rows = check_archive(partial)
                partial.rename(copy)
            finally:
                partial.unlink(missing_ok=True)

        # Seulement après une copie vérifiée : une panne ne fait jamais disparaître les anciennes.
        delete_old_copies(folder)
        size_kb = copy.stat().st_size // 1024
        print(f"[{env['name']}] {service} : {rows} lignes, {size_kb} Ko, {copy}")
        return {**target, "rows": rows, "size_kb": size_kb, "file": str(copy)}

    # all_done : l'email part aussi quand une sauvegarde a échoué. Sans nouvel essai, pour ne pas l'envoyer deux fois.
    @task(trigger_rule="all_done", retries=0)
    def send_summary(expected: list[dict], copies: list[dict]) -> None:
        done = {(copy["env"], copy["service"]): copy for copy in copies or []}
        lines, failed = [], []
        for target in expected:
            copy = done.get((target["env"], target["service"]))
            if copy and copy["file"]:
                lines.append(f"{copy['env']} / {copy['service']} : {copy['rows']} lignes, {copy['size_kb']} Ko, {copy['file']}")
            elif copy:
                lines.append(f"{target['env']} / {target['service']} : version déployée sans sauvegarde")
            else:
                failed.append(f"{target['env']} / {target['service']}")
                lines.append(f"{target['env']} / {target['service']} : ÉCHEC, aucune copie aujourd'hui")
        saved = sum(1 for copy in done.values() if copy["file"])

        user = Variable.get("smtp_user")
        sender = Variable.get("smtp_from", default=user)
        recipients = DEFAULT_ARGS["email"]
        message = MIMEText("\n".join(lines), _charset="utf-8")
        message["Subject"] = f"[Collector] Sauvegarde : {saved} copies sur {len(expected)}"
        message["From"] = sender
        message["To"] = ", ".join(recipients)

        host, port = Variable.get("smtp_host", default="ssl0.ovh.net"), int(Variable.get("smtp_port", default="587"))
        with (smtplib.SMTP_SSL if port == 465 else smtplib.SMTP)(host, port, timeout=30) as smtp:
            if port != 465:
                smtp.starttls()
            smtp.login(user, Variable.get("smtp_password"))
            smtp.sendmail(sender, recipients, message.as_string())
        # L'email est parti : la tâche échoue quand même, pour que le DAG apparaisse en échec dans Airflow.
        if failed:
            raise RuntimeError(f"sauvegardes en échec : {', '.join(failed)}")

    all_targets = targets()
    copies = backup.expand(target=all_targets)
    summary = send_summary(all_targets, copies)
