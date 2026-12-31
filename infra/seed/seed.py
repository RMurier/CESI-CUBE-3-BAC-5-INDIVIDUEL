#!/usr/bin/env python3
"""Remplit un environnement avec des données de démonstration, en passant par les API publiques du site.

Aucune dépendance. Peut être relancé : ce qui existe déjà est gardé. Voir README.md dans ce dossier.
"""

import argparse
import base64
import getpass
import http.client
import json
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path
from typing import Any

HERE: Path = Path(__file__).resolve().parent
Json = Any


class ApiError(Exception):
    def __init__(self, status: int, message: str) -> None:
        super().__init__(f"{status} {message}")
        self.status: int = status


def send(method: str, url: str, headers: dict[str, str], body: bytes | None) -> Json:
    """Envoie une requête ; attend et recommence si le site limite le débit (10 connexions par minute)."""
    for _ in range(8):
        request = urllib.request.Request(url, data=body, method=method, headers={"User-Agent": "collector-seed", **headers})
        try:
            with urllib.request.urlopen(request, timeout=60) as response:
                raw: bytes = response.read()
                return json.loads(raw) if raw else None
        except urllib.error.HTTPError as error:
            raw = error.read()
            if error.code == 429:
                print("  Limite de débit atteinte, pause de 20 s…")
                time.sleep(20)
                continue
            try:
                parsed: Json = json.loads(raw)
                detail: Json = parsed.get("message") or parsed.get("error") or parsed.get("title") or ""
                message: str = detail.get("message", "") if isinstance(detail, dict) else str(detail)
            except (ValueError, AttributeError):
                message = ""
            raise ApiError(error.code, message) from None
    raise ApiError(429, "limite de débit toujours atteinte")


class Site:
    def __init__(self, url: str) -> None:
        self.api: str = f"{url.rstrip('/')}/api"

    def call(self, method: str, path: str, body: Json = None, token: str | None = None) -> Json:
        headers: dict[str, str] = {"Content-Type": "application/json"}
        if token:
            headers["Authorization"] = f"Bearer {token}"
        return send(method, self.api + path, headers, None if body is None else json.dumps(body).encode())

    def login(self, email: str, password: str) -> str:
        try:
            return self.call("POST", "/identity/auth/login", {"email": email, "password": password})["accessToken"]
        except ApiError as error:
            if error.status == 401:
                sys.exit(f"Email ou mot de passe refusé pour {email}.")
            raise

    def account(self, email: str, password: str, name: str) -> str:
        """Crée le compte s'il n'existe pas, puis s'y connecte."""
        try:
            self.call("POST", "/identity/auth/register", {"email": email, "password": password, "displayName": name})
        except ApiError as error:
            if error.status != 409:
                raise
        return self.login(email, password)


def user_id(token: str) -> str:
    payload: str = token.split(".")[1]
    return json.loads(base64.urlsafe_b64decode(payload + "=" * (-len(payload) % 4)))["sub"]


def stripe_token(publishable_key: str, fields: dict[str, str]) -> str:
    headers: dict[str, str] = {
        "Authorization": f"Bearer {publishable_key}",
        "Content-Type": "application/x-www-form-urlencoded",
    }
    return send("POST", "https://api.stripe.com/v1/tokens", headers, urllib.parse.urlencode(fields).encode())["id"]


def set_up_payouts(site: Site, token: str, seller: Json) -> str:
    """Donne au vendeur une identité et un RIB de test, sinon ses articles ne sont pas achetables."""
    status: Json = site.call("GET", "/catalog/seller/payout-account", token=token)
    if status["state"] in ("None", "Incomplete"):
        key: str = status["publishableKey"]
        if not key.startswith("pk_test_"):
            sys.exit("Clé Stripe réelle sur cet environnement : aucune donnée de démonstration ne sera créée.")
        first, last = seller["name"].split(" ", 1)
        account: str = stripe_token(key, {
            "account[business_type]": "individual",
            "account[individual][first_name]": first,
            "account[individual][last_name]": last,
            # Valeurs de test documentées par Stripe : identité, adresse et téléphone acceptés d'office.
            "account[individual][dob][day]": "1",
            "account[individual][dob][month]": "1",
            "account[individual][dob][year]": "1901",
            "account[individual][phone]": "0000000000",
            "account[individual][address][line1]": "address_full_match",
            "account[individual][address][postal_code]": "75001",
            "account[individual][address][city]": "Paris",
            "account[individual][address][country]": "FR",
            "account[tos_shown_and_accepted]": "true",
        })
        bank: str = stripe_token(key, {
            "bank_account[country]": "FR",
            "bank_account[currency]": "eur",
            "bank_account[account_number]": "FR1420041010050500013M02606",
            "bank_account[account_holder_name]": seller["name"],
            "bank_account[account_holder_type]": "individual",
        })
        status = site.call("PUT", "/catalog/seller/payout-account", {"accountToken": account, "bankAccountToken": bank}, token)
    for _ in range(10):
        if status["state"] not in ("Verifying", "Incomplete"):
            break
        time.sleep(3)
        status = site.call("GET", "/catalog/seller/payout-account", token=token)
    return status["state"]


