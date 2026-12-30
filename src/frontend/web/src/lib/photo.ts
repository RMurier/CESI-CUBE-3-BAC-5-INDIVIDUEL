export const MAX_PHOTOS: number = 5;

/** Assez pour un affichage plein écran ; une photo réduite pèse quelques centaines de Ko. */
const MAX_SIDE_PX: number = 1600;
const JPEG_QUALITY: number = 0.85;

/**
 * Réduit une photo et la réencode en JPEG, en base64 sans préfixe. Le réencodage supprime aussi les
 * métadonnées : une photo de téléphone contient souvent la position GPS du vendeur.
 */
export async function preparePhoto(file: File): Promise<string> {
  let bitmap: ImageBitmap;
  try {
    bitmap = await createImageBitmap(file);
  } catch {
    throw new Error(`« ${file.name} » n'est pas une image lisible.`);
  }

  try {
    const scale: number = Math.min(1, MAX_SIDE_PX / Math.max(bitmap.width, bitmap.height));
    const canvas: HTMLCanvasElement = document.createElement("canvas");
    canvas.width = Math.max(1, Math.round(bitmap.width * scale));
    canvas.height = Math.max(1, Math.round(bitmap.height * scale));

    const context: CanvasRenderingContext2D | null = canvas.getContext("2d");
    if (!context) throw new Error("Ce navigateur ne permet pas de préparer les photos.");
    // Le JPEG n'a pas de transparence : sans fond, elle deviendrait noire.
    context.fillStyle = "#fff";
    context.fillRect(0, 0, canvas.width, canvas.height);
    context.drawImage(bitmap, 0, 0, canvas.width, canvas.height);

    return canvas.toDataURL("image/jpeg", JPEG_QUALITY).split(",")[1];
  } finally {
    bitmap.close();
  }
}
