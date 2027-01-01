import requests
from airflow import DAG
from airflow.exceptions import AirflowSkipException

try:  # Airflow 3
    from airflow.sdk import task
except ImportError:  # Airflow 2.x
    from airflow.decorators import task

from collector_config import DAG_DEFAULTS, TAGS, call_maintenance, get_environments

# Le service envoie quelques résumés par appel : on recommence tant qu'il en reste, avec une limite de sécurité.
MAX_CALLS = 200

with DAG(
    "collector_send_notification_digests",
    description="Envoie le résumé quotidien des notifications aux personnes qui l'ont choisi",
    schedule="0 6 * * *",  # UTC : 7 h à Paris en hiver, 8 h en été
    tags=TAGS + ["collector_send_notification_digests"],
    **{k: v for k, v in DAG_DEFAULTS.items() if k != "tags"},
) as dag:

    @task
    def environments() -> list[dict]:
        return get_environments()

    @task
    def send_digests(env: dict) -> dict:
        sent = failed = remaining = 0
        for _ in range(MAX_CALLS):
            try:
                result = call_maintenance("POST", env, "/api/notifications/internal/maintenance/send-digests")
            except requests.HTTPError as error:
                if error.response is not None and error.response.status_code == 404:
                    raise AirflowSkipException(f"[{env['name']}] version déployée sans résumé quotidien") from error
                raise
            sent += result["sent"]
            failed += result["failed"]
            remaining = result["remaining"]
            if remaining == 0:
                break
        print(f"[{env['name']}] résumés envoyés : {sent}, en échec : {failed}")
        # Airflow réessaie dans 5 minutes, puis prévient par email.
        if failed or remaining:
            raise RuntimeError(f"[{env['name']}] résumés en échec : {failed}, non traités : {remaining}")
        return {"env": env["name"], "sent": sent}

    send_digests.expand(env=environments())
