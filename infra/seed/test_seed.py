"""Joue le script contre un faux site en mémoire : `python3 -m unittest discover -s infra/seed`."""

import base64
import contextlib
import io
import json
import unittest
import uuid
from typing import Any
from unittest import mock

import seed

Json = Any
CATALOGUE: Json = json.loads((seed.HERE / "catalogue.json").read_text(encoding="utf-8"))
ARTICLES: list[Json] = [a for s in CATALOGUE["sellers"] for shop in s["shops"] for a in shop["articles"]]
PARCEL_SIZES: set[str] = {"small", "medium", "large", "extra-large"}


class FakeSite:
    """Remplace seed.send : même contrat que les API du site et de Stripe."""

    def __init__(self, publishable_key: str = "pk_test_x", payout_state: str = "Ready") -> None:
        self.payout_state: str = payout_state
        self.key: str = publishable_key
        self.users: dict[str, str] = {"moi@exemple.fr": "admin"}
        self.categories: list[Json] = []
        self.shops: dict[str, Json] = {}
        self.articles: list[Json] = []
        self.ready: set[str] = set()
        self.stripe_calls: int = 0

    def send(self, method: str, url: str, headers: dict[str, str], body: bytes | None) -> Json:
        if url.startswith("https://api.stripe.com/"):
            self.stripe_calls += 1
            return {"id": f"tok_{self.stripe_calls}"}
        path: str = url.split("/api", 1)[1]
        data: Json = json.loads(body) if body else {}
        bearer: str = headers.get("Authorization", "")
        user: str = json.loads(base64.urlsafe_b64decode(bearer.split(".")[1] + "=="))["sub"] if bearer else ""
        match (method, path.split("/")[1:]):
            case ("POST", ["identity", "auth", "register"]):
                if data["email"] in self.users:
                    raise seed.ApiError(409, "existe déjà")
                self.users[data["email"]] = str(uuid.uuid4())
            case ("POST", ["identity", "auth", "login"]):
                claims: str = json.dumps({"sub": self.users[data["email"]]})
                return {"accessToken": f"h.{base64.urlsafe_b64encode(claims.encode()).decode().rstrip('=')}.s"}
            case ("GET", ["catalog", "categories"]):
                return list(self.categories)
            case ("POST", ["catalog", "categories"]):
                self.categories.append({"id": str(uuid.uuid4()), "name": data["name"]})
            case ("GET", ["catalog", "admin", "articles"]):
                if user != "admin":
                    raise seed.ApiError(403, "")
                return list(self.articles)
            case ("GET", ["catalog", "seller", "payout-account"]):
                return {"state": "Ready" if user in self.ready else "None", "publishableKey": self.key}
            case ("PUT", ["catalog", "seller", "payout-account"]):
                self.ready.add(user)
                return {"state": self.payout_state, "publishableKey": self.key}
            case ("POST", ["catalog", "shops"]):
                shop: Json = {"id": str(uuid.uuid4()), "name": data["name"], "sellerId": user}
                self.shops[shop["id"]] = shop
                return shop
            case ("POST", ["catalog", "shops", shop_id, "articles"]):
                self.articles.append({**data, "shopId": shop_id, "shopName": self.shops[shop_id]["name"],
                                      "sellerId": user, "status": "PendingReview"})
        return None


def run(site: FakeSite) -> int:
    with mock.patch.object(seed, "send", site.send), contextlib.redirect_stdout(io.StringIO()):
        return seed.seed(seed.Site("https://exemple.fr"), CATALOGUE, "moi@exemple.fr", "secret", "motdepasse")


class CatalogueTests(unittest.TestCase):
    def test_every_article_would_be_accepted(self) -> None:
        for article in ARTICLES:
            with self.subTest(article["title"]):
                self.assertIn(article["parcelSize"], PARCEL_SIZES)
                self.assertIn(article["category"], CATALOGUE["categories"])
                self.assertGreaterEqual(len(article["description"]), 10)
                self.assertTrue(0 < article["price"] <= 50_000)
                self.assertTrue(1 <= len(article["photos"]) <= 5)

    def test_every_photo_is_used_credited_and_a_small_jpeg(self) -> None:
        files: set[str] = {p.name for p in (seed.HERE / "photos").iterdir()}
        credits: str = (seed.HERE / "CREDITS.md").read_text(encoding="utf-8")
        self.assertEqual(files, {photo for article in ARTICLES for photo in article["photos"]})
        for name in files:
            data: bytes = (seed.HERE / "photos" / name).read_bytes()
            self.assertIn(f"`{name}`", credits)
            self.assertTrue(data.startswith(b"\xff\xd8\xff"))
            self.assertLess(len(data), 500_000)


class SeedTests(unittest.TestCase):
    def test_fills_an_empty_site(self) -> None:
        site: FakeSite = FakeSite()
        self.assertEqual(run(site), 0)
        self.assertEqual({c["name"] for c in site.categories}, set(CATALOGUE["categories"]))
        self.assertEqual(len(site.articles), len(ARTICLES))
        self.assertEqual(len(site.ready), len(CATALOGUE["sellers"]))

    def test_running_twice_adds_nothing_but_restores_removed_articles(self) -> None:
        site: FakeSite = FakeSite()
        run(site)
        site.articles[0]["status"] = "Removed"
        run(site)
        self.assertEqual(len(site.articles), len(ARTICLES) + 1)
        self.assertEqual(len(site.shops), sum(len(s["shops"]) for s in CATALOGUE["sellers"]))
        self.assertEqual(len(site.categories), len(CATALOGUE["categories"]))

    def test_stops_before_publishing_anything_with_a_live_stripe_key(self) -> None:
        site: FakeSite = FakeSite(publishable_key="pk_live_x")
        with self.assertRaises(SystemExit):
            run(site)
        self.assertEqual((site.stripe_calls, site.shops, site.articles), (0, {}, []))

    def test_reports_sellers_who_cannot_sell_yet(self) -> None:
        site: FakeSite = FakeSite(payout_state="DocumentRequired")
        self.assertEqual(run(site), len(CATALOGUE["sellers"]))
        self.assertEqual(len(site.articles), len(ARTICLES))


if __name__ == "__main__":
    unittest.main()
