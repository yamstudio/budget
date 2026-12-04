import { describe, expect, it } from 'vitest'
import { normalizeAddress } from './address'
import { distanceKm, inRegion, isAmbiguous, parseReverse, parseSearch, reverseParams, searchParams, searchProblem } from './geocode'

const place = (lat: string, lon: string, address: Record<string, string>) => ({ lat, lon, display_name: 'Example place', address })

describe('normalizeAddress', () => {
  it('uses USPS suffixes and directionals and drops periods', () => {
    expect(normalizeAddress('43 East 28th Street')).toBe('43 E 28th St')
    expect(normalizeAddress('1 Example Street')).toBe('1 Example St')
    expect(normalizeAddress('10 W. Main Ave.')).toBe('10 W Main Ave')
    expect(normalizeAddress('5 Main Street North')).toBe('5 Main St N')
    expect(normalizeAddress('7 Example Boulevard')).toBe('7 Example Blvd')
  })
  it('leaves a leading directional that is part of the street name alone', () => {
    expect(normalizeAddress('North Avenue')).toBe('North Ave')
    expect(normalizeAddress('')).toBe('')
  })
})

describe('searchProblem and searchParams', () => {
  it('needs a city', () => {
    expect(searchProblem({ address: '1 Example St' })).toBe('Enter a city first')
    expect(searchProblem({ city: ' ' })).toBe('Enter a city first')
    expect(searchProblem({ city: 'Springfield' })).toBeNull()
  })
  it('sends only the street, city, region and country', () => {
    const p = searchParams({ address: '1 Example St', city: 'Springfield', region: 'IL', country: 'US' })
    expect(Object.fromEntries(p)).toEqual({
      format: 'jsonv2',
      addressdetails: '1',
      limit: '5',
      street: '1 Example St',
      city: 'Springfield',
      state: 'IL',
      countrycodes: 'us',
    })
  })
  it('omits blanks and passes a country name through', () => {
    const p = searchParams({ address: '  ', city: 'Springfield', country: 'Exampleland' })
    expect(p.has('street')).toBe(false)
    expect(p.has('state')).toBe(false)
    expect(p.get('country')).toBe('Exampleland')
    expect(p.has('countrycodes')).toBe(false)
  })
  it('builds a reverse query', () => {
    expect(Object.fromEntries(reverseParams({ latitude: 40.5, longitude: -75.25 }))).toMatchObject({
      lat: '40.5',
      lon: '-75.25',
      zoom: '18',
    })
  })
})

describe('parseSearch and parseReverse', () => {
  const raw = place('40.5000004', '-75.2500004', {
    house_number: '1',
    road: 'Example Street',
    city: 'Springfield',
    'ISO3166-2-lvl4': 'US-IL',
    country_code: 'us',
  })
  it('maps a result to the form fields, normalized and rounded', () => {
    expect(parseSearch([raw])).toEqual([
      {
        point: { latitude: 40.5, longitude: -75.25 },
        label: 'Example place',
        address: '1 Example St',
        city: 'Springfield',
        region: 'IL',
        country: 'US',
      },
    ])
  })
  it('falls back from city to town or village, and copes with no street', () => {
    const [c] = parseSearch([place('1', '2', { village: 'Smallville', 'ISO3166-2-lvl4': 'US-KS', country_code: 'us' })])
    expect(c).toMatchObject({ city: 'Smallville', address: '', region: 'KS' })
  })
  it('drops unusable results and non-arrays', () => {
    expect(parseSearch([{ lat: 'x', lon: '1' }, { display_name: 'no point' }])).toEqual([])
    expect(parseSearch({ error: 'nope' })).toEqual([])
    expect(parseSearch(null)).toEqual([])
  })
  it('parses a reverse result and rejects an error', () => {
    expect(parseReverse(raw)?.address).toBe('1 Example St')
    expect(parseReverse({ error: 'Unable to geocode' })).toBeNull()
    expect(parseReverse(null)).toBeNull()
  })
})

describe('region and ambiguity', () => {
  const near = { point: { latitude: 40, longitude: -75 }, label: '', address: '', city: '', region: 'IL', country: 'US' }
  const farSameRegion = { ...near, point: { latitude: 41, longitude: -75 } }
  const otherRegion = { ...near, region: 'OH' }
  it('keeps only the expected region when one is given', () => {
    expect(inRegion([near, otherRegion], 'il')).toEqual([near])
    expect(inRegion([near, otherRegion], '')).toEqual([near, otherRegion])
    expect(inRegion([{ ...near, region: '' }], 'IL')).toHaveLength(1)
  })
  it('flags candidates more than a few km apart', () => {
    expect(distanceKm(near.point, farSameRegion.point)).toBeCloseTo(111.2, 0)
    expect(isAmbiguous([near, farSameRegion])).toBe(true)
    expect(isAmbiguous([near, { ...near, point: { latitude: 40.01, longitude: -75 } }])).toBe(false)
    expect(isAmbiguous([near])).toBe(false)
  })
})
