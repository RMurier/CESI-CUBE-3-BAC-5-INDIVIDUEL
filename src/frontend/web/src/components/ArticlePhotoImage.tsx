import type { ReactElement } from "react";
import Image from "next/image";
import { articlePhotoUrl, type Article, type ArticlePhoto } from "@/lib/api/catalog";

/** `unoptimized` : la photo vient de l'API Catalog, déjà réduite par le navigateur du vendeur. */
export function ArticlePhotoImage({
  article,
  photo,
  alt,
  className,
}: {
  article: Pick<Article, "id">;
  photo: ArticlePhoto;
  alt: string;
  className: string;
}): ReactElement {
  return (
    <Image unoptimized src={articlePhotoUrl(article.id, photo.id)} alt={alt} width={800} height={600} className={className} />
  );
}
