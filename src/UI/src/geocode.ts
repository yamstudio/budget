import { normalizeAddress } from './address'
import { roundCoordinate } from './mapPin'
import type { Point } from './mapPin'

/** One place a geocoder offers, in the shape of the vendor form (street line, postal city, region code, country code). */
export interface Candidate {
  point: Point
  /** The geocoder's own one-line description, shown to help the user choose. */
  label: string
  address: string
  city: string
  region: string
  country: string
}

export interface SearchInput {
  address?: string | null
  city?: string | null
  region?: string | null
  country?: string | null
}

const clean = (value: string | null | undefined) => value?.trim() ?? ''

/** A search needs a city: a street address alone can be confidently wrong, in another town of the same state. */
export const searchProblem = (input: SearchInput): string | null => (clean(input.city) ? null : 'Enter a city first')

/**
 * The query parameters for a search. Only the street line, city, region and country are sent: never a vendor name,
 * amounts or dates (docs/vendor-places.md, "Privacy and data rules").
 */
export const searchParams = (input: SearchInput, limit = 5): URLSearchParams => {
  const params = new URLSearchParams({ format: 'jsonv2', addressdetails: '1', limit: String(limit) })
  const street = clean(input.address)
  const country = clean(input.country)
  if (street) params.set('street', street)
  params.set('city', clean(input.city))
  if (clean(input.region)) params.set('state', clean(input.region))
  if (/^[A-Za-z]{2}$/.test(country)) params.set('countrycodes', country.toLowerCase())
  else if (country) params.set('country', country)
  return params
}

export const reverseParams = (point: Point): URLSearchParams =>
  new URLSearchParams({ format: 'jsonv2', addressdetails: '1', zoom: '18', lat: String(point.latitude), lon: String(point.longitude) })

interface RawPlace {
  lat?: string
  lon?: string
  display_name?: string
  address?: Record<string, string | undefined>
}

const first = (...values: (string | undefined)[]) => values.find((v) => v && v.trim() !== '')?.trim() ?? ''

const toCandidate = (raw: RawPlace): Candidate | null => {
  const lat = Number(raw.lat)
  const lon = Number(raw.lon)
  if (raw.lat === undefined || raw.lon === undefined || !Number.isFinite(lat) || !Number.isFinite(lon)) return null
  const a = raw.address ?? {}
  const street = [a.house_number, a.road].filter(Boolean).join(' ')
  const subdivision = a['ISO3166-2-lvl4'] ?? a['ISO3166-2-lvl6'] ?? ''
  return {
    point: { latitude: roundCoordinate(lat), longitude: roundCoordinate(lon) },
    label: raw.display_name ?? '',
    address: street ? normalizeAddress(street) : '',
    city: first(a.city, a.town, a.village, a.hamlet, a.municipality, a.suburb),
    region: subdivision.includes('-') ? subdivision.split('-')[1].toUpperCase() : '',
    country: (a.country_code ?? '').toUpperCase(),
  }
}

/** Candidates from a search response; anything that is not a usable point is dropped. */
export const parseSearch = (json: unknown): Candidate[] =>
  Array.isArray(json) ? json.flatMap((raw: RawPlace) => toCandidate(raw) ?? []) : []

/** The candidate for a reverse lookup, or null when the response is an error or has no address. */
export const parseReverse = (json: unknown): Candidate | null => {
  const raw = json as RawPlace & { error?: string }
  if (!raw || typeof raw !== 'object' || raw.error) return null
  return toCandidate(raw)
}

/** Drops candidates in a different region than the one the user entered. No region entered keeps everything. */
export const inRegion = (candidates: Candidate[], region: string | null | undefined): Candidate[] => {
  const wanted = clean(region).toUpperCase()
  return wanted ? candidates.filter((c) => c.region === '' || c.region === wanted) : candidates
}

const EARTH_KM = 6371

/** Great-circle distance in kilometers. */
export const distanceKm = (a: Point, b: Point): number => {
  const rad = (d: number) => (d * Math.PI) / 180
  const h =
    Math.sin(rad(b.latitude - a.latitude) / 2) ** 2 +
    Math.cos(rad(a.latitude)) * Math.cos(rad(b.latitude)) * Math.sin(rad(b.longitude - a.longitude) / 2) ** 2
  return 2 * EARTH_KM * Math.asin(Math.sqrt(h))
}

/** True when several candidates are more than a few kilometers apart: the address is ambiguous, so do not pick one for the user. */
export const isAmbiguous = (candidates: Candidate[], thresholdKm = 5): boolean =>
  candidates.some((a, i) => candidates.slice(i + 1).some((b) => distanceKm(a.point, b.point) > thresholdKm))
