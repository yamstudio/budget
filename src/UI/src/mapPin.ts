import { VendorKind } from './lib/api/enums'
import type { Vendor } from './lib/api/generated'

export interface Point {
  latitude: number
  longitude: number
}

export interface MapView {
  center: [number, number]
  zoom: number
}

/** Six decimals is about 10 cm, which is what the API stores. */
export const roundCoordinate = (value: number): number => Math.round(value * 1e6) / 1e6

/** A point from map coordinates: rounded, with longitude wrapped into -180..180 (a map dragged around the world reports more). */
export const toPoint = (latitude: number, longitude: number): Point => ({
  latitude: roundCoordinate(Math.max(-90, Math.min(90, latitude))),
  longitude: roundCoordinate(((((longitude + 180) % 360) + 360) % 360) - 180),
})

/** True for vendors whose place may be edited on a map: not Remote (no place) and not Individual (private). */
export const hasMapPlace = (kind: VendorKind | undefined): boolean => kind !== VendorKind.Remote && kind !== VendorKind.Individual

/** The points of other vendors, used only to decide where an empty map starts. Never includes individuals. */
export const vendorPoints = (vendors: Pick<Vendor, 'kind' | 'latitude' | 'longitude'>[]): Point[] =>
  vendors.flatMap((v) =>
    v.kind !== VendorKind.Individual && typeof v.latitude === 'number' && typeof v.longitude === 'number'
      ? [{ latitude: v.latitude, longitude: v.longitude }]
      : []
  )

const WORLD: MapView = { center: [20, 0], zoom: 2 }

/** Where an empty map starts: around the existing points (zoomed by how spread out they are), or the whole world. */
export const startView = (points: Point[]): MapView => {
  if (points.length === 0) return WORLD
  const lats = points.map((p) => p.latitude)
  const lngs = points.map((p) => p.longitude)
  const spread = Math.max(Math.max(...lats) - Math.min(...lats), Math.max(...lngs) - Math.min(...lngs))
  return {
    center: [(Math.max(...lats) + Math.min(...lats)) / 2, (Math.max(...lngs) + Math.min(...lngs)) / 2],
    zoom: spread < 0.5 ? 11 : spread < 5 ? 7 : 3,
  }
}
