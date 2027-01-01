import { listAdminArticles, type AdminArticle } from "./api/admin";
import { createCategory, listCategories, publishArticle, type Category } from "./api/catalog";
import { getPreferences, listSubscriptions, savePreferences, subscribe, type NotificationPreferences, type Subscription } from "./api/notification";
import { getPayoutStatus, savePayoutAccount, type PayoutStatus } from "./api/orders";
import { apiConfig } from "./config";
import { decodeJwt } from "./jwt";
import { preparePhoto } from "./photo";
import { createBankAccountToken, createIdentityToken } from "./stripe";

/**
 * Remplit un environnement de test depuis le navigateur d'un admin, avec les mêmes API que tout le monde :
 * les articles suivent le contrôle automatique, et aucun service ne contient de code de démonstration.
 * Relançable : ce qui existe déjà est gardé.
 */

export interface DemoArticle {
  title: string;
  description: string;
  price: number;
  parcelSize: string;
  category: string;
  photos: string[];
}

export interface DemoSeller {
  name: string;
  articles: DemoArticle[];
}

export interface DemoCatalogue {
  categories: string[];
  buyer: string;
  sellers: DemoSeller[];
}

export interface DemoOptions {
  adminToken: string;
  /** Les comptes de démo en sont dérivés (nom+vendeur1@...) : leurs mails arrivent dans la boîte de l'admin. */
  adminEmail: string;
  /** Mot de passe donné à tous les comptes de démo. */
  password: string;
  onProgress: (message: string) => void;
}

/** Limite de GET /admin/articles : au-delà, on ne sait plus ce qui existe déjà. */
const ADMIN_ARTICLES_LIMIT: number = 500;
const RETRY_DELAY_MS: number = 20_000;
const BUYER_INTERESTS: readonly string[] = ["Game Boy", "vinyle"];
const MAX_RETRIES: number = 8;
const VERIFICATION_DELAY_MS: number = 3_000;
const VERIFICATION_ATTEMPTS: number = 10;

const wait = (ms: number): Promise<void> => new Promise((resolve) => setTimeout(resolve, ms));

export async function isDemoDataEnabled(): Promise<boolean> {
  const res: Response = await fetch("/api/demo", { cache: "no-store" });
  return res.ok && ((await res.json()) as { enabled: boolean }).enabled;
}

/** Appel à Identity ; attend et recommence si le site limite le débit (10 connexions par minute). */
async function postIdentity(path: string, body: object, onProgress: DemoOptions["onProgress"], token?: string): Promise<Response> {
  for (let retry: number = 0; ; retry++) {
    const res: Response = await fetch(`${apiConfig.identity}/auth/${path}`, {
      method: "POST",
      headers: { "Content-Type": "application/json", ...(token ? { Authorization: `Bearer ${token}` } : {}) },
      body: JSON.stringify(body),
    });
    if (res.status !== 429) return res;
    if (retry === MAX_RETRIES) throw new Error("Le site limite toujours les connexions. Relancez dans quelques minutes.");
    onProgress("Le site limite le nombre de connexions par minute : pause de 20 secondes…");
    await wait(RETRY_DELAY_MS);
  }
}

interface Session {
  accessToken: string;
  refreshToken: string;
}

/** Crée le compte s'il n'existe pas, puis s'y connecte : prouve que le mot de passe annoncé l'ouvre. */
async function openAccount(email: string, displayName: string, { password, onProgress }: DemoOptions): Promise<Session> {
  const created: Response = await postIdentity("register", { email, password, displayName }, onProgress);
  if (!created.ok && created.status !== 409) throw new Error(`Impossible de créer le compte ${email}.`);
  const login: Response = await postIdentity("login", { email, password }, onProgress);
  if (login.status === 401) throw new Error("Les comptes de démo existent déjà avec un autre mot de passe : reprenez le même.");
  if (login.status === 403) throw new Error(`Le compte ${email} est suspendu : réactivez-le dans l'onglet Utilisateurs.`);
  if (!login.ok) throw new Error(`Connexion impossible au compte ${email}.`);
  return (await login.json()) as Session;
}

/** Crée le vendeur s'il n'existe pas et renvoie un jeton portant le rôle vendeur. */
async function openSeller(email: string, displayName: string, options: DemoOptions): Promise<string> {
  const session: Session = await openAccount(email, displayName, options);
  const seller: Response = await postIdentity("become-seller", {}, options.onProgress, session.accessToken);
  const refreshed: Response = await postIdentity("refresh", { refreshToken: session.refreshToken }, options.onProgress);
  if (!seller.ok || !refreshed.ok) throw new Error(`Le compte ${email} n'a pas pu devenir vendeur.`);
  return ((await refreshed.json()) as Session).accessToken;
}

/** Donne au vendeur une identité et un RIB de test, sinon ses articles ne sont pas achetables. */
async function setUpPayouts(token: string, name: string, initial: PayoutStatus): Promise<PayoutStatus> {
  let status: PayoutStatus = initial;
  if (status.state === "None" || status.state === "Incomplete") {
    const [firstName, ...lastName]: string[] = name.split(" ");
    // Date de naissance, adresse et IBAN de test documentés par Stripe : acceptés d'office.
    const [accountToken, bankAccountToken]: string[] = await Promise.all([
      createIdentityToken(status.publishableKey, {
        firstName,
        lastName: lastName.join(" "),
        birthDate: "1901-01-01",
        phone: "06 12 34 56 78",
        addressLine: "address_full_match",
        postalCode: "75001",
        city: "Paris",
      }),
      createBankAccountToken(status.publishableKey, name, "FR1420041010050500013M02606"),
    ]);
    status = await savePayoutAccount(token, { accountToken, bankAccountToken });
  }
  for (let i: number = 0; i < VERIFICATION_ATTEMPTS && (status.state === "Verifying" || status.state === "Incomplete"); i++) {
    await wait(VERIFICATION_DELAY_MS);
    status = await getPayoutStatus(token);
  }
  return status;
}

