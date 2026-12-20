import type { InstrumentAliasInput, InstrumentInput, InstrumentRow, PendingValue, SeedSecurity } from '../lib/api/generated'

export const blankSecurity: InstrumentInput = { symbol: null, cusip: null, isin: null, name: '', isCashEquivalent: false }

const CUSIP = /^[0-9A-Z]{8}[0-9]$/

/** A first draft of the security a pending value is about: the value goes where it looks to belong. */
export const securityFor = (pending: PendingValue): InstrumentInput => {
  if (pending.kind === 'Name') return { ...blankSecurity, name: pending.value }
  const identifier = CUSIP.test(pending.value) ? { cusip: pending.value } : { symbol: pending.value }
  return { ...blankSecurity, ...identifier, name: pending.sampleName ?? '' }
}

/**
 * The alias that makes a pending value mean a security (or, with null, none). An identifier means the same everywhere;
 * a name only at the institution that printed it.
 */
export const aliasFor = (pending: PendingValue, instrumentID: number | null): InstrumentAliasInput => ({
  institution: pending.kind === 'Name' ? pending.institution : null,
  kind: pending.kind,
  value: pending.value,
  instrumentID,
  removed: false,
})

/** Whether the security created from a pending value still needs an alias to be found by it. */
export const needsAlias = (pending: PendingValue, input: InstrumentInput) =>
  pending.kind === 'Name' || ![input.symbol, input.cusip, input.isin].some((id) => id?.trim() === pending.value)

export const securityText = (i: InstrumentRow) => [i.symbol, i.name, i.cusip, i.isin].filter(Boolean).join(' · ')

export const searchSecurities = (securities: InstrumentRow[], text: string) => {
  const words = text.toLowerCase().split(/\s+/).filter(Boolean)
  return securities.filter((s) => words.every((w) => securityText(s).toLowerCase().includes(w)))
}

/** The reviewed list the master is first filled from, as a JSON file. */
export const parseSeed = (text: string): SeedSecurity[] | null => {
  try {
    const list: unknown = JSON.parse(text)
    return Array.isArray(list) &&
      list.length > 0 &&
      list.every((e: Partial<SeedSecurity> | null) => typeof e?.instrument?.name === 'string')
      ? (list as SeedSecurity[])
      : null
  } catch {
    return null
  }
}
