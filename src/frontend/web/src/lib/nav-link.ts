/** Style commun aux liens du menu, celui de la page ouverte étant souligné. */
export function navLinkClass(active: boolean): string {
  return `inline-flex min-h-10 items-center gap-1.5 border-b-2 font-medium transition-colors focus-visible:-outline-offset-2 ${
    active ? "border-brand text-foreground" : "border-transparent text-muted hover:text-foreground"
  }`;
}