async function loadPhoto(name: string): Promise<string> {
  const res: Response = await fetch(`/demo/photos/${name}`);
  if (!res.ok) throw new Error(`Photo ${name} introuvable.`);
  return preparePhoto(new File([await res.blob()], name, { type: "image/jpeg" }));
}

/** Donne à l'acheteur des centres d'intérêt, pour montrer la rangée « Pour vous ». Un résumé par jour : sinon il reçoit un email par article. */
async function setUpInterests(token: string): Promise<void> {
  const known: string[] = (await listSubscriptions(token)).map((s: Subscription) => s.keyword);
  if (known.length === 0) {
    const preferences: NotificationPreferences = await getPreferences(token);
    await savePreferences(token, { ...preferences, interests: { ...preferences.interests, email: "Daily" } });
  }
  for (const keyword of BUYER_INTERESTS.filter((k: string) => !known.includes(k))) await subscribe(token, keyword);
}

let running: boolean = false;

/**
 * Une seule création à la fois, même si l'on quitte la page puis y revient : deux en parallèle feraient des doublons.
 * @returns le nombre de vendeurs dont les articles ne peuvent pas encore être achetés.
 */
export async function createDemoData(options: DemoOptions): Promise<number> {
  if (running) throw new Error("Une création est déjà en cours dans cet onglet du navigateur.");
  running = true;
  try {
    return await fillSite(options);
  } finally {
    running = false;
  }
}

/** @returns faux si les articles de ce vendeur ne peuvent pas encore être achetés. */
async function preparePayouts(token: string, name: string, onProgress: DemoOptions["onProgress"]): Promise<boolean> {
  const payout: PayoutStatus | Error = await getPayoutStatus(token).catch((err: Error) => err);
  if (!(payout instanceof Error) && !payout.publishableKey.startsWith("pk_test_")) {
    throw new Error("Clé Stripe réelle sur cet environnement : aucun article de démonstration ne sera publié.");
  }
  try {
    if (payout instanceof Error) throw payout;
    const { state }: PayoutStatus = await setUpPayouts(token, name, payout);
    if (state !== "Ready") throw new Error(`état ${state}`);
    onProgress("Paiements prêts");
    return true;
  } catch (err) {
    onProgress(`Paiements pas prêts (${err instanceof Error ? err.message : "erreur inconnue"})`);
    return false;
  }
}

async function fillSite(options: DemoOptions): Promise<number> {
  const { adminToken, adminEmail, onProgress }: DemoOptions = options;
  const res: Response = await fetch("/demo/catalogue.json");
  if (!res.ok) throw new Error("Catalogue de démonstration introuvable.");
  const catalogue: DemoCatalogue = await res.json();

  const existing: AdminArticle[] = await listAdminArticles(adminToken);
  if (existing.length >= ADMIN_ARTICLES_LIMIT) {
    throw new Error("Trop d'articles sur ce site pour savoir lesquels existent déjà.");
  }

  const known: Set<string> = new Set((await listCategories()).map((c: Category) => c.name.toLowerCase()));
  for (const name of catalogue.categories.filter((category: string) => !known.has(category.toLowerCase()))) {
    await createCategory(adminToken, name);
    onProgress(`Catégorie créée : ${name}`);
  }
  const categoryIds: Map<string, string> = new Map((await listCategories()).map((c: Category) => [c.name.toLowerCase(), c.id]));

  const at: number = adminEmail.lastIndexOf("@");
  const demoEmail = (alias: string): string => `${adminEmail.slice(0, at).split("+")[0]}+${alias}${adminEmail.slice(at)}`;
  const buyer: Session = await openAccount(demoEmail("acheteur"), catalogue.buyer, options);
  await setUpInterests(buyer.accessToken);
  onProgress(`Compte acheteur : ${demoEmail("acheteur")}`);

  let notReady: number = 0;
  for (const [index, seller] of catalogue.sellers.entries()) {
    const email: string = demoEmail(`vendeur${index + 1}`);
    const token: string = await openSeller(email, seller.name, options);
    onProgress(`Compte vendeur : ${email} (${seller.name})`);

    if (!(await preparePayouts(token, seller.name, onProgress))) notReady++;

    const sellerId: string | undefined = decodeJwt(token)?.sub;
    const mine: AdminArticle[] = existing.filter((a: AdminArticle) => a.sellerId === sellerId && a.status !== "Removed");
    const titles: Set<string> = new Set(mine.map((a: AdminArticle) => a.title));
    const missing: DemoArticle[] = seller.articles.filter((article: DemoArticle) => !titles.has(article.title));
    for (const { category, photos, ...article } of missing) {
      await publishArticle(token, {
        ...article,
        categoryId: categoryIds.get(category.toLowerCase()) ?? "",
        photos: await Promise.all(photos.map(loadPhoto)),
      });
    }
    onProgress(`${seller.name} : ${missing.length} article(s) créé(s), ${seller.articles.length - missing.length} déjà là`);
  }
  return notReady;
}
