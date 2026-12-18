/**
 * The inbox's dates (#38): a whole month (?month=2026-11) or a range of days (?from=2026-11-01&to=2026-11-10), kept in
 * the address so the review screen can carry them back. A range that is exactly one month is written as the month.
 */
export type InboxPeriod = { month: string } | { from: string; to: string }

/** [first day, last day] as local-midnight timestamps, as Naive UI's date pickers use them. */
export type DayRange = [number, number]

type Query = Record<string, unknown>

const pad = (n: number) => String(n).padStart(2, '0')
const day = (t: number) => {
  const d = new Date(t)
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
}
const parseDay = (s: unknown) => {
  const m = typeof s === 'string' ? /^(\d{4})-(\d{2})-(\d{2})$/.exec(s) : null
  return m ? new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3])).getTime() : null
}

/** The whole month that holds this day. */
export function monthOf(t: number): DayRange {
  const d = new Date(t)
  return [new Date(d.getFullYear(), d.getMonth(), 1).getTime(), new Date(d.getFullYear(), d.getMonth() + 1, 0).getTime()]
}

/** The dates in the address; the current month when there are none. */
export function rangeFromQuery(query: Query): DayRange {
  const from = parseDay(query.from)
  const to = parseDay(query.to)
  if (from !== null && to !== null && from <= to) return [from, to]
  const m = typeof query.month === 'string' ? /^(\d{4})-(\d{2})$/.exec(query.month) : null
  return monthOf(m ? new Date(Number(m[1]), Number(m[2]) - 1, 1).getTime() : Date.now())
}

export function periodOf([from, to]: DayRange): InboxPeriod {
  const [first, last] = monthOf(from)
  return from === first && to === last ? { month: day(from).slice(0, 7) } : { from: day(from), to: day(to) }
}

/** The period the address holds, as it should travel on: the current month when there is none. */
export function periodFromQuery(query: Query): InboxPeriod {
  return periodOf(rangeFromQuery(query))
}
