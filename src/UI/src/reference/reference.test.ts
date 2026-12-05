import { describe, expect, it } from 'vitest'
import { VendorKind } from '../lib/api/enums'
import { parseReferenceParams, toReferenceSearch } from './referenceParams'
import {
  NAME_MAX,
  locationSummary,
  searchRows,
  sortedByName,
  toRow,
  validateCoordinates,
  validateName,
  visibleDescription,
} from './referenceRows'
import type { ReferenceRow } from './referenceRows'
import { REFERENCE_TABLES, referenceErrorMessage } from './referenceTables'

const row = (displayName: string | null, description: string | null = displayName): ReferenceRow => ({ displayName, description })

describe('sortedByName', () => {
  it('sorts case-insensitively, tolerates missing names and does not mutate', () => {
    const input = [row('banana'), row('Apple'), row(null), row('cherry')]
    expect(sortedByName(input).map((r) => r.displayName)).toEqual([null, 'Apple', 'banana', 'cherry'])
    expect(input[0].displayName).toBe('banana')
    expect(sortedByName(undefined)).toEqual([])
  })
})

describe('searchRows', () => {
  const rows = [row('Corner Market', 'groceries nearby'), row('Noodle House'), row('Metro', 'bus and train')]
  it('matches name or description, case-insensitively', () => {
    expect(searchRows(rows, 'NOODLE').map((r) => r.displayName)).toEqual(['Noodle House'])
    expect(searchRows(rows, 'train').map((r) => r.displayName)).toEqual(['Metro'])
  })
  it('keeps everything for a blank query and nothing for no match', () => {
    expect(searchRows(rows, '  ')).toHaveLength(3)
    expect(searchRows(rows, 'zzz')).toEqual([])
  })
})

describe('validateName', () => {
  const rows = [row('Visa'), row('Cash')]
  it('requires a name within the length limit', () => {
    expect(validateName('   ', rows)).toBe('Enter a name')
    expect(validateName('x'.repeat(NAME_MAX), rows)).toBeNull()
    expect(validateName('x'.repeat(NAME_MAX + 1), rows)).toMatch(/under 64/)
  })
  it('rejects a name another row already has, ignoring case and padding', () => {
    expect(validateName(' visa ', rows)).toBe('That name already exists')
    expect(validateName('Debit', rows)).toBeNull()
  })
  it('lets a row keep its own name when editing it', () => {
    expect(validateName('Visa', rows, 0)).toBeNull()
    expect(validateName('Visa', rows, 1)).toBe('That name already exists')
  })
})

describe('toRow', () => {
  it('trims, and falls back to the name for a blank description', () => {
    expect(toRow({ displayName: '  Visa  ', description: '   ' })).toEqual({ displayName: 'Visa', description: 'Visa' })
    expect(toRow({ displayName: 'Visa', description: ' main card ' })).toEqual({ displayName: 'Visa', description: 'main card' })
  })
  it('copes with a description that was never filled in', () => {
    expect(toRow({ displayName: 'Visa' })).toEqual({ displayName: 'Visa', description: 'Visa' })
  })
  it('carries the necessity only when there is one', () => {
    expect(toRow({ displayName: 'Rent', description: '', necessity: 'Essential' })).toHaveProperty('necessity', 'Essential')
    expect(toRow({ displayName: 'Rent', description: '' })).not.toHaveProperty('necessity')
  })
})

describe('visibleDescription', () => {
  it('hides a description that only repeats the name', () => {
    expect(visibleDescription(row('Visa'))).toBe('')
    expect(visibleDescription(row('Visa', 'main card'))).toBe('main card')
    expect(visibleDescription(row('Visa', null))).toBe('')
  })
})

describe('reference params', () => {
  const parse = (q: string) => parseReferenceParams(new URLSearchParams(q))
  it('defaults to vendors and ignores unknown tables', () => {
    expect(parse('')).toEqual({ table: 'vendors', q: '' })
    expect(parse('table=bogus').table).toBe('vendors')
  })
  it('round-trips and omits defaults', () => {
    expect(toReferenceSearch(parse('')).toString()).toBe('')
    const state = { table: 'payment-methods' as const, q: 'vis' }
    expect(parseReferenceParams(toReferenceSearch(state))).toEqual(state)
  })
})

describe('vendor location', () => {
  it('sends blank text as null and keeps coordinates only as a pair', () => {
    expect(
      toRow({
        displayName: ' Example Cafe ',
        kind: VendorKind.Physical,
        address: '  ',
        city: ' Springfield ',
        latitude: 40.7,
        longitude: null,
      })
    ).toMatchObject({
      displayName: 'Example Cafe',
      kind: 'Physical',
      address: null,
      city: 'Springfield',
      region: null,
      latitude: null,
      longitude: null,
    })
    expect(toRow({ displayName: 'x', kind: VendorKind.Physical, latitude: 40.7, longitude: -74 })).toMatchObject({
      latitude: 40.7,
      longitude: -74,
    })
  })

  it('leaves location out for tables that have none, but sends every field for a vendor so a save never clears a place by accident', () => {
    expect(Object.keys(toRow({ displayName: 'Visa' }))).not.toContain('kind')
    expect(Object.keys(toRow({ displayName: 'Sample Shop', kind: VendorKind.Unclassified })).sort()).toEqual(
      ['address', 'city', 'country', 'description', 'displayName', 'kind', 'latitude', 'longitude', 'region'].sort()
    )
  })

  it('checks the coordinate pair', () => {
    expect(validateCoordinates(null, undefined)).toBeNull()
    expect(validateCoordinates(40.7, -74)).toBeNull()
    expect(validateCoordinates(40.7, null)).toMatch(/both/)
    expect(validateCoordinates(null, 5)).toMatch(/both/)
    expect(validateCoordinates(91, 0)).toMatch(/Latitude/)
    expect(validateCoordinates(0, -181)).toMatch(/Longitude/)
    expect(validateCoordinates(0, 0)).toBeNull() // a real point, not "empty"
  })

  it('summarizes kind and place for the list', () => {
    expect(locationSummary({})).toBe('')
    expect(locationSummary({ kind: VendorKind.Unclassified })).toBe('')
    expect(locationSummary({ kind: VendorKind.Remote })).toBe('Remote')
    expect(locationSummary({ kind: VendorKind.Physical, city: 'Springfield', region: 'IL' })).toBe('Physical · Springfield, IL')
    expect(locationSummary({ kind: VendorKind.Individual, city: 'Shelbyville', region: ' ' })).toBe('Individual · Shelbyville')
  })
})

describe('referenceErrorMessage', () => {
  const vendors = REFERENCE_TABLES.find((t) => t.key === 'vendors')!
  const http = (status: number, data?: unknown) => Object.assign(new Error('http'), { status, data })

  it('explains a refused delete (409) as "still used"', () => {
    expect(referenceErrorMessage(http(409), vendors, 'delete')).toMatch(/still used by expenses/)
  })

  it('does not blame "still used" for a failed save, whatever its status', () => {
    expect(referenceErrorMessage(http(409), vendors, 'save')).not.toMatch(/still used/)
    expect(referenceErrorMessage(http(400, { errors: { DisplayName: ['too long'] } }), vendors, 'save')).toBe(
      'Could not save the vendor: too long'
    )
  })

  it('blames the connection only when nothing answered', () => {
    expect(referenceErrorMessage(new TypeError('Failed to fetch'), vendors, 'delete')).toMatch(/Check your connection/)
    expect(referenceErrorMessage(http(500), vendors, 'delete')).toMatch(/server had a problem/)
  })
})
