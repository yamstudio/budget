import { describe, expect, it } from 'vitest'
import { VendorKind } from './lib/api/enums'
import { hasMapPlace, roundCoordinate, startView, toPoint, vendorPoints } from './mapPin'

describe('roundCoordinate and toPoint', () => {
  it('rounds to six decimals', () => {
    expect(roundCoordinate(40.123456789)).toBe(40.123457)
    expect(toPoint(40.1234567, -75.7654321)).toEqual({ latitude: 40.123457, longitude: -75.765432 })
  })
  it('wraps longitude and clamps latitude', () => {
    expect(toPoint(10, 190)).toEqual({ latitude: 10, longitude: -170 })
    expect(toPoint(10, -190)).toEqual({ latitude: 10, longitude: 170 })
    expect(toPoint(10, 540).longitude).toBe(-180)
    expect(toPoint(95, 0).latitude).toBe(90)
    expect(toPoint(-95, 0).latitude).toBe(-90)
  })
})

describe('hasMapPlace', () => {
  it('excludes remote vendors and individuals', () => {
    expect(hasMapPlace(VendorKind.Physical)).toBe(true)
    expect(hasMapPlace(VendorKind.Unclassified)).toBe(true)
    expect(hasMapPlace(undefined)).toBe(true)
    expect(hasMapPlace(VendorKind.Remote)).toBe(false)
    expect(hasMapPlace(VendorKind.Individual)).toBe(false)
  })
})

describe('vendorPoints and startView', () => {
  const vendors = [
    { kind: VendorKind.Physical, latitude: 40, longitude: -75 },
    { kind: VendorKind.Physical, latitude: 40.2, longitude: -75.1 },
    { kind: VendorKind.Individual, latitude: 10, longitude: 10 },
    { kind: VendorKind.Physical, latitude: null, longitude: null },
  ]
  it('keeps only vendors with a point and never individuals', () => {
    expect(vendorPoints(vendors)).toEqual([
      { latitude: 40, longitude: -75 },
      { latitude: 40.2, longitude: -75.1 },
    ])
  })
  it('starts on the world with no points and zooms by spread otherwise', () => {
    expect(startView([])).toEqual({ center: [20, 0], zoom: 2 })
    expect(startView(vendorPoints(vendors))).toEqual({ center: [40.1, -75.05], zoom: 11 })
    expect(
      startView([
        { latitude: 40, longitude: -75 },
        { latitude: 42, longitude: -75 },
      ]).zoom
    ).toBe(7)
    expect(
      startView([
        { latitude: 40, longitude: -75 },
        { latitude: 60, longitude: -75 },
      ]).zoom
    ).toBe(3)
  })
})
