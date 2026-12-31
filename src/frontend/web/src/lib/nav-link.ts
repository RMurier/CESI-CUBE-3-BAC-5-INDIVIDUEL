/** Style commun aux liens du menu, celui de la page ouverte étant souligné de jaune. */
export function navLinkClass(active: boolean): string {
  return `inline-flex min-h-10 items-center gap-1.5 border-b-4 font-semibold transition-colors focus-visible:-outline-offset-2 ${
    active ? "border-sun text-foreground" : "border-transparent text-muted hover:text-foreground"
  }`;
}
