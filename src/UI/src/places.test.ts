import { describe, expect, it } from 'vitest'
import { VendorKind } from './gensrc/Api'
import { mapLink, placeLine, placePoint, vendorPlaceMap } from './places'

describe('placeLine', () => {
  it('joins city, region and address for a physical vendor', () => {
    expect(placeLine({ kind: VendorKind.Physical, city: 'Springfield', region: 'IL', address: '1 Example St' })).toBe(
      'Springfield, IL · 1 Example St'
    )
  })
  it('copes with missing parts and blanks', () => {
    expect(placeLine({ kind: VendorKind.Physical, city: ' Springfield ', region: '', address: null })).toBe('Springfield')
    expect(placeLine({ kind: VendorKind.Physical, address: '1 Example St' })).toBe('1 Example St')
    expect(placeLine({ kind: VendorKind.Physical })).toBe('')
  })
  it('says Online for remote vendors and nothing for the rest', () => {
    expect(placeLine({ kind: VendorKind.Remote, city: 'Springfield' })).toBe('Online')
    expect(placeLine({ kind: VendorKind.Individual, city: 'Springfield', address: '1 Example St' })).toBe('')
    expect(placeLine({ kind: VendorKind.Unclassified, city: 'Springfield' })).toBe('')
    expect(placeLine(undefined)).toBe('')
  })
})

describe('placePoint', () => {
  it('returns a point only when both coordinates exist and the vendor is not an individual', () => {
    expect(placePoint({ kind: VendorKind.Physical, latitude: 10, longitude: 20 })).toEqual({ latitude: 10, longitude: 20 })
    expect(placePoint({ kind: VendorKind.Physical, latitude: 0, longitude: 0 })).toEqual({ latitude: 0, longitude: 0 })
    expect(placePoint({ kind: VendorKind.Physical, latitude: 10, longitude: null })).toBeNull()
    expect(placePoint({ kind: VendorKind.Individual, latitude: 10, longitude: 20 })).toBeNull()
    expect(placePoint(undefined)).toBeNull()
  })
})

describe('mapLink', () => {
  it('builds an OpenStreetMap link for the point', () => {
    expect(mapLink(40.5, -75.25)).toBe('https://www.openstreetmap.org/?mlat=40.5&mlon=-75.25#map=17/40.5/-75.25')
  })
})

describe('vendorPlaceMap', () => {
  it('maps vendors that have a place to a short line without the street', () => {
    const map = vendorPlaceMap([
      {
        vendorID: 1,
        displayName: 'A',
        description: '',
        kind: VendorKind.Physical,
        city: 'Springfield',
        region: 'IL',
        address: '1 Example St',
      },
      { vendorID: 2, displayName: 'B', description: '', kind: VendorKind.Remote },
      { vendorID: 3, displayName: 'C', description: '', kind: VendorKind.Physical },
    ])
    expect([...map]).toEqual([
      [1, 'Springfield, IL'],
      [2, 'Online'],
    ])
    expect(vendorPlaceMap(undefined).size).toBe(0)
  })
})
