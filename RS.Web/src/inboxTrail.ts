/**
 * The order of the inbox list a researcher is working through, so that after saving an article the review screen
 * opens the one below it (not the top of the month). Kept in localStorage, so a review opened in a new tab finds it.
 * One list per filter (month, source, part): the review screen carries the same filter in its address.
 */
const prefix = 'inboxTrail:'
const maxLists = 10

type Filter = Record<string, string | undefined>

function key(filter: Filter) {
  return prefix + ['month', 'from', 'to', 'source', 'part'].map((k) => filter[k] ?? '').join('|')
}

/** Remember the articles of the list, in the order shown. */
export function rememberTrail(filter: Filter, articleIds: string[]) {
  try {
    localStorage.setItem(key(filter), JSON.stringify({ at: Date.now(), ids: articleIds }))
    // Keep only the most recent lists.
    const lists = Object.keys(localStorage)
      .filter((k) => k.startsWith(prefix))
      .map((k) => ({ k, at: (JSON.parse(localStorage.getItem(k) ?? '{}') as { at?: number }).at ?? 0 }))
      .sort((a, b) => b.at - a.at)
    for (const old of lists.slice(maxLists)) localStorage.removeItem(old.k)
  } catch {
    // Storage full or blocked: "next" falls back to the inbox.
  }
}

/**
 * The articles after this one in the remembered list, nearest first; null when the list is unknown or does not hold
 * the article.
 */
export function articlesAfter(filter: Filter, articleId: string): string[] | null {
  try {
    const stored = localStorage.getItem(key(filter))
    if (!stored) return null
    const ids = (JSON.parse(stored) as { ids?: string[] }).ids ?? []
    const index = ids.indexOf(articleId)
    return index < 0 ? null : ids.slice(index + 1)
  } catch {
    return null
  }
}

/** Take a handled article out of the remembered list, so going back and forth does not offer it again. */
export function forgetArticle(filter: Filter, articleId: string) {
  try {
    const stored = localStorage.getItem(key(filter))
    if (!stored) return
    const list = JSON.parse(stored) as { at: number; ids: string[] }
    localStorage.setItem(key(filter), JSON.stringify({ ...list, ids: list.ids.filter((id) => id !== articleId) }))
  } catch {
    // Nothing to do.
  }
}