def seed(site: Site, catalogue: Json, admin_email: str, admin_password: str, demo_password: str) -> int:
    admin: str = site.login(admin_email, admin_password)
    try:
        existing: Json = site.call("GET", "/catalog/admin/articles", token=admin)
    except ApiError as error:
        if error.status == 403:
            sys.exit("Ce compte n'est pas administrateur sur cet environnement.")
        raise

    if len(existing) >= 500:
        sys.exit("Plus de 500 articles sur ce site : impossible de savoir lesquels existent déjà.")

    known: set[str] = {category["name"] for category in site.call("GET", "/catalog/categories")}
    for name in catalogue["categories"]:
        if name not in known:
            site.call("POST", "/catalog/categories", {"name": name}, admin)
            print(f"Catégorie créée : {name}")
    categories: dict[str, str] = {c["name"]: c["id"] for c in site.call("GET", "/catalog/categories")}

    # Adresses dérivées de celle de l'admin (nom+vendeur1@...) : les mails de confirmation lui arrivent.
    local, domain = admin_email.rsplit("@", 1)
    local = local.split("+", 1)[0]
    failures: int = 0
    print("\nComptes de démonstration :")
    buyer: str = f"{local}+acheteur@{domain}"
    site.account(buyer, demo_password, catalogue["buyer"])
    print(f"  Acheteur : {buyer}")

    for number, seller in enumerate(catalogue["sellers"], start=1):
        email: str = f"{local}+vendeur{number}@{domain}"
        token: str = site.account(email, demo_password, seller["name"])
        site.call("POST", "/identity/auth/become-seller", token=token)
        # Se reconnecter pour obtenir un jeton qui porte le rôle vendeur.
        token = site.login(email, demo_password)
        print(f"\n  Vendeur : {email} ({seller['name']})")
        try:
            state: str = set_up_payouts(site, token, seller)
            failures += state != "Ready"
            print(f"    Paiements : {'prêts' if state == 'Ready' else f'pas encore prêts ({state})'}")
        except (ApiError, OSError) as error:
            failures += 1
            print(f"    Paiements non configurés ({error}) : ses articles ne pourront pas être achetés.")

        mine: list[Json] = [a for a in existing if a["sellerId"] == user_id(token)]
        for shop in seller["shops"]:
            same_shop: list[Json] = [a for a in mine if a["shopName"] == shop["name"]]
            shop_id: str = same_shop[0]["shopId"] if same_shop else site.call(
                "POST", "/catalog/shops", {"name": shop["name"], "description": shop["description"]}, token)["id"]
            titles: set[str] = {a["title"] for a in same_shop if a["status"] != "Removed"}
            created: int = 0
            for article in shop["articles"]:
                if article["title"] in titles:
                    continue
                site.call("POST", f"/catalog/shops/{shop_id}/articles", {
                    "title": article["title"],
                    "description": article["description"],
                    "price": article["price"],
                    "parcelSize": article["parcelSize"],
                    "categoryId": categories[article["category"]],
                    "photos": [base64.b64encode((HERE / "photos" / p).read_bytes()).decode() for p in article["photos"]],
                }, token)
                created += 1
            print(f"    Boutique « {shop['name']} » : {created} article(s) créé(s), {len(shop['articles']) - created} déjà là")
            print(f"      {site.api.removesuffix('/api')}/boutiques/{shop_id}")
    return failures


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("url", help="adresse du site, par exemple https://dev.collector.exemple.fr")
    args = parser.parse_args()
    target: urllib.parse.SplitResult = urllib.parse.urlsplit(args.url)
    if target.scheme != "https" and target.hostname != "localhost":
        parser.error("adresse en https:// attendue : des mots de passe vont être envoyés")

    admin_email: str = input("Email du compte administrateur : ").strip()
    admin_password: str = getpass.getpass("Son mot de passe (rien ne s'affiche) : ")
    demo_password: str = getpass.getpass("Mot de passe à donner aux comptes de démo (8 caractères ou plus) : ")
    if len(demo_password) < 8:
        sys.exit("Mot de passe de démo trop court.")
    if getpass.getpass("Encore une fois : ") != demo_password:
        sys.exit("Les deux mots de passe de démo sont différents.")

    catalogue: Json = json.loads((HERE / "catalogue.json").read_text(encoding="utf-8"))
    try:
        failures: int = seed(Site(args.url), catalogue, admin_email, admin_password, demo_password)
    except ApiError as error:
        sys.exit(f"\nArrêt : le site a répondu {error}. Le script peut être relancé, il reprendra où il en était.")
    except (OSError, http.client.HTTPException, ValueError) as error:
        sys.exit(f"\nArrêt : connexion coupée ou réponse inattendue ({error}). Vérifiez l'adresse, puis relancez.")
    print("\nTerminé. Les articles passent en ligne après le contrôle automatique, en quelques secondes.")
    if failures:
        sys.exit(f"{failures} vendeur(s) ne peuvent pas encore vendre : relancez le script dans quelques minutes.")


if __name__ == "__main__":
    main()
