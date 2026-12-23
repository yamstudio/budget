import { describe, expect, it } from 'vitest'
import type { PendingValue } from '../lib/api/generated'
import { aliasFor, needsAlias, parseSeed, securityFor } from './securitiesRows'

const pending = (extra: Partial<PendingValue>): PendingValue => ({
  institution: 'inst1',
  kind: 'Symbol',
  value: 'EXF',
  sampleName: 'Example Fund',
  lines: 2,
  ...extra,
})

describe('pending values', () => {
  it('drafts a security with the value where it looks to belong', () => {
    expect(securityFor(pending({}))).toMatchObject({ symbol: 'EXF', cusip: null, name: 'Example Fund' })
    expect(securityFor(pending({ value: '123456782' }))).toMatchObject({ symbol: null, cusip: '123456782' })
    expect(securityFor(pending({ kind: 'Name', value: 'Some Fund' }))).toMatchObject({ symbol: null, name: 'Some Fund' })
  })

  it('keeps a name to its institution and lets an identifier hold everywhere', () => {
    expect(aliasFor(pending({ kind: 'Name' }), 3)).toMatchObject({ institution: 'inst1', instrumentID: 3 })
    expect(aliasFor(pending({}), null)).toMatchObject({ institution: null, instrumentID: null })
  })

  it('needs an alias only when the security does not carry the value itself', () => {
    expect(needsAlias(pending({}), securityFor(pending({})))).toBe(false)
    expect(needsAlias(pending({}), { ...securityFor(pending({})), symbol: 'OTHER' })).toBe(true)
    expect(needsAlias(pending({ kind: 'Name' }), securityFor(pending({ kind: 'Name' })))).toBe(true)
  })

  it('reads a seed file or refuses it', () => {
    expect(parseSeed('[{"instrument":{"name":"A","isCashEquivalent":false}}]')).toHaveLength(1)
    expect(parseSeed('[]')).toBeNull()
    expect(parseSeed('{"name":"A"}')).toBeNull()
    expect(parseSeed('not json')).toBeNull()
  })
})
